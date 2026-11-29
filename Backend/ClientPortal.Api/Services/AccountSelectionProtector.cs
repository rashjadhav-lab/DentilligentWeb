using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace ClientPortal.Api.Services;

/// <summary>
/// After a correct OTP for an email shared by several accounts, the browser receives a short-lived,
/// encrypted and signed token listing exactly which ClientIDs it may choose. The server never trusts
/// a ClientID from the browser unless it is inside a valid token.
/// </summary>
public sealed class AccountSelectionProtector(IDataProtectionProvider provider, TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private readonly ITimeLimitedDataProtector _protector =
        provider.CreateProtector("ClientPortal.AccountSelection.v1").ToTimeLimitedDataProtector();

    public string Create(IEnumerable<int> clientIds) =>
        _protector.Protect(JsonSerializer.Serialize(clientIds.ToArray()), clock.GetUtcNow() + Lifetime);

    /// <summary>Returns the allowed ClientIDs, or null if the token is invalid, tampered with or expired.</summary>
    public IReadOnlySet<int>? Read(string token)
    {
        try
        {
            var json = _protector.Unprotect(token, out var expiry);
            if (expiry <= clock.GetUtcNow()) return null;
            return JsonSerializer.Deserialize<int[]>(json)?.ToHashSet();
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or FormatException or JsonException)
        {
            return null;
        }
    }
}
