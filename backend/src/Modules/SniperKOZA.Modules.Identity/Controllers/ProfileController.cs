using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SniperKOZA.Modules.Identity.Contracts;
using SniperKOZA.Modules.Identity.Services;
using SniperKOZA.Shared.Contracts.Steam;

namespace SniperKOZA.Modules.Identity.Controllers;

[ApiController]
[Route("api/identity")]
[Tags("Identity - Profile & TOTP")]
public sealed class ProfileController(
    IdentityService identityService,
    AvatarStorageService avatarStorage,
    ISteamProfileResolver? steamProfileResolver = null) : ControllerBase
{
    [Authorize]
    [HttpGet("profile")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> GetProfile(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await identityService.GetProfileAsync(userId.Value, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Nie znaleziono profilu", detail: result.Error);
        }

        return Ok(await EnrichProfileAsync(result.Data, cancellationToken));
    }

    [Authorize]
    [HttpPut("profile")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<UserProfileDto>> UpdateProfile(
        [FromBody] UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await identityService.UpdateProfileAsync(userId.Value, request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd aktualizacji profilu", detail: result.Error);
        }

        return Ok(await EnrichProfileAsync(result.Data, cancellationToken));
    }

    [Authorize]
    [HttpPost("totp/setup")]
    [ProducesResponseType(typeof(TotpSetupResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<TotpSetupResponse>> SetupTotp(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await identityService.SetupTotpAsync(userId.Value, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd konfiguracji TOTP", detail: result.Error);
        }

        return Ok(result.Data);
    }

    [Authorize]
    [HttpPost("totp/confirm")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<UserProfileDto>> ConfirmTotp(
        [FromBody] TotpConfirmRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await identityService.ConfirmTotpAsync(userId.Value, request.Code, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd aktywacji TOTP", detail: result.Error);
        }

        return Ok(await EnrichProfileAsync(result.Data, cancellationToken));
    }

    [Authorize]
    [HttpDelete("totp")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<UserProfileDto>> DisableTotp(
        [FromBody] TotpConfirmRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await identityService.DisableTotpAsync(userId.Value, request.Code, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd wyłączenia TOTP", detail: result.Error);
        }

        return Ok(await EnrichProfileAsync(result.Data, cancellationToken));
    }

    [Authorize]
    [HttpPost("profile/avatar")]
    [RequestSizeLimit(3_000_000)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UploadAvatar(IFormFile file, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await avatarStorage.SaveAvatarAsync(userId.Value, file, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd uploadu avatara", detail: result.Error);
        }

        return Ok(new { avatarUrl = result.AvatarUrl });
    }

    [Authorize]
    [HttpDelete("profile/avatar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAvatar(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var deleted = await avatarStorage.DeleteAvatarAsync(userId.Value, cancellationToken);
        if (!deleted)
        {
            return Problem(statusCode: 404, title: "Not Found", detail: "użytkownik nie posiada własnego avatara");
        }

        return NoContent();
    }

    [AllowAnonymous]
    [HttpGet("avatars/{fileName}")]
    [ResponseCache(Duration = 3600)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetAvatar(string fileName)
    {
        var file = avatarStorage.OpenAvatar(fileName);
        if (!file.Found || file.Stream is null || file.ContentType is null)
        {
            return NotFound();
        }

        return File(file.Stream, file.ContentType);
    }

    private Guid? GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id) ? id : null;
    }

    private async Task<UserProfileDto?> EnrichProfileAsync(UserProfileDto? profile, CancellationToken cancellationToken)
    {
        if (profile?.SteamId64 is not string sid || steamProfileResolver is null)
        {
            return profile;
        }

        var resolved = await steamProfileResolver.ResolveProfilesAsync([sid], cancellationToken);
        if (resolved.TryGetValue(sid, out var steam))
        {
            return profile with { PersonaName = steam.PersonaName, SteamAvatarUrl = steam.AvatarUrl };
        }

        return profile;
    }
}
