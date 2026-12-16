namespace SniperKOZA.Modules.Squads.Entities;

public sealed class SquadMember
{
    public Guid Id { get; set; }
    public Guid SquadId { get; set; }
    public Guid UserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string TacticalRole { get; set; } = "Flex";
    public bool IsCaptain { get; set; }
    public DateTime JoinedAtUtc { get; set; }

    public Squad Squad { get; set; } = null!;
}
