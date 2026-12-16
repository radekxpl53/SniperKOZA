using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SniperKOZA.Modules.Identity.Contracts;
using SniperKOZA.Modules.Identity.Services;

namespace SniperKOZA.Modules.Identity.Controllers;

[Authorize]
[ApiController]
[Route("api/identity/steam-link")]
[Tags("Identity - Steam Link")]
public sealed class SteamLinkController(IdentityService identityService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(SteamLinkStatusDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SteamLinkStatusDto>> GetSteamLink(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await identityService.GetSteamLinkAsync(userId.Value, cancellationToken);
        return Ok(result.Data);
    }

    [HttpPut]
    [ProducesResponseType(typeof(SteamLinkStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SteamLinkStatusDto>> UpsertSteamLink(
        [FromBody] UpsertSteamLinkRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await identityService.UpsertSteamLinkAsync(userId.Value, request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd zapisu SteamLink", detail: result.Error);
        }

        return Ok(result.Data);
    }

    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSteamLink(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await identityService.DeleteSteamLinkAsync(userId.Value, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Not Found", detail: result.Error);
        }

        return NoContent();
    }

    private Guid? GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id) ? id : null;
    }
}
