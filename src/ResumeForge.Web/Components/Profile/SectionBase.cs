using Microsoft.AspNetCore.Components;
using ResumeForge.Application.Profiles;
using ResumeForge.Domain.Common;

namespace ResumeForge.Web.Components.Profile;

/// <summary>
/// Shared plumbing for the profile editor sections: the current profile, a callback to hand back
/// the saved result, and one place that turns service errors into a message for the user.
/// </summary>
public abstract class SectionBase : ComponentBase
{
    /// <summary>The saved profile; <c>null</c> only before the user's first save (contact section).</summary>
    [Parameter, EditorRequired] public ProfileView? Profile { get; set; }

    /// <summary>The profile for sections that are only shown once it exists.</summary>
    protected ProfileView P => Profile ?? throw new InvalidOperationException("Profile has not been created yet.");

    /// <summary>Raised with the freshly saved profile after every successful change.</summary>
    [Parameter] public EventCallback<ProfileView> Changed { get; set; }

    [Inject] protected IProfileService Profiles { get; set; } = null!;

    protected string? Error { get; private set; }
    protected bool Busy { get; private set; }

    /// <summary>Runs one save; on success reports the new profile and calls <paramref name="onSuccess"/>.</summary>
    protected async Task RunAsync(Func<Task<ProfileView>> operation, Action? onSuccess = null)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (Busy)
        {
            return; // ignore double-clicks while a save is in flight
        }

        Busy = true;
        Error = null;
        try
        {
            var saved = await operation();
            onSuccess?.Invoke();
            await Changed.InvokeAsync(saved);
        }
        catch (DomainValidationException ex)
        {
            Error = ex.Message;
        }
        catch (NotFoundException)
        {
            Error = "That item no longer exists. Reload the page to see the latest data.";
        }
        catch (ConcurrencyConflictException ex)
        {
            Error = ex.Message;
        }
        finally
        {
            Busy = false;
        }
    }

    protected void ClearError() => Error = null;

    /// <summary>Formats an optional month for display, e.g. "Mar 2019".</summary>
    protected static string Month(DateOnly? date) =>
        date?.ToString("MMM yyyy", System.Globalization.CultureInfo.InvariantCulture) ?? "";
}
