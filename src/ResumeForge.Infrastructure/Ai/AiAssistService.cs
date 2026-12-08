using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ResumeForge.Application.Ai;
using ResumeForge.Application.Profiles;
using ResumeForge.Domain.Common;
using ResumeForge.Domain.Profiles;
using ResumeForge.Infrastructure.Persistence;

namespace ResumeForge.Infrastructure.Ai;

/// <summary>
/// Orchestrates each AI feature: load the signed-in user's own data, check their daily limit,
/// build the prompt, call the model, record usage, and validate the reply before returning it.
/// </summary>
internal sealed class AiAssistService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    ICurrentUser currentUser,
    IResumeAiClient ai,
    AiBurstLimiter burstLimiter,
    IOptions<ClaudeOptions> options,
    TimeProvider clock) : IAiAssistService
{
    public async Task<string> DraftSummaryAsync(CancellationToken ct = default)
    {
        var (userId, profile) = await LoadProfileAsync(ct);
        if (profile.WorkExperiences.Count == 0 && profile.Skills.Count == 0)
        {
            throw new DomainValidationException("Add at least one job or skill first, so there is something to summarize.");
        }

        var reply = await CompleteAsync(userId, new AiRequest(
            AiFeature.Summary, ResumePrompts.SummarySystem, ResumePrompts.ProfileBlock(profile),
            ResumePrompts.SummaryTask(), AiEffort.Low), ct);
        return ResumePrompts.CleanText(reply, FieldLengths.Summary);
    }

    public async Task<string> ImproveBulletAsync(int workExperienceId, string draft, CancellationToken ct = default)
    {
        draft = draft?.Trim() ?? "";
        if (draft.Length == 0)
        {
            throw new DomainValidationException("Write a first draft of the bullet, then ask for a rewrite.");
        }

        if (draft.Length > FieldLengths.Bullet)
        {
            throw new DomainValidationException($"A bullet can be at most {FieldLengths.Bullet} characters.");
        }

        var (userId, profile) = await LoadProfileAsync(ct);
        var job = profile.WorkExperiences.FirstOrDefault(j => j.Id == workExperienceId)
            ?? throw new NotFoundException($"Work experience {workExperienceId} was not found.");

        var reply = await CompleteAsync(userId, new AiRequest(
            AiFeature.Bullet, ResumePrompts.BulletSystem, ResumePrompts.ProfileBlock(profile),
            ResumePrompts.BulletTask(job, draft), AiEffort.Low), ct);
        return ResumePrompts.CleanText(reply, FieldLengths.Bullet);
    }

    public async Task<TailoringSuggestion> TailorAsync(int resumeId, TailorInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var problems = new List<ValidationResult>();
        if (!Validator.TryValidateObject(input, new ValidationContext(input), problems, validateAllProperties: true))
        {
            throw new DomainValidationException(problems[0].ErrorMessage ?? "The job description is not valid.");
        }

        var (userId, profile) = await LoadProfileAsync(ct);
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            if (!await db.ResumeVersions.AnyAsync(v => v.Id == resumeId && v.ProfileId == profile.Id, ct))
            {
                throw new NotFoundException($"Resume {resumeId} was not found.");
            }
        }

        var reply = await CompleteAsync(userId, new AiRequest(
            AiFeature.Tailor, ResumePrompts.TailorSystem, ResumePrompts.ProfileBlock(profile),
            ResumePrompts.TailorTask(input.JobDescription), AiEffort.Medium, ResumePrompts.TailorSchema), ct);
        return ResumePrompts.ParseTailoring(reply, profile);
    }

    public async Task<int> RemainingRequestsAsync(CancellationToken ct = default)
    {
        var userId = await currentUser.GetUserIdAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return Math.Max(0, options.Value.DailyRequestLimit - await UsedInWindowAsync(db, userId, ct));
    }

    private async Task<(string UserId, ProfileView Profile)> LoadProfileAsync(CancellationToken ct)
    {
        var userId = await currentUser.GetUserIdAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var profile = await ProfileQueries.LoadForUserAsync(db, userId, tracking: false, ct)
            ?? throw new DomainValidationException("Create your profile first.");
        return (userId, ProfileView.From(profile));
    }

    /// <summary>Checks the limit, calls the model and logs the attempt (tokens only, never text).</summary>
    private async Task<string> CompleteAsync(string userId, AiRequest request, CancellationToken ct)
    {
        if (!burstLimiter.TryAcquire(userId))
        {
            throw new AiUnavailableException("You're sending AI requests too quickly. Please wait a minute and try again.")
            {
                CountsTowardLimit = false,
            };
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await UsedInWindowAsync(db, userId, ct) >= options.Value.DailyRequestLimit)
        {
            throw new AiUnavailableException(
                $"You've used all {options.Value.DailyRequestLimit} AI requests for the last 24 hours. Please try again later.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        try
        {
            var completion = await ai.CompleteAsync(request, ct);
            db.AiGenerationLogs.Add(new AiGenerationLog(userId, request.Feature, completion.Model,
                completion.InputTokens, completion.OutputTokens, succeeded: true, now));
            return completion.Text;
        }
        catch (AiUnavailableException ex) when (ex.CountsTowardLimit)
        {
            // A request the model saw but declined still counts: it may have cost something.
            db.AiGenerationLogs.Add(new AiGenerationLog(userId, request.Feature, options.Value.Model, 0, 0, succeeded: false, now));
            throw;
        }
        finally
        {
            await db.SaveChangesAsync(CancellationToken.None); // record usage even if the user navigated away
        }
    }

    private Task<int> UsedInWindowAsync(ApplicationDbContext db, string userId, CancellationToken ct)
    {
        var since = clock.GetUtcNow().UtcDateTime.AddHours(-24);
        return db.AiGenerationLogs.CountAsync(l => l.UserId == userId && l.CreatedUtc >= since, ct);
    }
}
