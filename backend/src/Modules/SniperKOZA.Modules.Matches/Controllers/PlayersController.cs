using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SniperKOZA.Modules.Matches.Contracts;
using SniperKOZA.Modules.Matches.Services;

namespace SniperKOZA.Modules.Matches.Controllers;

[ApiController]
[Route("api/players/{steamId64}")]
public sealed class PlayersController(
    MatchesQueryService queryService,
    MatchesIngestService ingestService,
    SteamProfileService? steamProfileService = null) : ControllerBase
{
    /// <summary>pobiera historie meczow gracza (zasob zagniezdzony z SFWP)</summary>
    [HttpGet("matches")]
    [ProducesResponseType(typeof(PagedResult<PlayerMatchHistoryItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResult<PlayerMatchHistoryItemDto>>> GetPlayerMatches(
        string steamId64,
        [FromQuery] MatchQueryParameters query,
        CancellationToken cancellationToken)
    {
        if (!MatchesIngestService.IsValidSteamId64(steamId64))
        {
            return Problem(statusCode: 422, title: "Validation Error", detail: "Niepoprawny format SteamID64.");
        }

        var result = await queryService.GetPlayerMatchesAsync(steamId64, query, cancellationToken);
        return Ok(result);
    }

    /// <summary>pobiera zagregowany profil EMA-5 oraz wektor przynaleznosci FCM gracza</summary>
    [HttpGet("career")]
    [ProducesResponseType(typeof(PlayerCareerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlayerCareerDto>> GetPlayerCareer(
        string steamId64,
        CancellationToken cancellationToken)
    {
        if (!MatchesIngestService.IsValidSteamId64(steamId64))
        {
            return Problem(statusCode: 422, title: "Validation Error", detail: "Niepoprawny format SteamID64.");
        }

        var career = await queryService.GetPlayerCareerAsync(steamId64, cancellationToken);
        if (career is null)
        {
            return Problem(statusCode: 404, title: "Not Found", detail: $"Brak statystyk dla gracza {steamId64}.");
        }

        if (steamProfileService is not null)
        {
            var profiles = await steamProfileService.ResolveProfilesAsync([career.SteamId64], cancellationToken);
            if (profiles.TryGetValue(career.SteamId64, out var sp))
            {
                career = career with { PersonaName = sp.PersonaName, AvatarUrl = sp.AvatarUrl };
            }
        }

        return Ok(career);
    }

    /// <summary>przelicza i zapisuje profil rozmyty FCM gracza na podstawie aktualnych srednich EMA-5</summary>
    [HttpPost("career/recompute-fcm")]
    [ProducesResponseType(typeof(PlayerCareerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PlayerCareerDto>> RecomputePlayerFcm(
        string steamId64,
        CancellationToken cancellationToken)
    {
        var result = await ingestService.RecomputePlayerFcmAsync(steamId64, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad przeliczania profilu FCM", detail: result.Error);
        }

        var data = result.Data;
        if (data is not null && steamProfileService is not null)
        {
            var profiles = await steamProfileService.ResolveProfilesAsync([data.SteamId64], cancellationToken);
            if (profiles.TryGetValue(data.SteamId64, out var sp))
            {
                data = data with { PersonaName = sp.PersonaName, AvatarUrl = sp.AvatarUrl };
            }
        }

        return Ok(data);
    }
}
