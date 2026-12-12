namespace SniperKOZA.Shared.Contracts.Matches;

// podgląd zadań ingestu dla Panelu Administratora
public sealed record IngestJobSummaryDto(
    Guid Id,
    Guid UserId,
    string SteamId64,
    string? MatchId,
    string SourceType,
    string Status,
    string? ErrorMessage,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record IngestJobsPageDto(
    IReadOnlyList<IngestJobSummaryDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public interface IIngestJobsReader
{
    Task<IngestJobsPageDto> GetJobsAsync(
        string? status = null,
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);
}
