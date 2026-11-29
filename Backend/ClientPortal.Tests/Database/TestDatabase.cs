using MySqlConnector;

namespace ClientPortal.Tests.Database;

/// <summary>
/// Connection to the LOCAL replica database used by tests.
/// Set TEST_MYSQL_CONNECTION to override. Never point this at production.
/// </summary>
public static class TestDatabase
{
    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("TEST_MYSQL_CONNECTION")
        ?? "Server=127.0.0.1;Port=3306;Database=clientportal_dev;User ID=portal;Password=portal_dev_only;";

    public static async Task<MySqlConnection> OpenAsync()
    {
        var conn = new MySqlConnection(ConnectionString);
        await conn.OpenAsync();
        return conn;
    }
}
