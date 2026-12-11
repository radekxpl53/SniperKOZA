using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Billing.Entities;

namespace SniperKOZA.Modules.Billing.Persistence.Configurations;

public sealed class WalletTransactionConfiguration : IEntityTypeConfiguration<WalletTransaction>
{
    public void Configure(EntityTypeBuilder<WalletTransaction> builder)
    {
        builder.ToTable("wallet_transactions");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Id)
            .HasColumnName("id");

        builder.Property(t => t.WalletId)
            .HasColumnName("wallet_id")
            .IsRequired();

        builder.Property(t => t.AmountPln)
            .HasColumnName("amount_pln")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(t => t.BalanceAfterPln)
            .HasColumnName("balance_after_pln")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(t => t.TransactionType)
            .HasColumnName("transaction_type")
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(t => t.Description)
            .HasColumnName("description")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(t => t.IdempotencyKey)
            .HasColumnName("idempotency_key")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(t => t.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        builder.HasIndex(t => new { t.WalletId, t.IdempotencyKey })
            .IsUnique();

        builder.HasIndex(t => t.CreatedAtUtc);

        builder.HasOne(t => t.Wallet)
            .WithMany(w => w.Transactions)
            .HasForeignKey(t => t.WalletId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
