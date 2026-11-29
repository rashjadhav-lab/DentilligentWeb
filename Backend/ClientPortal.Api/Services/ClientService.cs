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

    public static string NormaliseEmail(string? email) => (email ?? "").Trim().ToLowerInvariant();
}
