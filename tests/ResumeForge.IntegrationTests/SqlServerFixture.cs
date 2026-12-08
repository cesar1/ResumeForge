using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ResumeForge.Application.Ai;
using ResumeForge.Application.Profiles;
using ResumeForge.Infrastructure;
using ResumeForge.Infrastructure.Persistence;

namespace ResumeForge.IntegrationTests;

/// <summary>
/// Creates a throwaway SQL Server database from the real migrations, wires up services exactly like
/// the app (same <see cref="DependencyInjection.AddInfrastructure"/>), and drops the database afterwards.
/// Locally this uses LocalDB; in the pipeline <c>RESUMEFORGE_TEST_SQL</c> points at a SQL Server container.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private const string LocalDbServer = @"Server=(localdb)\mssqllocaldb;Trusted_Connection=True;TrustServerCertificate=True";

    private ServiceProvider? _services;

    public const int AiDailyLimit = 5;

    public TestCurrentUser CurrentUser { get; } = new();

    public FakeAiClient FakeAi { get; } = new();

    public IServiceProvider Services => _services ?? throw new InvalidOperationException("Fixture not initialized.");

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable("RESUMEFORGE_TEST_SQL") ?? LocalDbServer;
        var connectionString = $"{server};Database=ResumeForgeTests_{Guid.NewGuid():N}";

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(connectionString, ai =>
        {
            ai.DailyRequestLimit = AiDailyLimit;
            ai.RequestsPerMinute = 1_000; // the burst limiter has its own test (AiBurstLimiterTests)
        });
        services.AddSingleton<ICurrentUser>(CurrentUser);
        services.AddSingleton<IResumeAiClient>(FakeAi); // replaces the real Claude client: tests never call the API
        services.AddIdentityCore<ApplicationUser>(o => o.Stores.SchemaVersion = IdentitySchemaVersions.Version3)
            .AddEntityFrameworkStores<ApplicationDbContext>();
        _services = services.BuildServiceProvider();

        await using var db = await Factory.CreateDbContextAsync();
        await db.Database.MigrateAsync(); // runs the same migrations the app ships with
    }

    public async Task DisposeAsync()
    {
        if (_services is null)
        {
            return;
        }

        await using (var db = await Factory.CreateDbContextAsync())
        {
            await db.Database.EnsureDeletedAsync();
        }

        await _services.DisposeAsync();
    }

    private IDbContextFactory<ApplicationDbContext> Factory =>
        Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();

    /// <summary>Inserts a sign-in account (profiles have a foreign key to it) and returns its ID.</summary>
    public async Task<string> CreateUserAsync()
    {
        var id = Guid.NewGuid().ToString();
        await using var db = await Factory.CreateDbContextAsync();
        db.Users.Add(new ApplicationUser { Id = id, UserName = $"{id}@test.local", Email = $"{id}@test.local" });
        await db.SaveChangesAsync();
        return id;
    }

    /// <summary>A short-lived context for checking what was written.</summary>
    public Task<ApplicationDbContext> CreateDbContextAsync() => Factory.CreateDbContextAsync();

    /// <summary>A fresh service instance acting as whoever <see cref="CurrentUser"/> is set to.</summary>
    public IProfileService ProfileService()
    {
        var scope = Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IProfileService>();
    }
}

/// <summary>Stands in for Claude: records each request and returns a canned reply.</summary>
public sealed class FakeAiClient : IResumeAiClient
{
    public List<AiRequest> Requests { get; } = [];

    /// <summary>What to reply with; replace in a test to return JSON or throw.</summary>
    public Func<AiRequest, string> Reply { get; set; } = _ => "Suggested text.";

    public Task<AiCompletion> CompleteAsync(AiRequest request, CancellationToken ct = default)
    {
        Requests.Add(request);
        return Task.FromResult(new AiCompletion(Reply(request), "fake-model", 1200, 80));
    }
}

/// <summary>Lets a test switch who is "signed in".</summary>
public sealed class TestCurrentUser : ICurrentUser
{
    public string? UserId { get; set; }

    public Task<string> GetUserIdAsync() =>
        Task.FromResult(UserId ?? throw new UnauthorizedAccessException("No test user set."));
}
