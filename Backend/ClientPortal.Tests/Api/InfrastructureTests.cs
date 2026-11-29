using System.Net;
using System.Text.Json;
using ClientPortal.Api.Configuration;
using ClientPortal.Api.Middleware;
using ClientPortal.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClientPortal.Tests.Api;

[Collection(ApiCollection.Name)]
public class InfrastructureTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Liveness_endpoint_is_healthy()
    {
        var res = await factory.CreateClient().GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Readiness_endpoint_checks_database()
    {
        var res = await factory.CreateClient().GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("Healthy", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Security_headers_are_present()
    {
        var res = await factory.CreateClient().GetAsync("/health/live");
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
        Assert.True(res.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task Unknown_route_requires_login_and_reveals_nothing()
    {
        // Secure-by-default fallback policy: anonymous callers cannot probe which routes exist.
        var res = await factory.CreateClient().GetAsync("/api/does-not-exist");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Exception_handler_returns_problem_details_without_internal_details()
    {
        var ctx = new DefaultHttpContext { TraceIdentifier = "trace-123" };
        ctx.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);

        await handler.TryHandleAsync(ctx, new InvalidOperationException("SECRET connection string"), default);

        ctx.Response.Body.Position = 0;
        var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        Assert.Equal(500, ctx.Response.StatusCode);
        Assert.StartsWith("application/problem+json", ctx.Response.ContentType);
        Assert.DoesNotContain("SECRET", body);
        Assert.Equal("trace-123", JsonDocument.Parse(body).RootElement.GetProperty("traceId").GetString());
    }

    [Fact]
    public void Missing_database_configuration_fails_fast_with_clear_message()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        var ex = Assert.Throws<InvalidOperationException>(() => DatabaseOptions.FromConfiguration(config));
        Assert.Contains("MYSQL_HOST", ex.Message);
        Assert.Contains("MYSQL_DATABASE", ex.Message);
        Assert.Contains("MYSQL_USER", ex.Message);
    }

    [Fact]
    public void Connection_string_is_built_from_configuration()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MYSQL_HOST"] = "db.example", ["MYSQL_PORT"] = "3307", ["MYSQL_DATABASE"] = "x",
            ["MYSQL_USER"] = "u", ["MYSQL_PASSWORD"] = "p",
        }).Build();
        var cs = DatabaseOptions.FromConfiguration(config).BuildConnectionString();
        Assert.Contains("server=db.example", cs, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("port=3307", cs, StringComparison.OrdinalIgnoreCase);
    }
}
