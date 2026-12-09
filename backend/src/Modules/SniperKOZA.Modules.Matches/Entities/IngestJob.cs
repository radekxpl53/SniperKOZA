namespace SniperKOZA.Modules.Matches.Entities;

public sealed class IngestJob
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string SteamId64 { get; set; } = string.Empty;
    public string? MatchId { get; set; }
    public IngestSourceType SourceType { get; set; }

    // tymczasowa ścieżka w wspólnym wolumenie /tmp/demos (kasowana po parsowaniu)
    public string? TempFilePath { get; set; }
    public IngestJobStatus Status { get; set; } = IngestJobStatus.Queued;
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
