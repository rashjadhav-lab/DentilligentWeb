namespace ClientPortal.Api.Models;

/// <summary>
/// One login code issued to a mailbox. Portal-owned table <c>ClientOTP</c> (InnoDB).
/// The code itself is never stored, only an HMAC of it.
/// </summary>
public sealed class ClientOtp
{
    public long OTPID { get; set; }

    /// <summary>Opaque random ID returned to the browser instead of ClientID or email.</summary>
    public string RequestId { get; set; } = "";

    /// <summary>Lowest matching ClientID at issue time. Duplicates are resolved again after verification.</summary>
    public int ClientID { get; set; }

    /// <summary>SHA-256 of the normalised email. Used for cooldown / rate limits without storing the address.</summary>
    public byte[] EmailHash { get; set; } = [];

    public byte[] OTPHash { get; set; } = [];
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsVerified { get; set; }
    public bool IsConsumed { get; set; }
    public int AttemptCount { get; set; }

    /// <summary>Set when a newer code is issued for the same mailbox.</summary>
    public DateTime? InvalidatedAt { get; set; }

    public string? RequestIp { get; set; }
}
