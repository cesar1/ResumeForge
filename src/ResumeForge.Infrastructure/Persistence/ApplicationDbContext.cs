using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ResumeForge.Domain.Profiles;
using ResumeForge.Domain.Resumes;

namespace ResumeForge.Infrastructure.Persistence;

/// <summary>One database for sign-in accounts (Identity tables) and resume data.</summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<ResumeVersion> ResumeVersions => Set<ResumeVersion>();
    public DbSet<AiGenerationLog> AiGenerationLogs => Set<AiGenerationLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); // Identity tables first

        // Picks up every IEntityTypeConfiguration<T> in this assembly (Configurations/*.cs).
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
