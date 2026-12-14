namespace SniperKOZA.Modules.Squads.Entities;

public sealed class Squad
{
    public Guid Id { get; set; }
    public Guid LeaderId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Tag { get; set; }
    public string? Description { get; set; }
    public string? TargetRank { get; set; }
    public string? LogoPath { get; set; }
    public double? RoleBalanceIndex { get; set; }
    public double? PredictedWinShare { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<SquadMember> Members { get; set; } = new List<SquadMember>();
}
