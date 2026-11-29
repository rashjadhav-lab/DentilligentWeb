using ClientPortal.Tests.Database;
using MySqlConnector;

namespace ClientPortal.Tests.Infrastructure;

/// <summary>
/// Applies the exact production script db/migrations/001_*.sql to the local replica once per test run,
/// so tests exercise the same SQL the owner will run on production.
/// </summary>
public static class MigratedDatabase
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static bool _done;

    public static async Task EnsureAsync()
    {
        if (_done) return;
        await Gate.WaitAsync();
        try
        {
            if (_done) return;
            await using var conn = await TestDatabase.OpenAsync();
            await using (var check = new MySqlCommand(
                "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ClientOTP'", conn))
            {
                if (Convert.ToInt64(await check.ExecuteScalarAsync()) == 0)
                {
                    var script = await File.ReadAllTextAsync(ScriptPath());
                    await using var cmd = new MySqlCommand(script, conn);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            // Fresh OTP/session state for every test run (LOCAL replica only).
            await using (var clean = new MySqlCommand("DELETE FROM ClientOTP; DELETE FROM ClientSession;", conn))
                await clean.ExecuteNonQueryAsync();
            _done = true;
        }
        finally { Gate.Release(); }
    }

    private static string ScriptPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "db", "migrations")))
            dir = dir.Parent;
        if (dir is null) throw new DirectoryNotFoundException("db/migrations not found");
        return Path.Combine(dir.FullName, "db", "migrations", "001_AddClientOtpAndSession.sql");
    }
}
