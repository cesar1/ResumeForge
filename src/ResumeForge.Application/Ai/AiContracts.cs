using System.ComponentModel.DataAnnotations;
using ResumeForge.Domain.Resumes;

namespace ResumeForge.Application.Ai;

/// <summary>
/// AI writing help for the signed-in user. Every method only <em>suggests</em>: nothing is saved
/// until the user reviews the suggestion and saves it through the normal profile or resume services.
/// </summary>
public interface IAiAssistService
{
    /// <summary>Drafts a 2–4 sentence professional summary from the user's profile.</summary>
    Task<string> DraftSummaryAsync(CancellationToken ct = default);

    /// <summary>Rewrites one bullet for the given job (the user's draft text, which may be unsaved).</summary>
    Task<string> ImproveBulletAsync(int workExperienceId, string draft, CancellationToken ct = default);

    /// <summary>Compares the profile with a job posting and suggests how to tailor the given resume.</summary>
    Task<TailoringSuggestion> TailorAsync(int resumeId, TailorInput input, CancellationToken ct = default);

    /// <summary>How many AI requests the user has left in the current 24-hour window.</summary>
    Task<int> RemainingRequestsAsync(CancellationToken ct = default);
}

/// <summary>What the user pastes in to tailor a resume.</summary>
public sealed class TailorInput
{
    public const int MaxLength = 20_000;

    [Required(ErrorMessage = "Paste the job description.")]
    [StringLength(MaxLength, MinimumLength = 50, ErrorMessage = "The job description should be between {2:N0} and {1:N0} characters.")]
    public string JobDescription { get; set; } = "";
}

/// <summary>Claude's suggestions for one resume and one job. Every ID has been checked against the user's own profile.</summary>
public sealed record TailoringSuggestion(
    string Summary,
    IReadOnlySet<ResumeItemRef> RecommendedItems,
    IReadOnlyList<BulletRewrite> BulletRewrites,
    IReadOnlyList<string> MatchedSkills,
    IReadOnlyList<string> MissingSkills);

/// <summary>A suggested replacement for one existing bullet.</summary>
public sealed record BulletRewrite(int WorkExperienceId, int BulletId, string Original, string Suggested);

/// <summary>
/// The AI feature could not produce a suggestion (not configured, daily limit reached, the model
/// declined, the service is busy). <see cref="Exception.Message"/> is safe to show to the user.
/// </summary>
public sealed class AiUnavailableException : Exception
{
    public AiUnavailableException() { }

    public AiUnavailableException(string message) : base(message) { }

    public AiUnavailableException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>
    /// False when the request never reached the model (no API key, service busy or down), so
    /// it cost nothing and shouldn't use up one of the user's daily requests.
    /// </summary>
    public bool CountsTowardLimit { get; init; } = true;
}

/// <summary>The AI features, as recorded in the usage log.</summary>
public enum AiFeature
{
    Summary = 0,
    Bullet = 1,
    Tailor = 2,
}

/// <summary>How hard the model should think: cheap and fast for short rewrites, more for tailoring.</summary>
public enum AiEffort
{
    Low = 0,
    Medium = 1,
}

/// <summary>One request to the language model, already built from trusted templates and delimited user data.</summary>
/// <param name="System">Instructions (fixed per feature).</param>
/// <param name="Context">The user's profile as delimited text; stable across calls, so it is cached.</param>
/// <param name="Task">The specific request (may contain untrusted text such as a job description).</param>
/// <param name="JsonSchema">When set, the reply is constrained to JSON matching this schema.</param>
public sealed record AiRequest(
    AiFeature Feature,
    string System,
    string Context,
    string Task,
    AiEffort Effort,
    string? JsonSchema = null);

/// <summary>The model's reply plus the token counts recorded for usage limits.</summary>
public sealed record AiCompletion(string Text, string Model, long InputTokens, long OutputTokens);

/// <summary>Talks to the language model. Implemented with Claude in Infrastructure; faked in tests.</summary>
public interface IResumeAiClient
{
    Task<AiCompletion> CompleteAsync(AiRequest request, CancellationToken ct = default);
}
