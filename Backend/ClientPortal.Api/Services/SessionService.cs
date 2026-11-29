using System.Security.Claims;
using ClientPortal.Api.Configuration;
using ClientPortal.Api.Data;
using ClientPortal.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ClientPortal.Api.Services;

public static class PortalClaims
{
    public const string ClientId = "sub";
    public const string SessionId = "jti";
    public const string Role = "role";
    public const string Name = "name";
    public const string AdminRole = "Admin";
    public const string ClientRole = "Client";

    /// <summary>The authenticated ClientID. Always taken from the validated token, never from the request.</summary>
    public static int GetClientId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClientId) ?? throw new InvalidOperationException("Not authenticated."));

    public static string GetSessionId(this ClaimsPrincipal user) =>
        user.FindFirstValue(SessionId) ?? throw new InvalidOperationException("Not authenticated.");
}

public sealed record IssuedToken(string Token, DateTime ExpiresAt);

public interface ISessionService
{
    /// <summary>Creates a server-side session row and its first token.</summary>
    Task<(ClientSession Session, IssuedToken Token, ClaimsPrincipal Principal)> CreateAsync(
        Client client, string? ip, string? userAgent, CancellationToken ct = default);

    IssuedToken IssueToken(ClientSession session, Client client);

    /// <summary>Returns the session if it exists, belongs to the client, is not revoked and not past its hard expiry.</summary>
    Task<ClientSession?> GetActiveAsync(string sessionId, int clientId, CancellationToken ct = default);

    Task RevokeAsync(string sessionId, CancellationToken ct = default);

    /// <summary>Start time of the client's previous session (before the given one), if any.</summary>
    Task<DateTime?> GetPreviousSignInAsync(int clientId, string currentSessionId, CancellationToken ct = default);

    Task<int> PurgeExpiredAsync(CancellationToken ct = default);
}

public sealed class SessionService(ApplicationDbContext db, JwtOptions options, TimeProvider clock) : ISessionService
{
    private static readonly JsonWebTokenHandler Handler = new();

    public async Task<(ClientSession, IssuedToken, ClaimsPrincipal)> CreateAsync(
        Client client, string? ip, string? userAgent, CancellationToken ct = default)
    {
        var now = Now();
        var session = new ClientSession
        {
            SessionId = Guid.NewGuid().ToString(),
            ClientID = client.ClientID,
            CreatedAt = now,
            ExpiresAt = now + options.AbsoluteLifetime,
            IpAddress = ip,
            UserAgent = userAgent is { Length: > 255 } ? userAgent[..255] : userAgent,
        };
        db.ClientSessions.Add(session);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();

        return (session, IssueToken(session, client), BuildPrincipal(session, client));
    }

    public IssuedToken IssueToken(ClientSession session, Client client)
    {
        var now = Now();
        var expires = Min(now + options.Lifetime, session.ExpiresAt);
        var token = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Subject = new ClaimsIdentity(Claims(session, client)),
            SigningCredentials = new SigningCredentials(options.SigningKey, SecurityAlgorithms.HmacSha256),
        });
        return new IssuedToken(token, expires);
    }

    public async Task<ClientSession?> GetActiveAsync(string sessionId, int clientId, CancellationToken ct = default)
    {
        if (!Guid.TryParse(sessionId, out _)) return null;
        var now = Now();
        return await db.ClientSessions.AsNoTracking().FirstOrDefaultAsync(s =>
            s.SessionId == sessionId && s.ClientID == clientId && s.RevokedAt == null && s.ExpiresAt > now, ct);
    }

    public Task RevokeAsync(string sessionId, CancellationToken ct = default)
    {
        var now = Now();
        return db.ClientSessions.Where(s => s.SessionId == sessionId && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
    }

    public async Task<DateTime?> GetPreviousSignInAsync(int clientId, string currentSessionId, CancellationToken ct = default) =>
        await db.ClientSessions.AsNoTracking()
            .Where(s => s.ClientID == clientId && s.SessionId != currentSessionId)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => (DateTime?)s.CreatedAt)
            .FirstOrDefaultAsync(ct);

    public Task<int> PurgeExpiredAsync(CancellationToken ct = default)
    {
        // Keep 30 days so "last sign-in" stays meaningful.
        var cutoff = Now().AddDays(-30);
        return db.ClientSessions.Where(s => s.ExpiresAt < cutoff).ExecuteDeleteAsync(ct);
    }

    public static ClaimsPrincipal BuildPrincipal(ClientSession session, Client client) =>
        new(new ClaimsIdentity(Claims(session, client), "PortalSession", PortalClaims.Name, PortalClaims.Role));

    private static IEnumerable<Claim> Claims(ClientSession session, Client client) =>
    [
        new(PortalClaims.ClientId, client.ClientID.ToString()),
        new(PortalClaims.SessionId, session.SessionId),
        new(PortalClaims.Name, client.Name ?? ""),
        new(PortalClaims.Role, client.IsAdmin ? PortalClaims.AdminRole : PortalClaims.ClientRole),
    ];

    private DateTime Now()
    {
        var t = clock.GetUtcNow().UtcDateTime;
        return new DateTime(t.Ticks - t.Ticks % 10, DateTimeKind.Utc);
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
