using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using ClientPortal.Api.Configuration;

namespace ClientPortal.Api.Services;

public sealed record EmailMessage(string To, string Subject, string TextBody, string HtmlBody);

public interface IEmailSender
{
    /// <summary>Sends one email. Throws <see cref="EmailDeliveryException"/> on failure.</summary>
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

public sealed class EmailDeliveryException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Builds the OTP email. The body contains the code, so it must never be logged.</summary>
public static class OtpEmailTemplate
{
    public static EmailMessage Build(string to, string code, TimeSpan lifetime)
    {
        var minutes = (int)lifetime.TotalMinutes;
        var text =
            $"Your Dentilligent client portal login code is {code}\n\n" +
            $"It expires in {minutes} minutes and can be used once.\n\n" +
            "If you did not try to sign in, you can ignore this email. Never share this code with anyone, " +
            "including Dentilligent staff.";
        var html = $"""
            <div style="font-family:Arial,Helvetica,sans-serif;max-width:480px;margin:0 auto;color:#1f2937">
              <h2 style="color:#0f4c81;margin-bottom:4px">Dentilligent Client Portal</h2>
              <p>Your login code is:</p>
              <p style="font-size:32px;font-weight:bold;letter-spacing:8px;margin:16px 0">{code}</p>
              <p>It expires in {minutes} minutes and can be used once.</p>
              <p style="color:#6b7280;font-size:13px">If you did not try to sign in, ignore this email.
                 Never share this code with anyone, including Dentilligent staff.</p>
            </div>
            """;
        // Subject deliberately does not contain the code (lock-screen previews).
        return new EmailMessage(to, "Your Dentilligent login code", text, html);
    }
}

/// <summary>Production sender: Brevo transactional email HTTPS API (free plan 300/day).</summary>
public sealed class BrevoEmailSender(HttpClient http, EmailOptions options, ILogger<BrevoEmailSender> logger)
    : IEmailSender
{
    public async Task SendAsync(EmailMessage m, CancellationToken ct = default)
    {
        var payload = new BrevoPayload(
            new BrevoContact(options.FromAddress, options.FromName),
            [new BrevoContact(m.To, null)],
            m.Subject, m.HtmlBody, m.TextBody);

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "/v3/smtp/email")
                {
                    Content = JsonContent.Create(payload),
                };
                req.Headers.Add("api-key", options.BrevoApiKey);
                using var res = await http.SendAsync(req, ct);
                if (res.IsSuccessStatusCode)
                {
                    logger.LogInformation("Email sent to {Recipient}", Masking.Email(m.To));
                    return;
                }
                var status = (int)res.StatusCode;
                logger.LogWarning("Email provider returned {Status} for {Recipient} (attempt {Attempt})",
                    status, Masking.Email(m.To), attempt);
                if (status < 500 && status != 429) break; // permanent error: do not retry
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                logger.LogWarning("Email send failed for {Recipient} (attempt {Attempt}): {Error}",
                    Masking.Email(m.To), attempt, ex.GetType().Name);
            }
            if (attempt == 1) await Task.Delay(TimeSpan.FromMilliseconds(500), ct);
        }
        throw new EmailDeliveryException("Email could not be delivered.");
    }

    private sealed record BrevoContact(
        [property: JsonPropertyName("email")] string Email,
        [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name);

    private sealed record BrevoPayload(
        [property: JsonPropertyName("sender")] BrevoContact Sender,
        [property: JsonPropertyName("to")] BrevoContact[] To,
        [property: JsonPropertyName("subject")] string Subject,
        [property: JsonPropertyName("htmlContent")] string HtmlContent,
        [property: JsonPropertyName("textContent")] string TextContent);
}

/// <summary>
/// Development only: writes each email as a .eml file into a git-ignored folder so a developer can read
/// the code without a real mailbox. Refused in Production by <see cref="EmailOptions"/>.
/// </summary>
public sealed class FileEmailSender(EmailOptions options, ILogger<FileEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage m, CancellationToken ct = default)
    {
        Directory.CreateDirectory(options.FileOutputDirectory);
        var path = Path.Combine(options.FileOutputDirectory,
            $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.eml");
        await File.WriteAllTextAsync(path,
            $"To: {m.To}\r\nSubject: {m.Subject}\r\nContent-Type: text/plain; charset=utf-8\r\n\r\n{m.TextBody}", ct);
        logger.LogInformation("Dev email for {Recipient} written to {Folder}",
            Masking.Email(m.To), options.FileOutputDirectory);
    }
}

/// <summary>Automated tests only: keeps messages in memory.</summary>
public sealed class InMemoryEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Sent { get; } = new();
    public bool FailNext { get; set; }

    public Task SendAsync(EmailMessage m, CancellationToken ct = default)
    {
        if (FailNext) { FailNext = false; throw new EmailDeliveryException("Simulated failure"); }
        Sent.Enqueue(m);
        return Task.CompletedTask;
    }
}
