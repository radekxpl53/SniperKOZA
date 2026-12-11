namespace SniperKOZA.Modules.Billing.Entities;

public sealed class ActiveAddon
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? LfgPostId { get; set; }
    public AddonType AddonType { get; set; }
    public bool IsActive { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
