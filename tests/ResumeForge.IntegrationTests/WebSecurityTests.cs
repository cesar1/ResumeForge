using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ResumeForge.Infrastructure.Ai;
using ResumeForge.Web.Security;

namespace ResumeForge.IntegrationTests;

/// <summary>Security headers and sign-in protections of the real web app (in-memory test server).</summary>
public class WebSecurityTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Pages_SendStrictSecurityHeaders()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/", UriKind.Relative));

        var csp = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("script-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("object-src 'none'", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-inline", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", csp, StringComparison.Ordinal);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("SAMEORIGIN", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.True(response.Headers.Contains("Referrer-Policy"));
        Assert.True(response.Headers.Contains("Permissions-Policy"));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Account/Login")]
    public async Task Pages_ContainNoInlineScripts(string path)
    {
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(new Uri(path, UriKind.Relative));

        // Every script must load from a file; the CSP blocks inline <script> blocks and on…= handlers,
        // so either would silently break the page.
        Assert.DoesNotMatch(@"<script(?![^>]*\bsrc=)[^>]*>", html);
        Assert.DoesNotMatch(@"<[^>]+\son[a-z]+\s*=", html);
    }

    [Fact]
    public void Identity_LocksOutAfterFiveFailures_AndRequiresLongPasswords()
    {
        var options = factory.Services.GetRequiredService<IOptions<IdentityOptions>>().Value;

        Assert.Equal(5, options.Lockout.MaxFailedAccessAttempts);
        Assert.Equal(TimeSpan.FromMinutes(15), options.Lockout.DefaultLockoutTimeSpan);
        Assert.True(options.Password.RequiredLength >= 12);
    }
}

/// <summary>Own factory (own rate-limit counters), so other tests' requests don't use up the window.</summary>
public class LoginRateLimitTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task TooManyAccountPosts_AreRejectedWith429()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var uri = new Uri("/Account/Login", UriKind.Relative);

        for (var i = 0; i < RateLimits.AccountPostsPerMinute; i++)
        {
            using var form = new FormUrlEncodedContent([]);
            using var allowed = await client.PostAsync(uri, form);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode); // (rejected by antiforgery instead; still counted)
        }

        using var empty = new FormUrlEncodedContent([]);
        using var limited = await client.PostAsync(uri, empty);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
    }
}

public class AiBurstLimiterTests
{
    [Fact]
    public void Limits_EachUserSeparately()
    {
        using var limiter = new AiBurstLimiter(Options.Create(new ClaudeOptions { RequestsPerMinute = 2 }));

        Assert.True(limiter.TryAcquire("user-a"));
        Assert.True(limiter.TryAcquire("user-a"));
        Assert.False(limiter.TryAcquire("user-a")); // third in the same minute
        Assert.True(limiter.TryAcquire("user-b"));  // someone else is unaffected
    }
}

/// <summary>
/// As if running in App Service (<c>WEBSITE_SITE_NAME</c> set): the front end appends the visitor's address
/// to <c>X-Forwarded-For</c>, and the sign-in rate limit must count each visitor separately.
/// </summary>
public class AppServiceForwardedHeadersTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _appService =
        factory.WithWebHostBuilder(builder => builder.UseSetting("WEBSITE_SITE_NAME", "resumeforge-test"));

    [Fact]
    public async Task RateLimit_CountsEachForwardedClientSeparately()
    {
        using var client = _appService.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        for (var i = 0; i < RateLimits.AccountPostsPerMinute; i++)
        {
            using var used = await PostLoginAsync(client, "203.0.113.10:50001");
            Assert.NotEqual(HttpStatusCode.TooManyRequests, used.StatusCode);
        }

        using var sameVisitor = await PostLoginAsync(client, "203.0.113.10:50002");
        using var otherVisitor = await PostLoginAsync(client, "198.51.100.20:50003");

        Assert.Equal(HttpStatusCode.TooManyRequests, sameVisitor.StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, otherVisitor.StatusCode);
    }

    [Fact]
    public async Task RateLimit_IgnoresAddressesTheClientAddsItself()
    {
        using var client = _appService.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // An attacker rotates a fake first entry; the front end always appends the real address last.
        for (var i = 0; i < RateLimits.AccountPostsPerMinute; i++)
        {
            using var used = await PostLoginAsync(client, $"10.0.0.{i}, 192.0.2.30:40000");
            Assert.NotEqual(HttpStatusCode.TooManyRequests, used.StatusCode);
        }

        using var limited = await PostLoginAsync(client, "10.0.0.99, 192.0.2.30:40000");
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    private static async Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/Account/Login", UriKind.Relative))
        {
            Content = new FormUrlEncodedContent([]),
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add("X-Forwarded-Proto", "https");
        return await client.SendAsync(request);
    }
}
