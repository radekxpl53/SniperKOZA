namespace SniperKOZA.Modules.Billing.Contracts;

public sealed record LfgPostDto(
    Guid Id,
    Guid SquadId,
    Guid AuthorUserId,
    string SquadName,
    string Title,
    string Description,
    string DesiredRole,
    int MinRank,
    IReadOnlyList<string> PreferredMaps,
    bool IsActive,
    bool IsPromoted,
    DateTime? PromotedUntilUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed class LfgPostQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? SortBy { get; set; } = "createdAtUtc";
    public string? SortDirection { get; set; } = "desc";
    public string? DesiredRole { get; set; }
    public int? MinRank { get; set; }
    public int? MaxRank { get; set; }
    public string? Map { get; set; }
    public bool? IsPromoted { get; set; }
    public bool? OnlyActive { get; set; } = true;
    public string? Search { get; set; }
}

public sealed record CreateLfgPostRequest(
    Guid SquadId,
    string Title,
    string Description,
    string DesiredRole,
    int MinRank,
    IReadOnlyList<string> PreferredMaps);

public sealed record CreateNestedLfgPostRequest(
    string Title,
    string Description,
    string DesiredRole,
    int MinRank,
    IReadOnlyList<string> PreferredMaps);

public sealed record UpdateLfgPostRequest(
    string Title,
    string Description,
    string DesiredRole,
    int MinRank,
    IReadOnlyList<string> PreferredMaps,
    bool IsActive);

public sealed record LfgCandidateMatchDto(
    Guid UserId,
    string SteamId64,
    string DominantTacticalRole,
    double MatchScore,
    double RoleMembershipScore,
    double GapCoverageBonus,
    double Ema5Adr,
    double Ema5Kast,
    string Explanation);

public sealed record LfgMatchmakingResponse(
    Guid LfgPostId,
    Guid SquadId,
    string DesiredRole,
    IReadOnlyList<string> MissingSquadRoles,
    IReadOnlyList<LfgCandidateMatchDto> Candidates);

public sealed record SeedLfgResponse(int PostsCreated);
