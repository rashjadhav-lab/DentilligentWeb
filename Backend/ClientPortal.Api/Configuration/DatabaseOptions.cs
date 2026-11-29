using MySql.Data.MySqlClient;

namespace ClientPortal.Api.Configuration;

/// <summary>
/// MySQL settings read from environment variables (MYSQL_HOST, MYSQL_PORT, MYSQL_DATABASE,
/// MYSQL_USER, MYSQL_PASSWORD). Never hardcode credentials.
/// </summary>
public sealed class DatabaseOptions
{
    public string Host { get; init; } = "";
    public uint Port { get; init; } = 3306;
    public string Database { get; init; } = "";
    public string User { get; init; } = "";
    public string Password { get; init; } = "";

    public static DatabaseOptions FromConfiguration(IConfiguration config)
    {
        var options = new DatabaseOptions
        {
            Host = config["MYSQL_HOST"] ?? "",
            Port = uint.TryParse(config["MYSQL_PORT"], out var p) ? p : 3306,
            Database = config["MYSQL_DATABASE"] ?? "",
            User = config["MYSQL_USER"] ?? "",
            Password = config["MYSQL_PASSWORD"] ?? "",
        };
        options.Validate();
        return options;
    }

    public void Validate()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(Host)) missing.Add("MYSQL_HOST");
        if (string.IsNullOrWhiteSpace(Database)) missing.Add("MYSQL_DATABASE");
        if (string.IsNullOrWhiteSpace(User)) missing.Add("MYSQL_USER");
        if (missing.Count > 0)
            throw new InvalidOperationException(
                $"Missing required database configuration: {string.Join(", ", missing)}.");
    }

    public string BuildConnectionString() => new MySqlConnectionStringBuilder
    {
        Server = Host,
        Port = Port,
        Database = Database,
        UserID = User,
        Password = Password,
        // Production DB stores times as server SYSTEM time zone; the portal writes UTC explicitly.
        ConnectionTimeout = 10,
        DefaultCommandTimeout = 30,
        Pooling = true,
        MaximumPoolSize = 50,
        SslMode = MySqlSslMode.Preferred,
        CharacterSet = "utf8mb4",
        // Treat CHAR(36) (ClientSession.SessionId) as text, not as a GUID.
        OldGuids = true,
    }.ConnectionString;
}
