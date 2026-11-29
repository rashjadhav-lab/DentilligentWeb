using ClientPortal.Api.Configuration;
using ClientPortal.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClientPortal.Api.Controllers;

/// <summary>Admin-only endpoints (IsAdmin = 1). Read-only: the portal never changes client records.</summary>
[ApiController]
[Authorize(Policy = AuthPolicies.Admin)]
[Route("api/admin")]
[Produces("application/json")]
public sealed class AdminController(IClientService clients) : ControllerBase
{
    [HttpGet("clients/{clientId:int}")]
    public async Task<IActionResult> GetClient(int clientId, CancellationToken ct)
    {
        var client = await clients.GetByIdAsync(clientId, ct);
        return client is null ? NotFound() : Ok(ClientController.ToProfile(client));
    }
}
