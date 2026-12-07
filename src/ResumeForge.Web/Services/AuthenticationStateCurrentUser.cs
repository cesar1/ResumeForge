using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using ResumeForge.Application.Profiles;

namespace ResumeForge.Web.Services;

/// <summary>
/// Works out who is signed in, wherever the code runs:
/// <list type="bullet">
/// <item>Interactive Blazor components (SignalR circuit): from Blazor's authentication state —
/// there is no reliable HttpContext there.</item>
/// <item>Ordinary HTTP requests (MVC controllers, e.g. the PDF download): from HttpContext.User —
/// Blazor's authentication state is never set for those requests.</item>
/// </list>
/// </summary>
internal sealed class AuthenticationStateCurrentUser(
    AuthenticationStateProvider authState,
    IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public async Task<string> GetUserIdAsync()
    {
        ClaimsPrincipal user;
        try
        {
            user = (await authState.GetAuthenticationStateAsync()).User;
        }
        catch (InvalidOperationException)
        {
            // "GetAuthenticationStateAsync was called before SetAuthenticationState": a plain HTTP request.
            user = httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal();
        }

        return user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("You need to sign in.");
    }
}
