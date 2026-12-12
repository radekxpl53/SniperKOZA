using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Matches.Entities;
using SniperKOZA.Modules.Matches.Persistence;
using SniperKOZA.Shared.Contracts.Matches;

namespace SniperKOZA.Modules.Matches.Services;

internal sealed class IngestJobsReader(MatchesDbContext dbContext) : IIngestJobsReader
{
    public async Task<IngestJobsPageDto> GetJobsAsync(
        string? status = null,
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);

        var query = dbContext.IngestJobs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse<IngestJobStatus>(status.Trim(), ignoreCase: true, out var parsedStatus))
        {
            query = query.Where(j => j.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(j =>
                j.SteamId64.Contains(term)
                || (j.MatchId != null && j.MatchId.Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(j => j.UpdatedAtUtc)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(j => new IngestJobSummaryDto(
                j.Id,
                j.UserId,
                j.SteamId64,
                j.MatchId,
                j.SourceType.ToString(),
                j.Status.ToString(),
                j.ErrorMessage,
                j.CreatedAtUtc,
                j.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        return new IngestJobsPageDto(items, totalCount, safePage, safePageSize);
    }
}
