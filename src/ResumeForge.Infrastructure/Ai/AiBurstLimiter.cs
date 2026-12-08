using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace ResumeForge.Infrastructure.Ai;

/// <summary>
/// Per-user short-term limit on AI requests (sliding one-minute window, in memory).
/// Complements the 24-hour limit in the database: that one caps cost, this one caps bursts.
/// In-memory means per server instance, which is fine for a single App Service instance.
/// </summary>
internal sealed class AiBurstLimiter(IOptions<ClaudeOptions> options) : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(userId =>
        RateLimitPartition.GetSlidingWindowLimiter(userId, _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = options.Value.RequestsPerMinute,
            Window = TimeSpan.FromMinutes(1),
            SegmentsPerWindow = 6,
            QueueLimit = 0,
        }));

    /// <summary>Takes one permit for this user; false when they've hit the per-minute limit.</summary>
    public bool TryAcquire(string userId)
    {
        using var lease = _limiter.AttemptAcquire(userId);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
