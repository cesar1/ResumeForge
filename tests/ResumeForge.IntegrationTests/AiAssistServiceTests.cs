using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ResumeForge.Application.Ai;
using ResumeForge.Application.Profiles;
using ResumeForge.Application.Resumes;
using ResumeForge.Domain.Common;
using ResumeForge.Domain.Resumes;

namespace ResumeForge.IntegrationTests;

/// <summary>
/// The AI features against a real database, with a fake model (<see cref="FakeAiClient"/>):
/// isolation, the daily limit, usage logging, and validation of what the model sends back.
/// </summary>
public class AiAssistServiceTests(SqlServerFixture fixture) : IClassFixture<SqlServerFixture>
{
    private const string JobPosting =
        "We are hiring a .NET developer with C#, Blazor, SQL Server and Azure DevOps experience to build internal tools.";

    private IAiAssistService Ai() => fixture.Services.CreateScope().ServiceProvider.GetRequiredService<IAiAssistService>();

    private IResumeService Resumes() => fixture.Services.CreateScope().ServiceProvider.GetRequiredService<IResumeService>();

    private async Task<ProfileView> NewUserWithProfileAsync()
    {
        fixture.FakeAi.Reply = _ => "Suggested text.";
        fixture.CurrentUser.UserId = await fixture.CreateUserAsync();
        var profiles = fixture.ProfileService();
        await profiles.SaveContactInfoAsync(new ContactInfoInput { FullName = "Ada Lovelace", Email = "ada@example.com", Phone = "555-0100" }, null);
        var p = await profiles.AddWorkExperienceAsync(new() { Employer = "Contoso", JobTitle = "TFS Administrator", Start = new DateOnly(2015, 3, 1), IsCurrent = true });
        await profiles.AddBulletAsync(p.WorkExperiences[0].Id, new BulletInput { Text = "Migrated 40 projects to Git" });
        return await profiles.AddSkillAsync(new SkillInput { Name = "C#" });
    }

    [Fact]
    public async Task DraftSummary_SendsNoContactDetails_AndLogsTokensOnly()
    {
        await NewUserWithProfileAsync();
        fixture.FakeAi.Reply = _ => "- Administrator who automated Azure DevOps with C#.";

        var summary = await Ai().DraftSummaryAsync();

        Assert.Equal("Administrator who automated Azure DevOps with C#.", summary);
        var sent = fixture.FakeAi.Requests[^1];
        Assert.Equal(AiFeature.Summary, sent.Feature);
        Assert.Contains("TFS Administrator", sent.Context, StringComparison.Ordinal);
        Assert.DoesNotContain("ada@example.com", sent.Context + sent.Task, StringComparison.Ordinal);
        Assert.DoesNotContain("555-0100", sent.Context + sent.Task, StringComparison.Ordinal);

        await using var db = await fixture.CreateDbContextAsync();
        var log = await db.AiGenerationLogs.SingleAsync(l => l.UserId == fixture.CurrentUser.UserId);
        Assert.Equal((AiFeature.Summary, 1200L, 80L, true), (log.Feature, log.InputTokens, log.OutputTokens, log.Succeeded));
    }

    [Fact]
    public async Task ImproveBullet_ForSomeoneElsesJob_IsNotFound_AndNeverCallsTheModel()
    {
        var profileA = await NewUserWithProfileAsync();
        var jobOfA = profileA.WorkExperiences[0].Id;
        await NewUserWithProfileAsync(); // now signed in as B
        var calls = fixture.FakeAi.Requests.Count;

        await Assert.ThrowsAsync<NotFoundException>(() => Ai().ImproveBulletAsync(jobOfA, "Did things"));
        Assert.Equal(calls, fixture.FakeAi.Requests.Count);
    }

    [Fact]
    public async Task Tailor_ForSomeoneElsesResume_IsNotFound()
    {
        await NewUserWithProfileAsync();
        var resumeOfA = await Resumes().CreateAsync("A's resume", ResumeTemplate.Classic);
        await NewUserWithProfileAsync(); // now signed in as B

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Ai().TailorAsync(resumeOfA.Id, new TailorInput { JobDescription = JobPosting }));
    }

    [Fact]
    public async Task Tailor_ReturnsOnlyItemsFromTheUsersOwnProfile()
    {
        var profile = await NewUserWithProfileAsync();
        var resume = await Resumes().CreateAsync("Acme", ResumeTemplate.Modern);
        var skill = profile.Skills[0].Id;
        fixture.FakeAi.Reply = _ => JsonSerializer.Serialize(new
        {
            summary = "Administrator moving into .NET development.",
            include = new object[] { new { type = "Skill", id = skill }, new { type = "Skill", id = 987_654 } },
            bullet_rewrites = Array.Empty<object>(),
            matched_skills = new List<string> { "C#" },
            missing_skills = new List<string> { "Blazor" },
        });

        var suggestion = await Ai().TailorAsync(resume.Id, new TailorInput { JobDescription = JobPosting });

        Assert.Equal([new ResumeItemRef(ResumeItemType.Skill, skill)], suggestion.RecommendedItems);
        Assert.Equal(["Blazor"], suggestion.MissingSkills);
        var sent = fixture.FakeAi.Requests[^1];
        Assert.NotNull(sent.JsonSchema);
        Assert.Contains("<job_description>", sent.Task, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tailor_TooShortJobDescription_IsRejectedBeforeCallingTheModel()
    {
        await NewUserWithProfileAsync();
        var resume = await Resumes().CreateAsync("Acme", ResumeTemplate.Classic);

        await Assert.ThrowsAsync<DomainValidationException>(() =>
            Ai().TailorAsync(resume.Id, new TailorInput { JobDescription = "Dev job" }));
    }

    [Fact]
    public async Task DailyLimit_BlocksFurtherRequests()
    {
        await NewUserWithProfileAsync();
        for (var i = 0; i < SqlServerFixture.AiDailyLimit; i++)
        {
            await Ai().DraftSummaryAsync();
        }

        var calls = fixture.FakeAi.Requests.Count;
        var ex = await Assert.ThrowsAsync<AiUnavailableException>(() => Ai().DraftSummaryAsync());

        Assert.Contains("24 hours", ex.Message, StringComparison.Ordinal);
        Assert.Equal(calls, fixture.FakeAi.Requests.Count);
        Assert.Equal(0, await Ai().RemainingRequestsAsync());
    }

    [Fact]
    public async Task FailedRequest_IsLoggedAndCountsTowardTheLimit()
    {
        await NewUserWithProfileAsync();
        fixture.FakeAi.Reply = _ => throw new AiUnavailableException("The assistant declined this request.");

        await Assert.ThrowsAsync<AiUnavailableException>(() => Ai().DraftSummaryAsync());

        await using var db = await fixture.CreateDbContextAsync();
        var log = await db.AiGenerationLogs.SingleAsync(l => l.UserId == fixture.CurrentUser.UserId);
        Assert.False(log.Succeeded);
        Assert.Equal(SqlServerFixture.AiDailyLimit - 1, await Ai().RemainingRequestsAsync());
    }

    [Fact]
    public async Task RequestThatNeverReachedTheModel_DoesNotUseUpTheLimit()
    {
        await NewUserWithProfileAsync();
        fixture.FakeAi.Reply = _ => throw new AiUnavailableException("No API key is configured.") { CountsTowardLimit = false };

        await Assert.ThrowsAsync<AiUnavailableException>(() => Ai().DraftSummaryAsync());

        Assert.Equal(SqlServerFixture.AiDailyLimit, await Ai().RemainingRequestsAsync());
    }
}
