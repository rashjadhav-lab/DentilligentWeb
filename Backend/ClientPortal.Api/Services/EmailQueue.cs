using System.Threading.Channels;

namespace ClientPortal.Api.Services;

/// <summary>
/// Emails are sent in the background so the API answers in the same time whether or not an
/// email was actually sent (prevents account discovery by timing) and stays fast if Brevo is slow.
/// </summary>
public sealed class EmailQueue
{
    private readonly Channel<EmailMessage> _channel =
        Channel.CreateBounded<EmailMessage>(new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite });

    public bool TryEnqueue(EmailMessage message) => _channel.Writer.TryWrite(message);

    public IAsyncEnumerable<EmailMessage> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

public sealed class EmailDispatcher(EmailQueue queue, IServiceScopeFactory scopes, ILogger<EmailDispatcher> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IEmailSender>().SendAsync(message, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogError("OTP email to {Recipient} failed: {Error}", Masking.Email(message.To), ex.GetType().Name);
            }
        }
    }
}

/// <summary>Deletes stale OTP rows every hour.</summary>
public sealed class OtpCleanupService(IServiceScopeFactory scopes, ILogger<OtpCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var deleted = await scope.ServiceProvider.GetRequiredService<IOtpService>().PurgeExpiredAsync(stoppingToken);
                var sessions = await scope.ServiceProvider.GetRequiredService<ISessionService>().PurgeExpiredAsync(stoppingToken);
                if (deleted + sessions > 0)
                    logger.LogInformation("Purged {Otps} expired OTP rows and {Sessions} old sessions", deleted, sessions);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "OTP cleanup failed"); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
