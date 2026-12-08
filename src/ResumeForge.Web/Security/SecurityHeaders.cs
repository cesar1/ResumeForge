namespace ResumeForge.Web.Security;

/// <summary>
/// Adds browser security headers to every response. The Content-Security-Policy only allows scripts,
/// styles and frames from this site, with no inline script or style, so injected markup can't run code
/// (defense in depth on top of Blazor's HTML encoding).
/// </summary>
public static class SecurityHeaders
{
    /// <summary>The policy for HTML pages. Built once; see <see cref="UseSecurityHeaders"/>.</summary>
    public static string ContentSecurityPolicy(bool isDevelopment) => string.Join("; ",
    [
        "default-src 'self'",
        "script-src 'self'",                 // no inline or eval'd script
        "style-src 'self'",                  // no inline styles either (classes in app.css instead)
        "img-src 'self' data:",              // Bootstrap draws checkbox/select icons as data: SVGs
        "font-src 'self'",
        "connect-src 'self'",                // Blazor Server's WebSocket back to this site
        "frame-src 'self'",                  // the PDF preview iframe
        "frame-ancestors 'self'",            // nobody else may frame this site (clickjacking)
        "object-src 'none'",
        "base-uri 'self'",
        "form-action 'self'",
        .. isDevelopment ? Array.Empty<string>() : ["upgrade-insecure-requests"],
    ]);

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, bool isDevelopment)
    {
        var csp = ContentSecurityPolicy(isDevelopment);
        return app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "SAMEORIGIN";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
                headers["Cross-Origin-Opener-Policy"] = "same-origin";

                // CSP governs documents. It's skipped for the PDF so the browser's built-in viewer isn't restricted.
                if (context.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true)
                {
                    headers.ContentSecurityPolicy = csp;
                }

                return Task.CompletedTask;
            });
            await next(context);
        });
    }
}
