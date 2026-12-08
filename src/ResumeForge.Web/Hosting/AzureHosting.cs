using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.AspNetCore.HttpOverrides;

namespace ResumeForge.Web.Hosting;

/// <summary>
/// Settings that only matter when the app runs in Azure App Service. Locally none of them apply, so the
/// app behaves exactly as it does in development and tests.
/// </summary>
public static class AzureHosting
{
    /// <summary>App Service sets <c>WEBSITE_SITE_NAME</c> on every app; it is never set locally.</summary>
    public static bool IsAppService(IConfiguration configuration) =>
        !string.IsNullOrEmpty(configuration["WEBSITE_SITE_NAME"]);

    /// <summary>
    /// Behind App Service's front end, every request arrives from the load balancer's address. Without this,
    /// the per-IP sign-in rate limit would put all visitors in one bucket, and the app would think every
    /// request was plain HTTP (TLS ends at the front end).
    /// </summary>
    /// <remarks>
    /// Trusting any proxy is safe here because an App Service worker is only reachable through the front end.
    /// <see cref="ForwardedHeadersOptions.ForwardLimit"/> = 1 takes only the entry the front end appended, so a
    /// client can't pick its own IP by sending an <c>X-Forwarded-For</c> header of its own.
    /// </remarks>
    public static IServiceCollection AddAppServiceForwardedHeaders(this IServiceCollection services) =>
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

    /// <summary>
    /// Sends requests, dependencies (SQL, Anthropic), exceptions and logs to Application Insights when App
    /// Service provides a connection string. Telemetry carries URLs and timings, never request bodies, so
    /// resume content and pasted job descriptions don't leave the app this way.
    /// </summary>
    public static IServiceCollection AddAzureMonitorIfConfigured(this IServiceCollection services, IConfiguration configuration)
    {
        if (!string.IsNullOrEmpty(configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
        {
            services.AddOpenTelemetry().UseAzureMonitor();
        }

        return services;
    }
}
