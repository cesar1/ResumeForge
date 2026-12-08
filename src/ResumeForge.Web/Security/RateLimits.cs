using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.RateLimiting;

namespace ResumeForge.Web.Security;

/// <summary>
/// HTTP rate limits (ASP.NET Core's built-in rate limiter). AI requests travel over the Blazor
/// connection, not HTTP, so they are limited separately inside the AI service.
/// </summary>
public static class RateLimits
{
    /// <summary>Policy for the PDF endpoint: rendering a PDF is the most CPU-heavy HTTP request.</summary>
    public const string Pdf = "pdf";

    /// <summary>Form posts to sign-in, registration and password reset, per client IP, per minute.</summary>
    public const int AccountPostsPerMinute = 10;

    /// <summary>PDF renders per signed-in user per minute (the preview reloads on every save).</summary>
    public const int PdfPerMinute = 30;

    public static IServiceCollection AddResumeForgeRateLimiting(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Answer a rejection directly. Otherwise the status-code-pages middleware re-runs the request
            // (still a POST) against the not-found page, which fails antiforgery and turns the 429 into a 400.
            options.OnRejected = async (context, ct) =>
            {
                if (context.HttpContext.Features.Get<IStatusCodePagesFeature>() is { } statusPages)
                {
                    statusPages.Enabled = false;
                }

                context.HttpContext.Response.Headers.RetryAfter = "60";
                await context.HttpContext.Response.WriteAsync("Too many requests. Please wait a minute and try again.", ct);
            };

            // Slows password guessing and sign-up spam from one address. Lockout (5 failures) protects each account.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                HttpMethods.IsPost(context.Request.Method)
                && context.Request.Path.StartsWithSegments("/Account", StringComparison.OrdinalIgnoreCase)
                    ? RateLimitPartition.GetFixedWindowLimiter(
                        $"account:{context.Connection.RemoteIpAddress}",
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = AccountPostsPerMinute, Window = TimeSpan.FromMinutes(1) })
                    : RateLimitPartition.GetNoLimiter("none"));

            options.AddPolicy(Pdf, context => RateLimitPartition.GetFixedWindowLimiter(
                $"pdf:{context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Connection.RemoteIpAddress?.ToString()}",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = PdfPerMinute, Window = TimeSpan.FromMinutes(1) }));
        });
}
