namespace SniperKOZA.Modules.Billing.Entities;

public sealed class WalletTransaction
{
    public Guid Id { get; set; }
    public Guid WalletId { get; set; }
    public decimal AmountPln { get; set; }
    public decimal BalanceAfterPln { get; set; }
    public WalletTransactionType TransactionType { get; set; }
    public string Description { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public Wallet Wallet { get; set; } = null!;
}
