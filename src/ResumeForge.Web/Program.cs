using Azure.Identity;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using ResumeForge.Application.Profiles;
using ResumeForge.Infrastructure;
using ResumeForge.Infrastructure.Ai;
using ResumeForge.Infrastructure.Persistence;
using ResumeForge.Web.Components;
using ResumeForge.Web.Components.Account;
using ResumeForge.Web.Hosting;
using ResumeForge.Web.Security;
using ResumeForge.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Secrets in Azure come from Key Vault, read with the App Service's managed identity, so no secret is
// stored in app settings or the pipeline. Secret "Anthropic--ApiKey" becomes setting "Anthropic:ApiKey".
// Locally, KeyVault:Uri is unset and user-secrets supply the same settings instead.
if (builder.Configuration["KeyVault:Uri"] is { Length: > 0 } keyVaultUri)
{
    builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential());
}

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
// AI settings come from the "Anthropic" section: the key from user-secrets locally, Key Vault in Azure.
builder.Services.AddInfrastructure(connectionString,
    ai => builder.Configuration.GetSection(ClaudeOptions.SectionName).Bind(ai));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, AuthenticationStateCurrentUser>();
builder.Services.AddControllers(); // MVC controllers, e.g. the resume PDF download
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = true;
        options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;

        // Length beats complexity rules (NIST SP 800-63B); keep the template's character-class rules too.
        options.Password.RequiredLength = 12;

        // 5 wrong passwords lock the account for 15 minutes (online guessing).
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;

        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityNoOpEmailSender>();

// The sign-in cookie: never readable by JavaScript, HTTPS-only outside local development,
// not sent on cross-site requests, and expires after 8 idle hours.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

builder.Services.AddResumeForgeRateLimiting();

// Azure App Service only: real client IPs behind the load balancer, and Application Insights telemetry.
var onAppService = AzureHosting.IsAppService(builder.Configuration);
if (onAppService)
{
    builder.Services.AddAppServiceForwardedHeaders();
}
builder.Services.AddAzureMonitorIfConfigured(builder.Configuration);

// Liveness probe for the pipeline smoke test and App Service health check.
builder.Services.AddHealthChecks();

var app = builder.Build();

// Configure the HTTP request pipeline.
// First, so everything after it (HTTPS redirection, rate limits, logs) sees the visitor's IP and scheme.
if (onAppService)
{
    app.UseForwardedHeaders();
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts(); // browsers remember to use HTTPS only (30 days by default)
}
app.UseSecurityHeaders(app.Environment.IsDevelopment());
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseRateLimiter();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
