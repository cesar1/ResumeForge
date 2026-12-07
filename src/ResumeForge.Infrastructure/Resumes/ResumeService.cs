using Microsoft.EntityFrameworkCore;
using ResumeForge.Application.Profiles;
using ResumeForge.Application.Resumes;
using ResumeForge.Domain.Common;
using ResumeForge.Domain.Resumes;
using ResumeForge.Infrastructure.Persistence;

namespace ResumeForge.Infrastructure.Resumes;

/// <summary>EF Core implementation of <see cref="IResumeService"/>. Same pattern as ProfileService.</summary>
internal sealed class ResumeService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    ICurrentUser currentUser,
    TimeProvider clock) : IResumeService
{
    /// <summary>Generous for real use; stops one account from filling the database.</summary>
    internal const int MaxVersionsPerUser = 50;

    public async Task<IReadOnlyList<ResumeVersionSummary>> ListAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var profileId = await ProfileQueries.ProfileIdForUserAsync(db, await currentUser.GetUserIdAsync(), ct);
        if (profileId is null)
        {
            return [];
        }

        return await db.ResumeVersions
            .Where(v => v.ProfileId == profileId)
            .OrderByDescending(v => v.UpdatedUtc)
            .Select(v => new ResumeVersionSummary(v.Id, v.Title, v.Template, v.Items.Count, v.UpdatedUtc))
            .ToListAsync(ct);
    }

    public async Task<ResumeVersionView> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var version = await FindAsync(db, id, tracking: false, ct);
        return ToView(version);
    }

    public async Task<ResumeVersionView> CreateAsync(string title, ResumeTemplate layout, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var profile = await ProfileQueries.LoadForUserAsync(db, await currentUser.GetUserIdAsync(), tracking: false, ct)
            ?? throw new DomainValidationException("Create your profile first; resumes are built from it.");

        if (await db.ResumeVersions.CountAsync(v => v.ProfileId == profile.Id, ct) >= MaxVersionsPerUser)
        {
            throw new DomainValidationException($"You can keep up to {MaxVersionsPerUser} resumes. Delete one you no longer need.");
        }

        var everything = ResumeSelection.AllItems(ProfileView.From(profile));
        var version = new ResumeVersion(profile.Id, title, layout, everything, clock.GetUtcNow().UtcDateTime);
        db.ResumeVersions.Add(version);
        await db.SaveChangesAsync(ct);
        return ToView(version);
    }

    public async Task<ResumeVersionView> UpdateAsync(int id, ResumeVersionInput input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var userId = await currentUser.GetUserIdAsync();
        var version = await FindAsync(db, id, tracking: true, ct);
        var profile = await ProfileQueries.LoadForUserAsync(db, userId, tracking: false, ct)
            ?? throw new NotFoundException($"Resume {id} was not found.");

        // Keep only items that really are in this user's profile. A request can't smuggle in
        // IDs from someone else's data, and stale IDs (deleted items) are cleaned up on save.
        var valid = ResumeSelection.AllItems(ProfileView.From(profile)).ToHashSet();
        var items = (input.Items ?? []).Where(valid.Contains);

        version.Update(input.Title, input.Template, items, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        return ToView(version);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        db.ResumeVersions.Remove(await FindAsync(db, id, tracking: true, ct));
        await db.SaveChangesAsync(ct);
    }

    public async Task<ResumeDocument> GetDocumentAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var userId = await currentUser.GetUserIdAsync();
        var version = await FindAsync(db, id, tracking: false, ct);
        var profile = await ProfileQueries.LoadForUserAsync(db, userId, tracking: false, ct)
            ?? throw new NotFoundException($"Resume {id} was not found.");

        var content = ResumeSelection.Filter(ProfileView.From(profile), version.IncludedItems);
        return new ResumeDocument(version.Title, version.Template, content);
    }

    /// <summary>Finds a version <em>only</em> among the current user's own.</summary>
    private async Task<ResumeVersion> FindAsync(ApplicationDbContext db, int id, bool tracking, CancellationToken ct)
    {
        var profileId = await ProfileQueries.ProfileIdForUserAsync(db, await currentUser.GetUserIdAsync(), ct);
        var query = db.ResumeVersions.Where(v => v.Id == id && v.ProfileId == profileId);
        var version = await (tracking ? query : query.AsNoTracking()).SingleOrDefaultAsync(ct);
        return version ?? throw new NotFoundException($"Resume {id} was not found.");
    }

    private static ResumeVersionView ToView(ResumeVersion v) => new(v.Id, v.Title, v.Template, v.IncludedItems);
}
