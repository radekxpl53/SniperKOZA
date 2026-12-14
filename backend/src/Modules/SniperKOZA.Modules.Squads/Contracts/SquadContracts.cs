namespace SniperKOZA.Modules.Squads.Contracts;

public sealed record SquadMemberDto(
    Guid Id,
    Guid SquadId,
    Guid UserId,
    string DisplayName,
    string TacticalRole,
    bool IsCaptain,
    DateTime JoinedAtUtc);

public sealed record SquadDto(
    Guid Id,
    Guid LeaderId,
    string Name,
    string? Tag,
    string? Description,
    string? TargetRank,
    string? LogoUrl,
    double? RoleBalanceIndex,
    double? PredictedWinShare,
    int MemberCount,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<SquadMemberDto> Members);

public sealed record CreateSquadRequest(
    string Name,
    string? Tag,
    string? Description,
    string? TargetRank,
    string? CaptainDisplayName = null,
    string? CaptainRole = "IGL");

public sealed record UpdateSquadRequest(
    string? Name,
    string? Tag,
    string? Description,
    string? TargetRank);

public sealed record AddSquadMemberRequest(
    Guid UserId,
    string DisplayName,
    string TacticalRole = "Flex");

public sealed record UpdateSquadMemberRequest(
    string? DisplayName,
    string TacticalRole);
