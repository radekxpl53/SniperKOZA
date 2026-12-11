namespace SniperKOZA.Modules.Billing.Entities;

public sealed class Wallet
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public decimal BalancePln { get; set; }
    public bool SignupBonusClaimed { get; set; }
    public Guid ConcurrencyStamp { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public ICollection<WalletTransaction> Transactions { get; set; } = new List<WalletTransaction>();
}
