using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ResumeForge.Application.Ai;

namespace ResumeForge.Infrastructure.Ai;

/// <summary>
/// <see cref="IResumeAiClient"/> backed by Claude through the official Anthropic C# SDK.
/// Runs on the server only; the API key never reaches the browser.
/// </summary>
internal sealed class ClaudeResumeAiClient(IOptions<ClaudeOptions> options, ILogger<ClaudeResumeAiClient> logger)
    : IResumeAiClient, IDisposable
{
    private readonly Lazy<AnthropicClient> _client = new(() =>
        string.IsNullOrWhiteSpace(options.Value.ApiKey)
            ? new AnthropicClient()                                  // ANTHROPIC_API_KEY or `ant auth login`
            : new AnthropicClient { ApiKey = options.Value.ApiKey });

    public async Task<AiCompletion> CompleteAsync(AiRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var model = options.Value.Model;

        var parameters = new MessageCreateParams
        {
            Model = model,
            MaxTokens = 16_000,

            // If a safety classifier declines, Anthropic retries on its recommended fallback model
            // inside the same call instead of returning a refusal.
            Betas = [AnthropicBeta.ServerSideFallback2026_07_01],
            Fallbacks = new Default(),

            System = request.System,
            OutputConfig = new BetaOutputConfig
            {
                // Thinking is always on for this model; effort is the dial for depth vs. cost.
                Effort = request.Effort == AiEffort.Low ? Effort.Low : Effort.Medium,
                Format = request.JsonSchema is null
                    ? null
                    : new BetaJsonOutputFormat
                    {
                        Schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(request.JsonSchema)!,
                    },
            },
            Messages =
            [
                new BetaUserMessageParam
                {
                    Content = new List<BetaContentBlockParam>
                    {
                        // The profile is the same for every call in a session, so it is marked for
                        // prompt caching (only takes effect once the prefix passes the model's minimum size).
                        new BetaTextBlockParam { Text = request.Context, CacheControl = new BetaCacheControlEphemeral() },
                        new BetaTextBlockParam { Text = request.Task },
                    },
                },
            ],
        };

        BetaMessage response;
        try
        {
            response = await _client.Value.Beta.Messages.Create(parameters, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (Translate(ex) is { } friendly)
        {
            throw friendly;
        }

        var stopReason = response.StopReason?.Raw();
        if (stopReason == "refusal")
        {
            logger.LogWarning("Claude declined a {Feature} request (category {Category}).",
                request.Feature, response.StopDetails?.Category?.Raw());
            throw new AiUnavailableException("The assistant declined this request. Try rewording your text and ask again.");
        }

        if (stopReason == "max_tokens")
        {
            throw new AiUnavailableException("The assistant's reply was cut off. Please try again.");
        }

        var text = string.Concat(response.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text));
        var usage = response.Usage;
        var cached = usage.CacheReadInputTokens ?? 0;
        var input = usage.InputTokens + cached + (usage.CacheCreationInputTokens ?? 0);
        var output = usage.OutputTokens;
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Claude {Feature}: {Input} input tokens ({Cached} cached), {Output} output tokens.",
                request.Feature, input, cached, output);
        }

        return new AiCompletion(text, response.Model.Raw() ?? model, input, usage.OutputTokens);
    }

    /// <summary>
    /// Maps SDK errors to messages a user can act on; details go to the log only.
    /// Most specific first: the general server-error class would also catch the others.
    /// </summary>
    private AiUnavailableException? Translate(Exception ex)
    {
        // None of these reached the model, so none of them use up the user's daily requests.
        static AiUnavailableException Free(string message, Exception inner) => new(message, inner) { CountsTowardLimit = false };

        switch (ex)
        {
            case AnthropicUnauthorizedException when !KeyConfigured:
                logger.LogError(ex, "No Anthropic API key is configured.");
                return Free("AI suggestions aren't set up yet: no Anthropic API key is configured on this server.", ex);
            case AnthropicUnauthorizedException:
                logger.LogError(ex, "Anthropic rejected the API key.");
                return Free("AI suggestions aren't set up correctly on this server (the API key was rejected).", ex);
            case AnthropicRateLimitException:
                logger.LogWarning(ex, "Anthropic rate limit reached.");
                return Free("The AI service is busy right now. Please try again in a minute.", ex);
            case AnthropicBadRequestException:
                logger.LogError(ex, "Anthropic rejected the request.");
                return Free("The AI service couldn't process this request.", ex);
            case Anthropic5xxException or AnthropicServiceUnavailableException:
                logger.LogWarning(ex, "Anthropic service error.");
                return Free("The AI service is temporarily unavailable. Please try again shortly.", ex);
            case AnthropicException or HttpRequestException or TaskCanceledException or InvalidOperationException:
                logger.LogError(ex, "Calling Claude failed.");
                return Free("AI suggestions are unavailable right now. Please try again later.", ex);
            default:
                return null;
        }
    }

    private bool KeyConfigured =>
        !string.IsNullOrWhiteSpace(options.Value.ApiKey)
        || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY"));

    public void Dispose()
    {
        if (_client.IsValueCreated)
        {
            _client.Value.Dispose();
        }
    }
}
