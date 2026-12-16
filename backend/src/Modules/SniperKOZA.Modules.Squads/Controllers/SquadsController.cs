using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using SniperKOZA.Modules.Squads.Contracts;
using SniperKOZA.Modules.Squads.Persistence;
using SniperKOZA.Modules.Squads.Services;

namespace SniperKOZA.Modules.Squads.Controllers;

[ApiController]
[Route("api/squads")]
[Tags("Squads")]
public sealed class SquadsController(
    SquadsService squadsService,
    SquadLogoStorageService logoStorage,
    SquadsSeeder seeder,
    IHostEnvironment environment) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SquadDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SquadDto>>> ListSquads(CancellationToken cancellationToken)
    {
        var list = await squadsService.ListSquadsAsync(cancellationToken);
        return Ok(list);
    }

    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(SquadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SquadDto>> GetSquad(Guid id, CancellationToken cancellationToken)
    {
        var result = await squadsService.GetSquadByIdAsync(id, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Not Found", detail: result.Error);
        }

        return Ok(result.Data);
    }

    [Authorize(Roles = "Leader,Admin")]
    [HttpPost]
    [ProducesResponseType(typeof(SquadDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SquadDto>> CreateSquad(
        [FromBody] CreateSquadRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await squadsService.CreateSquadAsync(userId.Value, request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd tworzenia squadu", detail: result.Error);
        }

        return CreatedAtAction(nameof(GetSquad), new { id = result.Data!.Id }, result.Data);
    }

    [Authorize]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(SquadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SquadDto>> UpdateSquad(
        Guid id,
        [FromBody] UpdateSquadRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await squadsService.UpdateSquadAsync(id, userId.Value, IsAdmin(), request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd aktualizacji squadu", detail: result.Error);
        }

        return Ok(result.Data);
    }

    [Authorize]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSquad(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await squadsService.DeleteSquadAsync(id, userId.Value, IsAdmin(), cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd usuwania squadu", detail: result.Error);
        }

        return NoContent();
    }

    [AllowAnonymous]
    [HttpGet("{id:guid}/members")]
    [ProducesResponseType(typeof(IReadOnlyList<SquadMemberDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SquadMemberDto>>> GetMembers(Guid id, CancellationToken cancellationToken)
    {
        var result = await squadsService.GetMembersAsync(id, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Not Found", detail: result.Error);
        }

        return Ok(result.Data);
    }

    [Authorize]
    [HttpPost("{id:guid}/members")]
    [ProducesResponseType(typeof(SquadMemberDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SquadMemberDto>> AddMember(
        Guid id,
        [FromBody] AddSquadMemberRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await squadsService.AddMemberAsync(id, userId.Value, IsAdmin(), request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd dodawania członka squadu", detail: result.Error);
        }

        return StatusCode(StatusCodes.Status201Created, result.Data);
    }

    [Authorize]
    [HttpPut("{id:guid}/members/{memberId:guid}")]
    [ProducesResponseType(typeof(SquadMemberDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SquadMemberDto>> UpdateMember(
        Guid id,
        Guid memberId,
        [FromBody] UpdateSquadMemberRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await squadsService.UpdateMemberAsync(id, memberId, userId.Value, IsAdmin(), request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd edycji członka squadu", detail: result.Error);
        }

        return Ok(result.Data);
    }

    [Authorize]
    [HttpDelete("{id:guid}/members/{memberId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RemoveMember(Guid id, Guid memberId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await squadsService.RemoveMemberAsync(id, memberId, userId.Value, IsAdmin(), cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd usuwania członka squadu", detail: result.Error);
        }

        return NoContent();
    }

    [Authorize]
    [HttpPost("{id:guid}/logo")]
    [RequestSizeLimit(3_000_000)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UploadLogo(Guid id, IFormFile file, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await logoStorage.SaveLogoAsync(id, userId.Value, IsAdmin(), file, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd uploadu logo squadu", detail: result.Error);
        }

        return Ok(new { logoUrl = result.LogoUrl });
    }

    [Authorize]
    [HttpDelete("{id:guid}/logo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteLogo(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var (success, statusCode, error) = await logoStorage.DeleteLogoAsync(id, userId.Value, IsAdmin(), cancellationToken);
        if (!success)
        {
            return Problem(statusCode: statusCode, title: "Błąd usuwania logo squadu", detail: error);
        }

        return NoContent();
    }

    [AllowAnonymous]
    [HttpGet("logos/{fileName}")]
    [ResponseCache(Duration = 3600)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetLogo(string fileName)
    {
        var file = logoStorage.OpenLogo(fileName);
        if (!file.Found || file.Stream is null || file.ContentType is null)
        {
            return NotFound();
        }

        return File(file.Stream, file.ContentType);
    }

    [AllowAnonymous]
    [HttpPost("seed")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SeedSquads(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return Problem(statusCode: 403, title: "Forbidden", detail: "Seeder dostępny tylko w trybie Development.");
        }

        var inserted = await seeder.SeedDemoSquadsAsync(cancellationToken);
        return Ok(new { insertedSquads = inserted });
    }

    private Guid? GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id) ? id : null;
    }

    private bool IsAdmin() => User.IsInRole("Admin");
}
