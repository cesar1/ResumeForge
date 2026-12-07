using Microsoft.EntityFrameworkCore;
using ResumeForge.Application.Profiles;
using ResumeForge.Domain.Common;
using ResumeForge.Domain.Profiles;
using ResumeForge.Infrastructure.Persistence;

namespace ResumeForge.Infrastructure.Profiles;

/// <summary>
/// EF Core implementation of <see cref="IProfileService"/>.
/// Every operation: open a short-lived DbContext → load <em>the current user's</em> profile →
/// apply one domain method → save → return a fresh view. Short-lived contexts are the recommended
/// pattern for Blazor Server, where a page (circuit) can live for hours.
/// </summary>
internal sealed class ProfileService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    ICurrentUser currentUser,
    TimeProvider clock) : IProfileService
{
    public async Task<ProfileView?> GetMyProfileAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var profile = await LoadAsync(db, await currentUser.GetUserIdAsync(), tracking: false, ct);
        return profile is null ? null : ProfileView.From(profile);
    }

    public async Task<ProfileView> SaveContactInfoAsync(ContactInfoInput input, ulong? expectedVersion, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var userId = await currentUser.GetUserIdAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var profile = await LoadAsync(db, userId, tracking: true, ct);
        var now = clock.GetUtcNow().UtcDateTime;

        if (profile is null)
        {
            profile = new Profile(userId, input.ToDomain(), now);
            db.Profiles.Add(profile);
        }
        else
        {
            if (expectedVersion is { } expected)
            {
                // Tell EF which version the form saw; SaveChanges fails if the row has moved on since.
                db.Entry(profile).Property(p => p.Version).OriginalValue = expected;
            }

            profile.UpdateContactInfo(input.ToDomain(), now);
        }

        await SaveAsync(db, ct);
        return ProfileView.From(profile);
    }

    // ---- Work experience & bullets -------------------------------------------------------

    public Task<ProfileView> AddWorkExperienceAsync(WorkExperienceInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.AddWorkExperience(input.Employer, input.JobTitle, input.Location, ToRange(input), now), ct);

    public Task<ProfileView> UpdateWorkExperienceAsync(int id, WorkExperienceInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.UpdateWorkExperience(id, input.Employer, input.JobTitle, input.Location, ToRange(input), now), ct);

    public Task<ProfileView> DeleteWorkExperienceAsync(int id, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.RemoveWorkExperience(id, now), ct);

    public Task<ProfileView> MoveWorkExperienceAsync(int id, int offset, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.MoveWorkExperience(id, offset, now), ct);

    public Task<ProfileView> AddBulletAsync(int workExperienceId, BulletInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.AddBullet(workExperienceId, Required(input).Text, now), ct);

    public Task<ProfileView> UpdateBulletAsync(int workExperienceId, int bulletId, BulletInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.UpdateBullet(workExperienceId, bulletId, Required(input).Text, now), ct);

    public Task<ProfileView> DeleteBulletAsync(int workExperienceId, int bulletId, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.RemoveBullet(workExperienceId, bulletId, now), ct);

    public Task<ProfileView> MoveBulletAsync(int workExperienceId, int bulletId, int offset, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.MoveBullet(workExperienceId, bulletId, offset, now), ct);

    // ---- Education -----------------------------------------------------------------------

    public Task<ProfileView> AddEducationAsync(EducationInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => { var i = Required(input); p.AddEducation(i.Institution, i.Degree, i.FieldOfStudy, i.Start, i.End, now); }, ct);

    public Task<ProfileView> UpdateEducationAsync(int id, EducationInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => { var i = Required(input); p.UpdateEducation(id, i.Institution, i.Degree, i.FieldOfStudy, i.Start, i.End, now); }, ct);

    public Task<ProfileView> DeleteEducationAsync(int id, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.RemoveEducation(id, now), ct);

    public Task<ProfileView> MoveEducationAsync(int id, int offset, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.MoveEducation(id, offset, now), ct);

    // ---- Skills --------------------------------------------------------------------------

    public Task<ProfileView> AddSkillAsync(SkillInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.AddSkill(Required(input).Name, input.Category, now), ct);

    public Task<ProfileView> UpdateSkillAsync(int id, SkillInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.UpdateSkill(id, Required(input).Name, input.Category, now), ct);

    public Task<ProfileView> DeleteSkillAsync(int id, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.RemoveSkill(id, now), ct);

    public Task<ProfileView> MoveSkillAsync(int id, int offset, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.MoveSkill(id, offset, now), ct);

    // ---- Certifications ------------------------------------------------------------------

    public Task<ProfileView> AddCertificationAsync(CertificationInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => { var i = Required(input); p.AddCertification(i.Name, i.Issuer, i.Issued, i.Expires, i.CredentialUrl, now); }, ct);

    public Task<ProfileView> UpdateCertificationAsync(int id, CertificationInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => { var i = Required(input); p.UpdateCertification(id, i.Name, i.Issuer, i.Issued, i.Expires, i.CredentialUrl, now); }, ct);

    public Task<ProfileView> DeleteCertificationAsync(int id, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.RemoveCertification(id, now), ct);

    public Task<ProfileView> MoveCertificationAsync(int id, int offset, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.MoveCertification(id, offset, now), ct);

    // ---- Projects ------------------------------------------------------------------------

    public Task<ProfileView> AddProjectAsync(ProjectInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => { var i = Required(input); p.AddProject(i.Name, i.Description, i.Url, now); }, ct);

    public Task<ProfileView> UpdateProjectAsync(int id, ProjectInput input, CancellationToken ct = default) =>
        ChangeAsync((p, now) => { var i = Required(input); p.UpdateProject(id, i.Name, i.Description, i.Url, now); }, ct);

    public Task<ProfileView> DeleteProjectAsync(int id, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.RemoveProject(id, now), ct);

    public Task<ProfileView> MoveProjectAsync(int id, int offset, CancellationToken ct = default) =>
        ChangeAsync((p, now) => p.MoveProject(id, offset, now), ct);

    // ---- Plumbing ------------------------------------------------------------------------

    /// <summary>Load the current user's profile, apply one change, save, return the result.</summary>
    private async Task<ProfileView> ChangeAsync(Action<Profile, DateTime> change, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var profile = await LoadAsync(db, await currentUser.GetUserIdAsync(), tracking: true, ct)
            ?? throw new DomainValidationException("Save your contact details first to create your profile.");

        change(profile, clock.GetUtcNow().UtcDateTime);
        await SaveAsync(db, ct);
        return ProfileView.From(profile);
    }

    /// <summary>
    /// The one place resume data is read. The <c>UserId</c> filter is what keeps users apart:
    /// every section is reached through this profile, so an ID from another user's data is simply
    /// not found.
    /// </summary>
    private static Task<Profile?> LoadAsync(ApplicationDbContext db, string userId, bool tracking, CancellationToken ct)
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

    private static async Task SaveAsync(ApplicationDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(new ConcurrencyConflictException().Message, ex);
        }
    }

    private static DateRange ToRange(WorkExperienceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var start = input.Start ?? throw new DomainValidationException("Start month is required.");
        var end = input.IsCurrent ? null : input.End;
        return new DateRange(start, end);
    }

    private static T Required<T>(T input) where T : class
    {
        ArgumentNullException.ThrowIfNull(input);
        return input;
    }
}
