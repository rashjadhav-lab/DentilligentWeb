using System.Net;
using System.Text.Json;
using ClientPortal.Api.Configuration;
using ClientPortal.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClientPortal.Tests.Services;

public class EmailServiceTests
{
    private static readonly EmailOptions Brevo = new()
    {
        Provider = EmailProvider.Brevo, BrevoApiKey = "test-key", FromAddress = "noreply@example.com",
    };

    [Fact]
    public void Template_puts_code_in_body_but_not_subject()
    {
        var m = OtpEmailTemplate.Build("client@example.com", "482913", TimeSpan.FromMinutes(5));
        Assert.Contains("482913", m.TextBody);
        Assert.Contains("482913", m.HtmlBody);
        Assert.DoesNotContain("482913", m.Subject);
        Assert.Contains("5 minutes", m.TextBody);
    }

    [Fact]
    public async Task Brevo_sender_posts_expected_payload_with_api_key()
    {
        var handler = new StubHandler(HttpStatusCode.Created);
        var sender = new BrevoEmailSender(Client(handler), Brevo, new CapturingLogger<BrevoEmailSender>());

        await sender.SendAsync(OtpEmailTemplate.Build("client@example.com", "482913", TimeSpan.FromMinutes(5)));

        var req = Assert.Single(handler.Requests);
        Assert.Equal("/v3/smtp/email", req.Path);
        Assert.Equal("test-key", req.ApiKey);
        using var json = JsonDocument.Parse(req.Body);
        Assert.Equal("noreply@example.com", json.RootElement.GetProperty("sender").GetProperty("email").GetString());
        Assert.Equal("client@example.com", json.RootElement.GetProperty("to")[0].GetProperty("email").GetString());
    }

    [Fact]
    public async Task Brevo_sender_retries_once_on_server_error_then_throws()
    {
        var handler = new StubHandler(HttpStatusCode.BadGateway);
        var sender = new BrevoEmailSender(Client(handler), Brevo, new CapturingLogger<BrevoEmailSender>());

        await Assert.ThrowsAsync<EmailDeliveryException>(() =>
            sender.SendAsync(OtpEmailTemplate.Build("client@example.com", "111111", TimeSpan.FromMinutes(5))));
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Brevo_sender_does_not_retry_permanent_errors()
    {
        var handler = new StubHandler(HttpStatusCode.Unauthorized);
        var sender = new BrevoEmailSender(Client(handler), Brevo, new CapturingLogger<BrevoEmailSender>());

        await Assert.ThrowsAsync<EmailDeliveryException>(() =>
            sender.SendAsync(OtpEmailTemplate.Build("client@example.com", "111111", TimeSpan.FromMinutes(5))));
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Created)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Logs_never_contain_the_code_or_full_email(HttpStatusCode status)
    {
        var logger = new CapturingLogger<BrevoEmailSender>();
        var sender = new BrevoEmailSender(Client(new StubHandler(status)), Brevo, logger);
        try { await sender.SendAsync(OtpEmailTemplate.Build("client@example.com", "482913", TimeSpan.FromMinutes(5))); }
        catch (EmailDeliveryException) { }

        Assert.NotEmpty(logger.Lines);
        Assert.All(logger.Lines, l =>
        {
            Assert.DoesNotContain("482913", l);
            Assert.DoesNotContain("client@example.com", l);
        });
    }

    [Fact]
    public void Masking_hides_local_part()
    {
        Assert.Equal("c***@example.com", Masking.Email("client@example.com"));
        Assert.Equal("***", Masking.Email(""));
        Assert.Equal("***", Masking.Email("no-at-sign"));
    }

    [Fact]
    public void Production_refuses_non_brevo_provider()
    {
        var cfg = Config(new() { ["EMAIL_PROVIDER"] = "file" });
        Assert.Throws<InvalidOperationException>(() => EmailOptions.FromConfiguration(cfg, Env("Production")));
    }

    [Fact]
    public void Brevo_requires_api_key_and_sender()
    {
        var cfg = Config(new() { ["EMAIL_PROVIDER"] = "brevo" });
        Assert.Throws<InvalidOperationException>(() => EmailOptions.FromConfiguration(cfg, Env("Development")));
    }

    [Fact]
    public void Development_defaults_to_file_provider()
    {
        Assert.Equal(EmailProvider.File, EmailOptions.FromConfiguration(Config(new()), Env("Development")).Provider);
    }

    [Fact]
    public async Task File_sender_writes_eml_for_local_development()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var sender = new FileEmailSender(new EmailOptions { Provider = EmailProvider.File, FileOutputDirectory = dir },
            new CapturingLogger<FileEmailSender>());
        await sender.SendAsync(OtpEmailTemplate.Build("client@example.com", "246810", TimeSpan.FromMinutes(5)));

        var file = Assert.Single(Directory.GetFiles(dir, "*.eml"));
        Assert.Contains("246810", await File.ReadAllTextAsync(file));
        Directory.Delete(dir, true);
    }

    private static HttpClient Client(HttpMessageHandler h) => new(h) { BaseAddress = new Uri("https://brevo.test") };

    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static IHostEnvironment Env(string name) => new StubEnv { EnvironmentName = name };

    private sealed class StubEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "";
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed record Captured(string Path, string? ApiKey, string Body);

    private sealed class StubHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public List<Captured> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Requests.Add(new Captured(r.RequestUri!.AbsolutePath,
                r.Headers.TryGetValues("api-key", out var k) ? k.Single() : null,
                await r.Content!.ReadAsStringAsync(ct)));
            return new HttpResponseMessage(status);
        }
    }
}

public sealed class CapturingLogger<T> : ILogger<T>
{
    public List<string> Lines { get; } = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> f) =>
        Lines.Add(f(state, ex) + (ex is null ? "" : " " + ex));
}
