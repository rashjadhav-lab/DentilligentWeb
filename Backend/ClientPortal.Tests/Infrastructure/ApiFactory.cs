using ClientPortal.Tests.Database;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using MySqlConnector;

namespace ClientPortal.Tests.Infrastructure;

/// <summary>Boots the real API in-memory against the LOCAL replica database.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    static ApiFactory()
    {
        var cs = new MySqlConnectionStringBuilder(TestDatabase.ConnectionString);
        Environment.SetEnvironmentVariable("MYSQL_HOST", cs.Server);
        Environment.SetEnvironmentVariable("MYSQL_PORT", cs.Port.ToString());
        Environment.SetEnvironmentVariable("MYSQL_DATABASE", cs.Database);
        Environment.SetEnvironmentVariable("MYSQL_USER", cs.UserID);
        Environment.SetEnvironmentVariable("MYSQL_PASSWORD", cs.Password);
        Environment.SetEnvironmentVariable("OTP_PEPPER", new string('t', 48));
        Environment.SetEnvironmentVariable("EMAIL_PROVIDER", "Memory");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Testing");
}
