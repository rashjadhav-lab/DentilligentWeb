using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace ClientPortal.Api.Configuration;

/// <summary>
/// JWT and session settings from environment variables:
/// JWT_SECRET (min 32 chars), JWT_ISSUER, JWT_AUDIENCE, JWT_LIFETIME_MINUTES (30), SESSION_ABSOLUTE_HOURS (8).
/// </summary>
public sealed class JwtOptions
{
    public string Secret { get; init; } = "";
    public string Issuer { get; init; } = "ClientPortal";
    public string Audience { get; init; } = "ClientPortalUsers";

    /// <summary>Access token lifetime. Renewed (sliding) while the user is active.</summary>
    public TimeSpan Lifetime { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>Hard cap on a login session, however active the user is.</summary>
    public TimeSpan AbsoluteLifetime { get; init; } = TimeSpan.FromHours(8);

    /// <summary>True in production: cookies get the Secure flag and the __Host- prefix (HTTPS only).</summary>
    public bool SecureCookies { get; init; } = true;

    public string CookieName => SecureCookies ? "__Host-cp_session" : "cp_session";
    public string AntiforgeryCookieName => SecureCookies ? "__Host-cp_af" : "cp_af";

    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(Secret));

    public static JwtOptions FromConfiguration(IConfiguration config, IHostEnvironment env)
    {
        var secret = config["JWT_SECRET"] ?? "";
        if (secret.Length < 32)
            throw new InvalidOperationException("JWT_SECRET must be set and at least 32 characters long.");

        return new JwtOptions
        {
            Secret = secret,
            Issuer = config["JWT_ISSUER"] is { Length: > 0 } i ? i : "ClientPortal",
            Audience = config["JWT_AUDIENCE"] is { Length: > 0 } a ? a : "ClientPortalUsers",
            Lifetime = TimeSpan.FromMinutes(int.TryParse(config["JWT_LIFETIME_MINUTES"], out var m) && m > 0 ? m : 30),
            AbsoluteLifetime = TimeSpan.FromHours(int.TryParse(config["SESSION_ABSOLUTE_HOURS"], out var h) && h > 0 ? h : 8),
            // Plain-HTTP cookies only for local development and automated tests.
            SecureCookies = !(env.IsDevelopment() || env.IsEnvironment("Testing")),
        };
    }
}
