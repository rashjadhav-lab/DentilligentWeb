using ClientPortal.Api.Configuration;
using Microsoft.Extensions.Caching.Memory;

namespace ClientPortal.Api.Services;

/// <summary>
/// Per-mailbox cooldown and issue limits applied to EVERY email, registered or not, so the
/// API behaves identically for both and cannot be used to discover accounts.
/// Also tracks decoy request IDs handed out for unknown emails, so resend and verify (expiry,
/// attempt lockout) behave exactly like a real request.
/// In-memory: correct for a single API instance (Hostinger VPS). The DB checks in OtpService
/// remain the backstop after a restart.
/// </summary>
public sealed class OtpThrottle(IMemoryCache cache, OtpOptions options, TimeProvider clock)
{
    private readonly Lock _lock = new();

    public sealed record Decision(bool Allowed, TimeSpan RetryAfter);

    private sealed class Decoy(string key, DateTimeOffset createdAt)
    {
        public string Key { get; } = key;
        public DateTimeOffset CreatedAt { get; } = createdAt;
        public int Attempts { get; set; }
    }

    /// <summary>Checks cooldown and window limit for a key; records the issue if allowed.</summary>
    public Decision TryAcquire(string key)
    {
        var now = clock.GetUtcNow();
        lock (_lock)
        {
            var history = cache.Get<List<DateTimeOffset>>($"otp-issue:{key}") ?? [];
            history.RemoveAll(t => now - t >= options.IssueWindow);

            if (history.Count > 0 && now - history[^1] < options.ResendCooldown)
                return new(false, options.ResendCooldown - (now - history[^1]));
            if (history.Count >= options.MaxIssuesPerWindow)
                return new(false, history[0] + options.IssueWindow - now);

            history.Add(now);
            cache.Set($"otp-issue:{key}", history, options.IssueWindow);
            return new(true, TimeSpan.Zero);
        }
    }

    public void RegisterDecoy(string requestId, string key) =>
        cache.Set(DecoyKey(requestId), new Decoy(key, clock.GetUtcNow()), options.IssueWindow);

    public string? FindDecoy(string requestId) => cache.Get<Decoy>(DecoyKey(requestId))?.Key;

    /// <summary>Simulates verification of a decoy: always wrong, but expires and locks like a real code.</summary>
    public OtpVerifyStatus VerifyDecoy(string requestId)
    {
        lock (_lock)
        {
            var d = cache.Get<Decoy>(DecoyKey(requestId));
            if (d is null) return OtpVerifyStatus.Invalid;
            if (clock.GetUtcNow() - d.CreatedAt >= options.Lifetime) return OtpVerifyStatus.Expired;
            if (d.Attempts >= options.MaxVerifyAttempts) return OtpVerifyStatus.TooManyAttempts;
            d.Attempts++;
            return d.Attempts >= options.MaxVerifyAttempts ? OtpVerifyStatus.TooManyAttempts : OtpVerifyStatus.Invalid;
        }
    }

    private static string DecoyKey(string requestId) => $"otp-decoy:{requestId.ToLowerInvariant()}";
}
