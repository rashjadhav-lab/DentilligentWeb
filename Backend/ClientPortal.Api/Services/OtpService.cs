using System.Security.Cryptography;
using System.Text;
using ClientPortal.Api.Configuration;
using ClientPortal.Api.Data;
using ClientPortal.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ClientPortal.Api.Services;

public enum OtpIssueStatus { Issued, CooldownActive, RateLimited }

public sealed record OtpIssueResult(OtpIssueStatus Status, string? RequestId, string? Code, TimeSpan RetryAfter);

public enum OtpVerifyStatus { Success, Invalid, Expired, TooManyAttempts }

public sealed record OtpVerifyResult(OtpVerifyStatus Status, byte[]? EmailHash = null, int ClientId = 0);

public interface IOtpService
{
    /// <summary>Creates a new code for the mailbox, invalidating all earlier unused codes.</summary>
    Task<OtpIssueResult> IssueAsync(string normalisedEmail, int clientId, string? requestIp, CancellationToken ct = default);

    Task<OtpVerifyResult> VerifyAsync(string requestId, string code, CancellationToken ct = default);

    /// <summary>Looks up a request, so resend can target the same mailbox.</summary>
    Task<ClientOtp?> FindByRequestIdAsync(string requestId, CancellationToken ct = default);

    /// <summary>Deletes codes that expired more than a day ago. Called by a background job.</summary>
    Task<int> PurgeExpiredAsync(CancellationToken ct = default);
}

public sealed class OtpService(ApplicationDbContext db, OtpOptions options, TimeProvider clock) : IOtpService
{
    public async Task<OtpIssueResult> IssueAsync(string normalisedEmail, int clientId, string? requestIp,
        CancellationToken ct = default)
    {
        var now = Now();
        var emailHash = HashEmail(normalisedEmail);
        var windowStart = now - options.IssueWindow;

        var recent = await db.ClientOtps.AsNoTracking()
            // Upper bound: ignore future-dated rows (e.g. after a server clock correction) so they cannot lock a mailbox.
            .Where(o => o.EmailHash == emailHash && o.CreatedAt > windowStart && o.CreatedAt <= now)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => o.CreatedAt)
            .ToListAsync(ct);

        if (recent.Count > 0 && now - recent[0] < options.ResendCooldown)
            return new(OtpIssueStatus.CooldownActive, null, null, options.ResendCooldown - (now - recent[0]));

        if (recent.Count >= options.MaxIssuesPerWindow)
            return new(OtpIssueStatus.RateLimited, null, null, recent[^1] + options.IssueWindow - now);

        // Invalidate every earlier unused code for this mailbox.
        await db.ClientOtps
            .Where(o => o.EmailHash == emailHash && !o.IsConsumed && o.InvalidatedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.InvalidatedAt, now), ct);

        var requestId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

        db.ClientOtps.Add(new ClientOtp
        {
            RequestId = requestId,
            ClientID = clientId,
            EmailHash = emailHash,
            OTPHash = HashCode(requestId, code),
            CreatedAt = now,
            ExpiresAt = now + options.Lifetime,
            RequestIp = requestIp,
        });
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();

        return new(OtpIssueStatus.Issued, requestId, code, TimeSpan.Zero);
    }

    public async Task<OtpVerifyResult> VerifyAsync(string requestId, string code, CancellationToken ct = default)
    {
        if (!IsWellFormedRequestId(requestId) || !IsWellFormedCode(code))
            return new(OtpVerifyStatus.Invalid);

        var now = Now();
        var otp = await db.ClientOtps.AsNoTracking().FirstOrDefaultAsync(o => o.RequestId == requestId, ct);
        if (otp is null || otp.IsConsumed || otp.InvalidatedAt is not null)
            return new(OtpVerifyStatus.Invalid);
        if (otp.ExpiresAt <= now)
            return new(OtpVerifyStatus.Expired);

        // Count the attempt atomically before comparing, so parallel guesses cannot exceed the limit.
        var counted = await db.ClientOtps
            .Where(o => o.OTPID == otp.OTPID && o.AttemptCount < options.MaxVerifyAttempts)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.AttemptCount, o => o.AttemptCount + 1), ct);
        if (counted == 0)
            return new(OtpVerifyStatus.TooManyAttempts);

        if (!CryptographicOperations.FixedTimeEquals(HashCode(requestId, code), otp.OTPHash))
        {
            return otp.AttemptCount + 1 >= options.MaxVerifyAttempts
                ? new(OtpVerifyStatus.TooManyAttempts)
                : new(OtpVerifyStatus.Invalid);
        }

        // Consume atomically: only one concurrent request can win.
        var consumed = await db.ClientOtps
            .Where(o => o.OTPID == otp.OTPID && !o.IsConsumed && o.InvalidatedAt == null && o.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.IsConsumed, true)
                .SetProperty(o => o.IsVerified, true), ct);

        return consumed == 1
            ? new(OtpVerifyStatus.Success, otp.EmailHash, otp.ClientID)
            : new(OtpVerifyStatus.Invalid);
    }

    public Task<ClientOtp?> FindByRequestIdAsync(string requestId, CancellationToken ct = default) =>
        IsWellFormedRequestId(requestId)
            ? db.ClientOtps.AsNoTracking().FirstOrDefaultAsync(o => o.RequestId == requestId, ct)
            : Task.FromResult<ClientOtp?>(null);

    public Task<int> PurgeExpiredAsync(CancellationToken ct = default)
    {
        var cutoff = Now().AddDays(-1);
        return db.ClientOtps.Where(o => o.ExpiresAt < cutoff).ExecuteDeleteAsync(ct);
    }

    public static byte[] HashEmail(string normalisedEmail) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(normalisedEmail));

    /// <summary>MySQL datetime(6) keeps microseconds; trim ticks so stored and compared values match.</summary>
    private DateTime Now()
    {
        var t = clock.GetUtcNow().UtcDateTime;
        return new DateTime(t.Ticks - t.Ticks % 10, DateTimeKind.Utc);
    }

    private byte[] HashCode(string requestId, string code) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.Pepper), Encoding.UTF8.GetBytes($"{requestId}:{code}"));

    private static bool IsWellFormedRequestId(string? id) =>
        id is { Length: 32 } && id.All(Uri.IsHexDigit);

    private static bool IsWellFormedCode(string? code) =>
        code is { Length: 6 } && code.All(char.IsAsciiDigit);
}
