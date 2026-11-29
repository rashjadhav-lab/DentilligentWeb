using ClientPortal.Api.DTOs;
using ClientPortal.Api.Models;
using ClientPortal.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClientPortal.Api.Controllers;

/// <summary>
/// Endpoints for the logged-in client. None of them accept a ClientID from the request:
/// the identity always comes from the validated session token.
/// </summary>
[ApiController]
[Authorize]
[Route("api/client")]
[Produces("application/json")]
public sealed class ClientController(IClientService clients, ISessionService sessions) : ControllerBase
{
    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        var client = await clients.GetByIdAsync(User.GetClientId(), ct);
        return client is null ? NotFound() : Ok(ToProfile(client));
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var clientId = User.GetClientId();
        var sessionId = User.GetSessionId();
        var client = await clients.GetByIdAsync(clientId, ct);
        var session = await sessions.GetActiveAsync(sessionId, clientId, ct);
        if (client is null || session is null) return NotFound();

        return Ok(new ClientDashboardDto(
            ToProfile(client),
            await sessions.GetPreviousSignInAsync(clientId, sessionId, ct),
            session.CreatedAt,
            session.ExpiresAt));
    }

    public static ClientProfileDto ToProfile(Client c) => new(
        c.ClientID, c.Name?.Trim(), c.EmailAddress.Trim(), c.Phone, c.OtherPhone?.Trim(), c.Address?.Trim(),
        c.Area?.Trim(), c.City?.Trim(), c.StateCode?.Trim(), c.ScannerID, c.IsActive, c.IsAdmin);
}
