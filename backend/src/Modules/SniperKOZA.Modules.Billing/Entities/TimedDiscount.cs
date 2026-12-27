namespace SniperKOZA.Modules.Billing.Entities;

public sealed class TimedDiscount
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public AddonType? TargetAddonType { get; set; }
    public decimal DiscountPercent { get; set; }
    public bool IsActive { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
