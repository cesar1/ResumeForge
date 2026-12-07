using Microsoft.AspNetCore.Identity;

namespace ResumeForge.Infrastructure.Persistence;

/// <summary>
/// The sign-in account (ASP.NET Core Identity). Resume data lives in <see cref="Domain.Profiles.Profile"/>,
/// linked by <c>Profile.UserId</c>, so the domain never depends on Identity.
/// </summary>
public class ApplicationUser : IdentityUser
{
}
