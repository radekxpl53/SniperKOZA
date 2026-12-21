namespace SniperKOZA.Modules.Billing.Entities;

public sealed class LfgPost
{
    public Guid Id { get; set; }
    public Guid SquadId { get; set; }
    public Guid AuthorUserId { get; set; }
    public string SquadName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DesiredRole { get; set; } = string.Empty;
    public int MinRank { get; set; }
    public string PreferredMaps { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsPromoted { get; set; }
    public DateTime? PromotedUntilUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
