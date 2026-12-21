namespace SniperKOZA.Shared.Contracts.Squads;

public sealed record SquadSummaryForLfgDto(
    Guid Id,
    Guid LeaderId,
    string Name,
    string? TargetRank,
    IReadOnlyList<string> MemberRoles);

public interface ISquadProfileReader
{
    Task<SquadSummaryForLfgDto?> GetSquadForLfgAsync(Guid squadId, CancellationToken cancellationToken = default);
}
