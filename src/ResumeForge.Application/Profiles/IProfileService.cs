namespace ResumeForge.Application.Profiles;

/// <summary>
/// Everything the UI can do to the signed-in user's resume data. Every method acts on the
/// current user's profile only — there is no way to pass in another user's ID.
/// Each change returns the fresh profile so the page can redraw from saved data.
/// </summary>
/// <remarks>
/// Throws <see cref="Domain.Common.DomainValidationException"/> when a rule is broken,
/// <see cref="Domain.Common.NotFoundException"/> for an unknown item (or one owned by someone else),
/// and <see cref="ConcurrencyConflictException"/> when the data changed since it was loaded.
/// </remarks>
public interface IProfileService
{
    /// <summary>The current user's profile, or <c>null</c> if they haven't created one yet.</summary>
    Task<ProfileView?> GetMyProfileAsync(CancellationToken ct = default);

    /// <summary>Creates the profile on first save; afterwards updates it.</summary>
    /// <param name="expectedVersion">The <see cref="ProfileView.Version"/> the form was loaded with; <c>null</c> when creating.</param>
    Task<ProfileView> SaveContactInfoAsync(ContactInfoInput input, ulong? expectedVersion, CancellationToken ct = default);

    Task<ProfileView> AddWorkExperienceAsync(WorkExperienceInput input, CancellationToken ct = default);
    Task<ProfileView> UpdateWorkExperienceAsync(int id, WorkExperienceInput input, CancellationToken ct = default);
    Task<ProfileView> DeleteWorkExperienceAsync(int id, CancellationToken ct = default);
    Task<ProfileView> MoveWorkExperienceAsync(int id, int offset, CancellationToken ct = default);

    Task<ProfileView> AddBulletAsync(int workExperienceId, BulletInput input, CancellationToken ct = default);
    Task<ProfileView> UpdateBulletAsync(int workExperienceId, int bulletId, BulletInput input, CancellationToken ct = default);
    Task<ProfileView> DeleteBulletAsync(int workExperienceId, int bulletId, CancellationToken ct = default);
    Task<ProfileView> MoveBulletAsync(int workExperienceId, int bulletId, int offset, CancellationToken ct = default);

    Task<ProfileView> AddEducationAsync(EducationInput input, CancellationToken ct = default);
    Task<ProfileView> UpdateEducationAsync(int id, EducationInput input, CancellationToken ct = default);
    Task<ProfileView> DeleteEducationAsync(int id, CancellationToken ct = default);
    Task<ProfileView> MoveEducationAsync(int id, int offset, CancellationToken ct = default);

    Task<ProfileView> AddSkillAsync(SkillInput input, CancellationToken ct = default);
    Task<ProfileView> UpdateSkillAsync(int id, SkillInput input, CancellationToken ct = default);
    Task<ProfileView> DeleteSkillAsync(int id, CancellationToken ct = default);
    Task<ProfileView> MoveSkillAsync(int id, int offset, CancellationToken ct = default);

    Task<ProfileView> AddCertificationAsync(CertificationInput input, CancellationToken ct = default);
    Task<ProfileView> UpdateCertificationAsync(int id, CertificationInput input, CancellationToken ct = default);
    Task<ProfileView> DeleteCertificationAsync(int id, CancellationToken ct = default);
    Task<ProfileView> MoveCertificationAsync(int id, int offset, CancellationToken ct = default);

    Task<ProfileView> AddProjectAsync(ProjectInput input, CancellationToken ct = default);
    Task<ProfileView> UpdateProjectAsync(int id, ProjectInput input, CancellationToken ct = default);
    Task<ProfileView> DeleteProjectAsync(int id, CancellationToken ct = default);
    Task<ProfileView> MoveProjectAsync(int id, int offset, CancellationToken ct = default);
}

/// <summary>Who is signed in. Implemented by the web layer from the authentication state.</summary>
public interface ICurrentUser
{
    /// <summary>The signed-in user's ID. Throws <see cref="UnauthorizedAccessException"/> if nobody is signed in.</summary>
    Task<string> GetUserIdAsync();
}

/// <summary>The profile was changed (e.g. in another tab) after this page loaded it.</summary>
public class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
        : base("Your profile was changed somewhere else (maybe another browser tab). Reload to see the latest version.") { }
    public ConcurrencyConflictException(string message) : base(message) { }
    public ConcurrencyConflictException(string message, Exception innerException) : base(message, innerException) { }
}
