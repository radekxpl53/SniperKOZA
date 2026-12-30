using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using SniperKOZA.Modules.Matches.Contracts;
using SniperKOZA.Modules.Matches.Persistence;
using SniperKOZA.Modules.Matches.Services;

namespace SniperKOZA.Modules.Matches.Controllers;

[ApiController]
[Route("api/matches")]
public sealed class MatchesController(
    MatchesQueryService queryService,
    MatchesIngestService ingestService,
    MatchesSeeder seeder,
    IHostEnvironment environment,
    SteamProfileService? steamProfileService = null) : ControllerBase
{
    /// <summary>pobiera liste meczow z SFWP (sortowanie, filtrowanie, wyszukiwanie, paginacja)</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<MatchSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<MatchSummaryDto>>> GetMatches(
        [FromQuery] MatchQueryParameters query,
        CancellationToken cancellationToken)
    {
        var result = await queryService.GetMatchesAsync(query, cancellationToken);
        return Ok(result);
    }

    /// <summary>pobiera szczegoly meczu wraz ze statystykami graczy</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(MatchDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MatchDetailDto>> GetMatchById(Guid id, CancellationToken cancellationToken)
    {
        var match = await queryService.GetMatchByIdAsync(id, cancellationToken);
        if (match is null)
        {
            return Problem(statusCode: 404, title: "Not Found", detail: $"Nie znaleziono meczu o id {id}.");
        }

        if (steamProfileService is not null && match.Players.Count > 0)
        {
            var profiles = await steamProfileService.ResolveProfilesAsync(
                match.Players.Select(p => p.SteamId64),
                cancellationToken);

            if (profiles.Count > 0)
            {
                var enriched = match.Players
                    .Select(p => profiles.TryGetValue(p.SteamId64, out var sp)
                        ? p with { PersonaName = sp.PersonaName, AvatarUrl = sp.AvatarUrl }
                        : p)
                    .ToList();
                match = match with { Players = enriched };
            }
        }

        return Ok(match);
    }

    /// <summary>tworzy nowy rekord meczu</summary>
    [HttpPost]
    [ProducesResponseType(typeof(MatchSummaryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MatchSummaryDto>> CreateMatch(
        [FromBody] CreateMatchRequest request,
        CancellationToken cancellationToken)
    {
        var result = await queryService.CreateMatchAsync(request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad tworzenia meczu", detail: result.Error);
        }

        return CreatedAtAction(nameof(GetMatchById), new { id = result.Data!.Id }, result.Data);
    }

    /// <summary>aktualizuje metadane meczu</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(MatchSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MatchSummaryDto>> UpdateMatch(
        Guid id,
        [FromBody] UpdateMatchRequest request,
        CancellationToken cancellationToken)
    {
        var result = await queryService.UpdateMatchAsync(id, request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad aktualizacji meczu", detail: result.Error);
        }

        return Ok(result.Data);
    }

    /// <summary>usuwa mecz wraz ze statystykami graczy</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteMatch(Guid id, CancellationToken cancellationToken)
    {
        var result = await queryService.DeleteMatchAsync(id, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Not Found", detail: result.Error);
        }

        return NoContent();
    }

    /// <summary>uruchamia asynchroniczna synchronizacje historii Premier ze Steam</summary>
    [HttpPost("ingest/sync")]
    [ProducesResponseType(typeof(IngestSyncResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IngestSyncResponse>> TriggerSteamSync(
        [FromQuery] Guid? devUserId,
        CancellationToken cancellationToken)
    {
        var userId = ResolveUserId(devUserId);
        if (userId is null)
        {
            return Problem(statusCode: 401, title: "Unauthorized", detail: "Brak zalogowanego uzytkownika.");
        }

        var result = await ingestService.QueueSteamSyncAsync(userId.Value, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad synchronizacji Steam", detail: result.Error);
        }

        return Accepted(result.Data);
    }

    /// <summary>reczny upload pliku .dem lub .dem.bz2 jako plan awaryjny</summary>
    [HttpPost("ingest/upload")]
    [RequestSizeLimit(370_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 370_000_000)]
    [ProducesResponseType(typeof(IngestUploadResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<IngestUploadResponse>> UploadDemo(
        [FromForm] string steamId64,
        IFormFile file,
        [FromForm] DateTime? playedAtUtc,
        [FromQuery] Guid? devUserId,
        CancellationToken cancellationToken)
    {
        var userId = ResolveUserId(devUserId) ?? Guid.Empty;
        if (userId == Guid.Empty && !environment.IsDevelopment())
        {
            return Problem(statusCode: 401, title: "Unauthorized", detail: "Brak zalogowanego uzytkownika.");
        }

        if (file is null)
        {
            return Problem(statusCode: 422, title: "Validation Error", detail: "Nie przeslano pliku demo.");
        }

        await using var stream = file.OpenReadStream();
        var result = await ingestService.QueueManualUploadAsync(
            userId,
            steamId64,
            stream,
            file.FileName,
            file.Length,
            cancellationToken,
            playedAtUtc);

        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad uploadu demo", detail: result.Error);
        }

        return Accepted(result.Data);
    }

    /// <summary>wewnetrzny callback z serwisu FastAPI po sparsowaniu pliku .dem</summary>
    [HttpPost("ingest/callback")]
    [ProducesResponseType(typeof(IngestCallbackResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<IngestCallbackResponse>> HandleIngestCallback(
        [FromBody] IngestCallbackRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ingestService.HandleCallbackAsync(request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad callbacka ingestu", detail: result.Error);
        }

        return Ok(result.Data);
    }

    /// <summary>wypelnia baze przykladowymi meczami CS2 w trybie Development</summary>
    [HttpPost("seed")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SeedMatches(
        [FromQuery] int count = 35,
        CancellationToken cancellationToken = default)
    {
        if (!environment.IsDevelopment())
        {
            return Problem(statusCode: 403, title: "Forbidden", detail: "Seeder dostepny tylko w trybie Development.");
        }

        var safeCount = Math.Clamp(count, 1, 100);
        var inserted = await seeder.SeedSampleMatchesAsync(safeCount, cancellationToken);
        return Ok(new { insertedMatches = inserted });
    }

    /// <summary>przelicza liczniki meczow i srednie EMA-5 dla wszystkich graczy na podstawie bazy</summary>
    [HttpPost("careers/recalculate")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RecalculateAllCareers(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return Problem(statusCode: 403, title: "Forbidden", detail: "Operacja dostepna tylko w trybie Development.");
        }

        var updated = await queryService.RecalculateCareersAsync(null, cancellationToken);
        return Ok(new { playersUpdated = updated });
    }

    private Guid? ResolveUserId(Guid? devUserId)
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(claim, out var parsedClaim))
        {
            return parsedClaim;
        }

        // tymczasowe obejscie pod testy w trybie Development zanim bedzie gotowe JWT
        return environment.IsDevelopment() ? devUserId : null;
    }
}
