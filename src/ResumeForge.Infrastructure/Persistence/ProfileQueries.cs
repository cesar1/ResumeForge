using Microsoft.EntityFrameworkCore;
using ResumeForge.Domain.Profiles;

namespace ResumeForge.Infrastructure.Persistence;

/// <summary>
/// The one place resume data is read from. The <c>UserId</c> filter is what keeps users apart:
/// every section and every resume version is reached through the current user's profile, so an
/// ID from another user's data is simply not found.
/// </summary>
internal static class ProfileQueries
{
    public static Task<Profile?> LoadForUserAsync(ApplicationDbContext db, string userId, bool tracking, CancellationToken ct)
    {
        var query = db.Profiles
            .Where(p => p.UserId == userId)
            .Include(p => p.WorkExperiences).ThenInclude(w => w.Bullets)
            .Include(p => p.Educations)
            .Include(p => p.Skills)
            .Include(p => p.Certifications)
            .Include(p => p.Projects)
            .AsSplitQuery(); // one query per section instead of one huge joined result

        return (tracking ? query : query.AsNoTracking()).SingleOrDefaultAsync(ct);
    }

    /// <summary>Just the profile's ID, for queries that only need ownership.</summary>
    public static Task<int?> ProfileIdForUserAsync(ApplicationDbContext db, string userId, CancellationToken ct) =>
        db.Profiles.Where(p => p.UserId == userId).Select(p => (int?)p.Id).SingleOrDefaultAsync(ct);
}
