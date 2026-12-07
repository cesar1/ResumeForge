using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ResumeForge.Application.Profiles;
using ResumeForge.Infrastructure.Persistence;
using ResumeForge.Application.Resumes;
using ResumeForge.Infrastructure.Profiles;
using ResumeForge.Infrastructure.Resumes;

namespace ResumeForge.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the database and the services implemented in this project.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        void Configure(DbContextOptionsBuilder options) =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()); // rides out Azure SQL blips

        // Factory: short-lived contexts for our services (Blazor Server guidance).
        // Scoped context: what ASP.NET Core Identity's stores expect.
        services.AddDbContextFactory<ApplicationDbContext>(Configure);
        services.AddDbContext<ApplicationDbContext>(Configure, optionsLifetime: ServiceLifetime.Singleton);

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IResumeService, ResumeService>();
        services.AddSingleton<IResumePdfRenderer, QuestPdfResumeRenderer>();
        return services;
    }
}
