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
public sealed class ClientController(IClientService clients) : ControllerBase
{
    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        var client = await clients.GetByIdAsync(User.GetClientId(), ct);
        return client is null ? NotFound() : Ok(ToProfile(client));
    }

    public static ClientProfileDto ToProfile(Client c) => new(
        c.ClientID, c.Name, c.EmailAddress.Trim(), c.Phone, c.OtherPhone, c.Address, c.Area, c.City,
        c.StateCode, c.ScannerID, c.IsActive, c.IsAdmin);
}
