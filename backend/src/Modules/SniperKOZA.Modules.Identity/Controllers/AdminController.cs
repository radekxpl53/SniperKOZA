using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SniperKOZA.Modules.Identity.Contracts;
using SniperKOZA.Modules.Identity.Services;
using SniperKOZA.Shared.Contracts.Matches;

namespace SniperKOZA.Modules.Identity.Controllers;

[Authorize(Roles = "Admin")]
[ApiController]
[Route("api/admin")]
[Tags("Admin")]
public sealed class AdminController(
    AdminUsersService adminUsersService,
    AvatarStorageService avatarStorage,
    IIngestJobsReader ingestJobsReader) : ControllerBase
{
    [HttpGet("users")]
    [ProducesResponseType(typeof(AdminUsersPageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminUsersPageDto>> GetUsers(
        [FromQuery] AdminUsersQuery query,
        CancellationToken cancellationToken)
    {
        var page = await adminUsersService.GetUsersAsync(query, cancellationToken);
        return Ok(page);
    }

    [HttpGet("users/{id:guid}")]
    [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserDto>> GetUser(Guid id, CancellationToken cancellationToken)
    {
        var result = await adminUsersService.GetByIdAsync(id, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Not Found", detail: result.Error);
        }

        return Ok(result.Data);
    }

    [HttpPost("users")]
    [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AdminUserDto>> CreateUser(
        [FromBody] AdminCreateUserRequest request,
        CancellationToken cancellationToken)
    {
        var result = await adminUsersService.CreateUserAsync(request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd tworzenia użytkownika", detail: result.Error);
        }

        return CreatedAtAction(nameof(GetUser), new { id = result.Data!.Id }, result.Data);
    }

    [HttpPut("users/{id:guid}")]
    [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AdminUserDto>> UpdateUser(
        Guid id,
        [FromBody] AdminUpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        var actingAdminId = GetActingAdminId();
        var result = await adminUsersService.UpdateUserAsync(id, actingAdminId, request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd aktualizacji użytkownika", detail: result.Error);
        }

        return Ok(result.Data);
    }

    [HttpDelete("users/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteUser(Guid id, CancellationToken cancellationToken)
    {
        var actingAdminId = GetActingAdminId();
        var result = await adminUsersService.DeleteUserAsync(id, actingAdminId, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd usuwania użytkownika", detail: result.Error);
        }

        return NoContent();
    }

    [HttpDelete("users/{id:guid}/avatar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ModerateAvatar(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await avatarStorage.DeleteAvatarAsync(id, cancellationToken);
        if (!deleted)
        {
            return Problem(statusCode: 404, title: "Not Found", detail: "użytkownik nie posiada avatara do moderacji");
        }

        return NoContent();
    }

    [HttpGet("ingest-jobs")]
    [ProducesResponseType(typeof(IngestJobsPageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<IngestJobsPageDto>> GetIngestJobs(
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var jobs = await ingestJobsReader.GetJobsAsync(status, search, page, pageSize, cancellationToken);
        return Ok(jobs);
    }

    private Guid GetActingAdminId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
    }
}
