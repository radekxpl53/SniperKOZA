using SniperKOZA.Modules.Matches.Entities;

namespace SniperKOZA.Modules.Matches.Contracts;

// prosty wrapper wyniku dla serwisów żeby nie rzucać wyjątków przy zwykłej walidacji
public sealed record ServiceResult<T>(bool Success, int StatusCode, string? Error, T? Data)
{
    public static ServiceResult<T> Ok(T data, int statusCode = 200) => new(true, statusCode, null, data);
    public static ServiceResult<T> Fail(int statusCode, string error) => new(false, statusCode, error, default);
}

public sealed record IngestSyncResponse(
    Guid JobId,
    string SteamId64,
    string Status,
    bool QueuedInRedis,
    string Message);

public sealed record IngestUploadResponse(
    Guid JobId,
    string SteamId64,
    string Status,
    bool QueuedInRedis,
    string Message);

public sealed record IngestCallbackPlayerDto(
    string SteamId64,
    string TeamSide,
    bool WonMatch,
    int Kills,
    int Deaths,
    int Assists,
    double Adr,
    double Kast,
    double EntrySuccess,
    int FirstKills,
    int FirstDeaths,
    int TradeKills,
    double ClutchWinrate,
    double UtilityDamage,
    double FlashAssists,
    double HeadshotPercent,
    double ImpactRating,
    double ConsistencyIndex,
    string DominantWeaponCategory);

public sealed record IngestCallbackRequest(
    Guid? JobId,
    string MatchId,
    string MapName,
    DateTime? PlayedAtUtc,
    int ScoreTeamA,
    int ScoreTeamB,
    ReplayStatus ReplayStatus,
    string? ErrorMessage,
    IReadOnlyList<IngestCallbackPlayerDto> Players);

public sealed record IngestCallbackResponse(
    string MatchId,
    bool AlreadyProcessed,
    int PlayersUpdated);

// parametry SFWP (sortowanie, filtrowanie, wyszukiwanie, paginacja)
public sealed class MatchQueryParameters
{
    public string? Search { get; set; }
    public string? MapName { get; set; }
    public ReplayStatus? ReplayStatus { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public string SortBy { get; set; } = "playedAt";
    public string SortDirection { get; set; } = "desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages);

public sealed record MatchSummaryDto(
    Guid Id,
    string MatchId,
    string MapName,
    DateTime? PlayedAtUtc,
    int ScoreTeamA,
    int ScoreTeamB,
    string ReplayStatus,
    int PlayerCount);

public sealed record MatchPlayerStatDto(
    string SteamId64,
    Guid? UserId,
    string TeamSide,
    bool WonMatch,
    int Kills,
    int Deaths,
    int Assists,
    double Adr,
    double Kast,
    double EntrySuccess,
    double ClutchWinrate,
    double UtilityDamage,
    double FlashAssists,
    double HeadshotPercent,
    double ImpactRating,
    string DominantWeaponCategory,
    string? PersonaName = null,
    string? AvatarUrl = null,
    int FirstKills = 0,
    int FirstDeaths = 0,
    int TradeKills = 0,
    double ConsistencyIndex = 0);

public sealed record MatchDetailDto(
    Guid Id,
    string MatchId,
    string MapName,
    DateTime? PlayedAtUtc,
    int ScoreTeamA,
    int ScoreTeamB,
    string ReplayStatus,
    DateTime CreatedAtUtc,
    IReadOnlyList<MatchPlayerStatDto> Players);

public sealed record PlayerCareerDto(
    string SteamId64,
    Guid? UserId,
    int MatchesCount,
    double Ema5Adr,
    double Ema5Kast,
    double Ema5EntrySuccess,
    double Ema5UtilityDamage,
    double Ema5ClutchWinrate,
    double Ema5FlashAssists,
    double Ema5HeadshotPercent,
    string? FcmMembershipJson,
    string? DominantTacticalRole,
    string? DominantWeaponRole,
    DateTime UpdatedAtUtc,
    string? PersonaName = null,
    string? AvatarUrl = null);

public sealed record CreateMatchRequest(
    string MatchId,
    string MapName,
    DateTime? PlayedAtUtc,
    int ScoreTeamA,
    int ScoreTeamB,
    ReplayStatus ReplayStatus);

public sealed record UpdateMatchRequest(
    string MapName,
    DateTime? PlayedAtUtc,
    int ScoreTeamA,
    int ScoreTeamB,
    ReplayStatus ReplayStatus);

public sealed record PlayerMatchHistoryItemDto(
    Guid MatchRecordId,
    string MatchId,
    string MapName,
    DateTime? PlayedAtUtc,
    int ScoreTeamA,
    int ScoreTeamB,
    bool WonMatch,
    int Kills,
    int Deaths,
    int Assists,
    double Adr,
    double Kast,
    double HeadshotPercent,
    double ImpactRating,
    string TeamSide = "CT",
    string DominantWeaponCategory = "Rifle");
