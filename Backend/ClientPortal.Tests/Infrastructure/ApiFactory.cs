using ClientPortal.Api.Services;
using ClientPortal.Tests.Database;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using MySqlConnector;

namespace ClientPortal.Tests.Infrastructure;

/// <summary>
/// Boots the real API in-memory against the LOCAL replica database, with a controllable clock and an
/// in-memory email outbox. Each instance has its own clock range (one day apart) so tests that use the
/// same seeded email never share OTP cooldowns.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private static int _instance;
    private readonly Dictionary<string, string?> _settings;

    public const string TestJwtSecret = "test-jwt-secret-for-automated-tests-only-0123456789";

    public FakeTimeProvider Clock { get; }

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
        Environment.SetEnvironmentVariable("JWT_SECRET", TestJwtSecret);
    }

    public ApiFactory() : this(new Dictionary<string, string?>()) { }

    internal ApiFactory(Dictionary<string, string?> settings)
    {
        _settings = settings;
        var n = Interlocked.Increment(ref _instance);
        Clock = new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero).AddDays(n));
        MigratedDatabase.EnsureAsync().GetAwaiter().GetResult();
    }

    public InMemoryEmailSender Outbox => (InMemoryEmailSender)Services.GetRequiredService<IEmailSender>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        foreach (var (k, v) in _settings) builder.UseSetting(k, v);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            // Cleanup job would delete rows belonging to tests running in parallel.
            var cleanup = services.Single(d => d.ImplementationType == typeof(OtpCleanupService));
            services.Remove(cleanup);
        });
    }
}
