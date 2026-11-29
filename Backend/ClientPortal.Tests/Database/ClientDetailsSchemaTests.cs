using MySqlConnector;

namespace ClientPortal.Tests.Database;

/// <summary>
/// Guards the rule "ClientDetails must never be altered".
/// The expected list is the production DDL supplied by the business. If any migration
/// or code change alters the table, these tests fail.
/// </summary>
public class ClientDetailsSchemaTests : IAsyncLifetime
{
    // Run AFTER the portal migration so these tests prove the migration left ClientDetails untouched.
    public Task InitializeAsync() => ClientPortal.Tests.Infrastructure.MigratedDatabase.EnsureAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    // (column, COLUMN_TYPE, IS_NULLABLE, COLUMN_DEFAULT, EXTRA) in ordinal order
    private static readonly (string Name, string Type, string Nullable, string? Default, string Extra)[] Expected =
    {
        ("ClientID",       "int",            "NO",  null, "auto_increment"),
        ("Name",           "text",           "YES", null, ""),
        ("Phone",          "bigint",         "YES", null, ""),
        ("Address",        "longtext",       "YES", null, ""),
        ("EmailAddress",   "text",           "NO",  null, ""),
        ("Password",       "text",           "NO",  null, ""),
        ("IsAdmin",        "tinyint(1)",     "NO",  "0",  ""),
        ("IsActive",       "tinyint(1)",     "NO",  "0",  ""),
        ("StateCode",      "varchar(100)",   "YES", null, ""),
        ("City",           "varchar(500)",   "YES", null, ""),
        ("ScannerID",      "int",            "YES", "0",  ""),
        ("OtherPhone",     "varchar(45)",    "YES", null, ""),
        ("LoginTypesID",   "int",            "YES", "1",  ""),
        ("DeliveryBoyID",  "int",            "YES", null, ""),
        ("Area",           "varchar(100)",   "YES", null, ""),
        ("IsContinue",     "tinyint(1)",     "YES", "1",  ""),
        ("SplInstruction", "mediumtext",     "NO",  null, ""),
        ("Lat",            "decimal(10,6)",  "YES", null, ""),
        ("Lng",            "decimal(10,6)",  "YES", null, ""),
        ("GPSAddress",     "mediumtext",     "YES", null, ""),
    };

    [Fact]
    public async Task ClientDetails_columns_match_production_definition_exactly()
    {
        await using var conn = await TestDatabase.OpenAsync();
        await using var cmd = new MySqlCommand(@"
            SELECT COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLUMN_DEFAULT, EXTRA
            FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ClientDetails'
            ORDER BY ORDINAL_POSITION", conn);

        var actual = new List<(string, string, string, string?, string)>();
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync())
                actual.Add((r.GetString(0), r.GetString(1), r.GetString(2),
                            r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4)));

        Assert.Equal(Expected.Length, actual.Count);
        for (var i = 0; i < Expected.Length; i++)
            Assert.Equal(Expected[i], actual[i]);
    }

    [Fact]
    public async Task ClientDetails_primary_key_is_ClientID_only()
    {
        await using var conn = await TestDatabase.OpenAsync();
        await using var cmd = new MySqlCommand(@"
            SELECT GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX)
            FROM information_schema.STATISTICS
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ClientDetails' AND INDEX_NAME = 'PRIMARY'", conn);
        Assert.Equal("ClientID", (string?)await cmd.ExecuteScalarAsync());
    }

    [Fact]
    public async Task ClientDetails_engine_and_collation_match_production()
    {
        // Production: MyISAM, utf8mb3_general_ci (confirmed 2026-11-29).
        await using var conn = await TestDatabase.OpenAsync();
        await using var cmd = new MySqlCommand(@"
            SELECT CONCAT(ENGINE, '|', TABLE_COLLATION) FROM information_schema.TABLES
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ClientDetails'", conn);
        Assert.Equal("MyISAM|utf8mb3_general_ci", (string?)await cmd.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Replica_seed_contains_duplicate_email_cases()
    {
        // Duplicate detection must use trimmed, case-insensitive comparison.
        await using var conn = await TestDatabase.OpenAsync();
        await using var cmd = new MySqlCommand(@"
            SELECT COUNT(*) FROM ClientDetails
            WHERE LOWER(TRIM(EmailAddress)) = @e AND IsActive = 1", conn);
        cmd.Parameters.AddWithValue("@e", "dup@test.local");
        Assert.Equal(2L, Convert.ToInt64(await cmd.ExecuteScalarAsync()));
    }

    [Fact]
    public async Task Portal_tables_exist_as_InnoDB_without_foreign_keys_to_ClientDetails()
    {
        await using var conn = await TestDatabase.OpenAsync();
        await using var cmd = new MySqlCommand(@"
            SELECT GROUP_CONCAT(CONCAT(TABLE_NAME, ':', ENGINE) ORDER BY TABLE_NAME)
            FROM information_schema.TABLES
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN ('ClientOTP', 'ClientSession')", conn);
        Assert.Equal("ClientOTP:InnoDB,ClientSession:InnoDB", (string?)await cmd.ExecuteScalarAsync());

        await using var fk = new MySqlCommand(@"
            SELECT COUNT(*) FROM information_schema.KEY_COLUMN_USAGE
            WHERE TABLE_SCHEMA = DATABASE() AND REFERENCED_TABLE_NAME = 'ClientDetails'", conn);
        Assert.Equal(0L, Convert.ToInt64(await fk.ExecuteScalarAsync()));
    }
}
