using System.Security.Cryptography;
using ClientPortal.Api.Configuration;
using ClientPortal.Api.DTOs;
using ClientPortal.Api.Models;

namespace ClientPortal.Api.Services;

public enum AuthOutcome { Ok, Throttled, InvalidCode, ExpiredCode, TooManyAttempts, InvalidSelection }

public sealed record SendOtpResult(AuthOutcome Outcome, OtpSentResponse? Response, TimeSpan RetryAfter);

public sealed record VerifyResult(AuthOutcome Outcome, VerifyOtpResponse? Response, Client? LoggedInClient);

public interface IAuthService
{
    Task<SendOtpResult> SendOtpAsync(string email, string? ip, CancellationToken ct = default);
    Task<SendOtpResult> ResendOtpAsync(string requestId, string? ip, CancellationToken ct = default);
    Task<VerifyResult> VerifyOtpAsync(string requestId, string code, CancellationToken ct = default);
    Task<VerifyResult> SelectAccountAsync(string selectionToken, int clientId, CancellationToken ct = default);
}

/// <summary>
/// Login flow. Rules (see docs/DECISIONS.md): email match only, no IsActive check, duplicates resolved by
/// an account picker after OTP. Every response is identical for registered and unknown emails.
/// </summary>
public sealed class AuthService(
    IClientService clients,
    IOtpService otps,
    OtpThrottle throttle,
    EmailQueue emailQueue,
    AccountSelectionProtector selection,
    OtpOptions options,
    ILogger<AuthService> logger) : IAuthService
{
    public const string SentMessage = "If this email is registered, a 6-digit login code has been sent to it.";

    public async Task<SendOtpResult> SendOtpAsync(string email, string? ip, CancellationToken ct = default)
    {
        var normalised = ClientService.NormaliseEmail(email);
        var key = Convert.ToHexString(OtpService.HashEmail(normalised));

        var gate = throttle.TryAcquire(key);
        if (!gate.Allowed) return new(AuthOutcome.Throttled, null, gate.RetryAfter);

        var matches = await clients.FindByEmailAsync(normalised, ct);
        if (matches.Count == 0)
        {
            logger.LogInformation("OTP requested for unregistered email {Email}", Masking.Email(normalised));
            return Decoy(key);
        }

        return await IssueAndSendAsync(normalised, matches[0], ip, ct);
    }

    public async Task<SendOtpResult> ResendOtpAsync(string requestId, string? ip, CancellationToken ct = default)
    {
        var existing = await otps.FindByRequestIdAsync(requestId, ct);
        if (existing is not null)
        {
            var key = Convert.ToHexString(existing.EmailHash);
            var gate = throttle.TryAcquire(key);
            if (!gate.Allowed) return new(AuthOutcome.Throttled, null, gate.RetryAfter);

            var accounts = await clients.FindByEmailHashAsync(existing.EmailHash, ct);
            if (accounts.Count == 0) return Decoy(key); // email changed since; behave like unknown
            return await IssueAndSendAsync(ClientService.NormaliseEmail(accounts[0].EmailAddress), accounts[0], ip, ct);
        }

        // Decoy from an earlier unknown-email request, or a made-up ID: same throttle, same response.
        var decoyKey = throttle.FindDecoy(requestId) ?? $"unknown:{requestId.ToLowerInvariant()}";
        var decoyGate = throttle.TryAcquire(decoyKey);
        return decoyGate.Allowed ? Decoy(decoyKey) : new(AuthOutcome.Throttled, null, decoyGate.RetryAfter);
    }

    public async Task<VerifyResult> VerifyOtpAsync(string requestId, string code, CancellationToken ct = default)
    {
        var result = await otps.VerifyAsync(requestId, code, ct);
        if (result.Status == OtpVerifyStatus.Invalid && throttle.FindDecoy(requestId) is not null)
            result = new OtpVerifyResult(throttle.VerifyDecoy(requestId));

        switch (result.Status)
        {
            case OtpVerifyStatus.Expired: return new(AuthOutcome.ExpiredCode, null, null);
            case OtpVerifyStatus.TooManyAttempts: return new(AuthOutcome.TooManyAttempts, null, null);
            case OtpVerifyStatus.Invalid: return new(AuthOutcome.InvalidCode, null, null);
        }

        var accounts = await clients.FindByEmailHashAsync(result.EmailHash!, ct);
        if (accounts.Count == 0) return new(AuthOutcome.InvalidCode, null, null);

        if (accounts.Count == 1)
        {
            logger.LogInformation("Client {ClientId} logged in", accounts[0].ClientID);
            return new(AuthOutcome.Ok, new VerifyOtpResponse(true, "Login successful", ToSummary(accounts[0])), accounts[0]);
        }

        logger.LogInformation("OTP verified for shared email; {Count} accounts offered", accounts.Count);
        return new(AuthOutcome.Ok, new VerifyOtpResponse(
            true, "Choose the account you want to open.", null,
            RequiresAccountSelection: true,
            Accounts: accounts.Select(a => new AccountChoiceDto(a.ClientID, a.Name, a.City)).ToList(),
            SelectionToken: selection.Create(accounts.Select(a => a.ClientID))), null);
    }

    public async Task<VerifyResult> SelectAccountAsync(string selectionToken, int clientId, CancellationToken ct = default)
    {
        var allowed = selection.Read(selectionToken);
        if (allowed is null || !allowed.Contains(clientId)) return new(AuthOutcome.InvalidSelection, null, null);

        var client = await clients.GetByIdAsync(clientId, ct);
        if (client is null) return new(AuthOutcome.InvalidSelection, null, null);

        logger.LogInformation("Client {ClientId} logged in via account picker", client.ClientID);
        return new(AuthOutcome.Ok, new VerifyOtpResponse(true, "Login successful", ToSummary(client)), client);
    }

    private async Task<SendOtpResult> IssueAndSendAsync(string normalised, Client client, string? ip, CancellationToken ct)
    {
        var issued = await otps.IssueAsync(normalised, client.ClientID, ip, ct);
        if (issued.Status != OtpIssueStatus.Issued)
            return new(AuthOutcome.Throttled, null, issued.RetryAfter); // DB backstop after an API restart

        var to = client.EmailAddress.Trim();
        if (!emailQueue.TryEnqueue(OtpEmailTemplate.Build(to, issued.Code!, options.Lifetime)))
            logger.LogError("Email queue full; OTP email to {Email} dropped", Masking.Email(to));

        return new(AuthOutcome.Ok, Sent(issued.RequestId!), TimeSpan.Zero);
    }

    private SendOtpResult Decoy(string key)
    {
        var fakeId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        throttle.RegisterDecoy(fakeId, key);
        return new(AuthOutcome.Ok, Sent(fakeId), TimeSpan.Zero);
    }

    private OtpSentResponse Sent(string requestId) => new(
        true, SentMessage, requestId,
        (int)options.ResendCooldown.TotalSeconds, (int)options.Lifetime.TotalSeconds);

    private static ClientSummaryDto ToSummary(Client c) =>
        new(c.ClientID, c.Name, c.EmailAddress.Trim(), c.IsAdmin);
}
