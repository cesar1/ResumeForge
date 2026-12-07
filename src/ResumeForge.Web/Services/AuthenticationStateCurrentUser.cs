using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using ResumeForge.Application.Profiles;

namespace ResumeForge.Web.Services;

/// <summary>
/// Reads the signed-in user from Blazor's authentication state. Works for interactive (SignalR)
/// components, where there is no HttpContext to ask.
/// </summary>
internal sealed class AuthenticationStateCurrentUser(AuthenticationStateProvider authState) : ICurrentUser
{
    public async Task<string> GetUserIdAsync()
    {
        var state = await authState.GetAuthenticationStateAsync();
        return state.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("You need to sign in.");
    }
}
