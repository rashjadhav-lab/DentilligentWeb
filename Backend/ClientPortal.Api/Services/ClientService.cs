using ClientPortal.Api.Data;
using ClientPortal.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ClientPortal.Api.Services;

public interface IClientService
{
    Task<Client?> GetByIdAsync(int clientId, CancellationToken ct = default);

    /// <summary>
    /// All accounts whose stored email matches, ignoring surrounding spaces and letter case.
    /// EmailAddress is not unique in production, so callers must handle 0, 1 or many results.
    /// </summary>
    Task<IReadOnlyList<Client>> FindByEmailAsync(string email, CancellationToken ct = default);

    /// <summary>Accounts whose normalised email has the given SHA-256 hash.</summary>
    Task<IReadOnlyList<Client>> FindByEmailHashAsync(byte[] emailHash, CancellationToken ct = default);
}

public sealed class ClientService(ApplicationDbContext db) : IClientService
{
    public Task<Client?> GetByIdAsync(int clientId, CancellationToken ct = default) =>
        db.Clients.AsNoTracking().FirstOrDefaultAsync(c => c.ClientID == clientId, ct);

    public async Task<IReadOnlyList<Client>> FindByEmailAsync(string email, CancellationToken ct = default)
    {
        var normalised = NormaliseEmail(email);
        if (normalised.Length == 0) return [];

        // Parameterised. TRIM handles stored whitespace; LOWER makes the match case-insensitive
        // regardless of column collation (production is utf8mb3_general_ci, already case-insensitive).
        return await db.Clients.AsNoTracking()
            .Where(c => c.EmailAddress.Trim().ToLower() == normalised)
            .OrderBy(c => c.ClientID)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Client>> FindByEmailHashAsync(byte[] emailHash, CancellationToken ct = default)
    {
        // The OTP table stores only SHA-256(normalised email). Recompute it in MySQL to find the accounts
        // again after verification, without the portal ever storing the address. Parameterised.
        var hex = Convert.ToHexString(emailHash).ToLowerInvariant();
        var ids = await db.Database
            .SqlQuery<int>($"SELECT ClientID AS Value FROM ClientDetails WHERE TRIM(EmailAddress) <> '' AND SHA2(LOWER(TRIM(EmailAddress)), 256) = {hex}")
            .ToListAsync(ct);
        if (ids.Count == 0) return [];
        return await db.Clients.AsNoTracking().Where(c => ids.Contains(c.ClientID)).OrderBy(c => c.ClientID).ToListAsync(ct);
    }

    public static string NormaliseEmail(string? email) => (email ?? "").Trim().ToLowerInvariant();
}
