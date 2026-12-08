namespace ResumeForge.Infrastructure.Ai;

/// <summary>Settings for the Claude integration (configuration section <c>Anthropic</c>).</summary>
public sealed class ClaudeOptions
{
    public const string SectionName = "Anthropic";

    /// <summary>
    /// API key. Leave empty in appsettings.json: set it with <c>dotnet user-secrets</c> locally and
    /// from Key Vault in Azure. When empty, the SDK falls back to the <c>ANTHROPIC_API_KEY</c>
    /// environment variable or an <c>ant auth login</c> profile.
    /// </summary>
    public string? ApiKey { get; set; }

    public string Model { get; set; } = "claude-opus-5-5";

    /// <summary>AI requests one user may make in any 24 hours; keeps cost predictable.</summary>
    public int DailyRequestLimit { get; set; } = 30;

    /// <summary>Burst limit: AI requests one user may start per minute (stops rapid-fire clicking or scripting).</summary>
    public int RequestsPerMinute { get; set; } = 5;
}
