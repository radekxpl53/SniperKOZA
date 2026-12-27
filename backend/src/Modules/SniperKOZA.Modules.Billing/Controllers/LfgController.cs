using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SniperKOZA.Modules.Billing.Contracts;
using SniperKOZA.Modules.Billing.Persistence;
using SniperKOZA.Modules.Billing.Services;

namespace SniperKOZA.Modules.Billing.Controllers;

[ApiController]
[Route("api")]
[Tags("LFG")]
public sealed class LfgController(
    LfgService lfgService,
    BillingPdfReportService pdfReportService,
    LfgSeeder seeder) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("lfg")]
    [EndpointSummary("Browse LFG recruitment posts with SFWP")]
    [EndpointDescription("Allows guests and authenticated users to browse LFG posts with backend sorting, filtering, searching, and pagination.")]
    [ProducesResponseType(typeof(PagedResult<LfgPostDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<LfgPostDto>>> GetPosts(
        [FromQuery] LfgPostQueryParameters query,
        CancellationToken cancellationToken)
    {
        var result = await lfgService.GetPostsAsync(null, query, cancellationToken);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpGet("lfg/{id:guid}")]
    [EndpointSummary("Get LFG post details")]
    [EndpointDescription("Returns a single LFG recruitment post by ID.")]
    [ProducesResponseType(typeof(LfgPostDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LfgPostDto>> GetPostById(Guid id, CancellationToken cancellationToken)
    {
        var post = await lfgService.GetPostByIdAsync(id, cancellationToken);
        if (post is null)
        {
            return Problem(statusCode: 404, title: "Not Found", detail: $"LFG post {id} was not found.");
        }

        return Ok(post);
    }

    [AllowAnonymous]
    [HttpGet("squads/{squadId:guid}/lfg")]
    [EndpointSummary("List LFG posts for a squad with SFWP")]
    [EndpointDescription("Nested resource endpoint returning LFG recruitment posts belonging to a specific squad with backend SFWP.")]
    [ProducesResponseType(typeof(PagedResult<LfgPostDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<LfgPostDto>>> GetSquadPosts(
        Guid squadId,
        [FromQuery] LfgPostQueryParameters query,
        CancellationToken cancellationToken)
    {
        var result = await lfgService.GetPostsAsync(squadId, query, cancellationToken);
        return Ok(result);
    }

    [Authorize(Roles = "Leader,Admin")]
    [HttpPost("lfg")]
    [EndpointSummary("Create an LFG recruitment post")]
    [EndpointDescription("Publishes a new LFG recruitment post for a squad owned by the authenticated leader.")]
    [ProducesResponseType(typeof(LfgPostDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<LfgPostDto>> CreatePost(
        [FromBody] CreateLfgPostRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await lfgService.CreatePostAsync(userId.Value, User.IsInRole("Admin"), request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "LFG creation failed", detail: result.Error);
        }

        return CreatedAtAction(nameof(GetPostById), new { id = result.Data!.Id }, result.Data);
    }

    [Authorize(Roles = "Leader,Admin")]
    [HttpPost("squads/{squadId:guid}/lfg")]
    [EndpointSummary("Create an LFG post under a squad")]
    [EndpointDescription("Nested resource endpoint to publish an LFG recruitment post directly under the specified squad.")]
    [ProducesResponseType(typeof(LfgPostDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<LfgPostDto>> CreateSquadPost(
        Guid squadId,
        [FromBody] CreateNestedLfgPostRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var mapped = new CreateLfgPostRequest(
            squadId,
            request.Title,
            request.Description,
            request.DesiredRole,
            request.MinRank,
            request.PreferredMaps);

        var result = await lfgService.CreatePostAsync(userId.Value, User.IsInRole("Admin"), mapped, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "LFG creation failed", detail: result.Error);
        }

        return CreatedAtAction(nameof(GetPostById), new { id = result.Data!.Id }, result.Data);
    }

    [Authorize(Roles = "Leader,Admin")]
    [HttpPut("lfg/{id:guid}")]
    [EndpointSummary("Update an LFG post")]
    [EndpointDescription("Updates title, description, desired role, rank requirement, maps, or active status of an LFG post.")]
    [ProducesResponseType(typeof(LfgPostDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<LfgPostDto>> UpdatePost(
        Guid id,
        [FromBody] UpdateLfgPostRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await lfgService.UpdatePostAsync(id, userId.Value, User.IsInRole("Admin"), request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "LFG update failed", detail: result.Error);
        }

        return Ok(result.Data);
    }

    [Authorize(Roles = "Leader,Admin")]
    [HttpDelete("lfg/{id:guid}")]
    [EndpointSummary("Delete an LFG post")]
    [EndpointDescription("Deletes an LFG recruitment post owned by the authenticated leader or administrator.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePost(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await lfgService.DeletePostAsync(id, userId.Value, User.IsInRole("Admin"), cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "LFG deletion failed", detail: result.Error);
        }

        return NoContent();
    }

    [AllowAnonymous]
    [HttpGet("lfg/{id:guid}/match-candidates")]
    [EndpointSummary("Rank LFG candidates using FCM profiles")]
    [EndpointDescription("Ranks candidate players against the LFG desired role and missing squad tactical roles using Fuzzy C-Means membership vectors and EMA-5 stats.")]
    [ProducesResponseType(typeof(LfgMatchmakingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LfgMatchmakingResponse>> MatchCandidates(
        Guid id,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await lfgService.MatchCandidatesAsync(id, limit, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Candidate matching failed", detail: result.Error);
        }

        return Ok(result.Data);
    }

    [AllowAnonymous]
    [HttpGet("lfg/{id:guid}/report.pdf")]
    [EndpointSummary("Export tactical LFG matchmaking report as PDF")]
    [EndpointDescription("Generates a QuestPDF tactical report for an LFG post including squad role gaps and ranked FCM candidates.")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadTacticalReport(Guid id, CancellationToken cancellationToken)
    {
        var pdfBytes = await pdfReportService.GenerateTacticalLfgReportAsync(id, cancellationToken);
        if (pdfBytes is null)
        {
            return Problem(statusCode: 404, title: "Not Found", detail: $"LFG post {id} was not found.");
        }

        return File(pdfBytes, "application/pdf", $"sniperkoza-lfg-tactical-{id}.pdf");
    }

    [AllowAnonymous]
    [HttpPost("lfg/seed")]
    [EndpointSummary("Seed sample LFG recruitment posts")]
    [EndpointDescription("Populates sample LFG recruitment posts for testing backend SFWP and guest browsing.")]
    [ProducesResponseType(typeof(SeedLfgResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<SeedLfgResponse>> SeedLfgPosts(
        [FromQuery] int postCount = 45,
        CancellationToken cancellationToken = default)
    {
        var result = await seeder.SeedAsync(postCount, cancellationToken);
        return Ok(result);
    }

    private Guid? GetUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(claim, out var userId) ? userId : null;
    }
}
