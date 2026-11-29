namespace ClientPortal.Api.Models;

/// <summary>
/// Server-side record of a login session (JWT jti). Enables real logout and instant revocation.
/// Portal-owned table ClientSession. Logic arrives in M5.
/// </summary>
public sealed class ClientSession
{
    public string SessionId { get; set; } = "";
    public int ClientID { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}
