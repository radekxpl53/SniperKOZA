using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Billing.Contracts;
using SniperKOZA.Modules.Billing.Entities;

namespace SniperKOZA.Modules.Billing.Persistence;

public sealed class BillingSeeder(BillingDbContext dbContext)
{
    private static readonly Guid[] SeedUserIds =
    [
        Guid.Parse("11111111-1111-1111-1111-111111111101"),
        Guid.Parse("11111111-1111-1111-1111-111111111102"),
        Guid.Parse("11111111-1111-1111-1111-111111111103"),
        Guid.Parse("11111111-1111-1111-1111-111111111104"),
        Guid.Parse("11111111-1111-1111-1111-111111111105")
    ];

    public async Task<SeedBillingResponse> SeedAsync(int transactionCount = 120, CancellationToken cancellationToken = default)
    {
        var count = Math.Clamp(transactionCount, 10, 1000);
        var now = DateTime.UtcNow;

        var existingWallets = await dbContext.Wallets
            .Where(w => SeedUserIds.Contains(w.UserId))
            .ToDictionaryAsync(w => w.UserId, cancellationToken);

        var walletsCreated = 0;
        foreach (var userId in SeedUserIds)
        {
            if (existingWallets.ContainsKey(userId))
            {
                continue;
            }

            var wallet = new Wallet
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                BalancePln = 0m,
                SignupBonusClaimed = false,
                ConcurrencyStamp = Guid.NewGuid(),
                CreatedAtUtc = now.AddDays(-30),
                UpdatedAtUtc = now.AddDays(-30)
            };
            dbContext.Wallets.Add(wallet);
            existingWallets[userId] = wallet;
            walletsCreated++;
        }

        if (walletsCreated > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var walletIds = existingWallets.Values.Select(w => w.Id).ToArray();
        var existingKeys = await dbContext.WalletTransactions
            .AsNoTracking()
            .Where(t => walletIds.Contains(t.WalletId))
            .Select(t => t.IdempotencyKey)
            .ToHashSetAsync(cancellationToken);

        var newTransactions = new List<WalletTransaction>();
        var orderedWallets = SeedUserIds.Select(id => existingWallets[id]).ToArray();

        for (var i = 1; i <= count; i++)
        {
            var idempotencyKey = $"seed-tx-{i:D4}";
            if (existingKeys.Contains(idempotencyKey))
            {
                continue;
            }

            var wallet = orderedWallets[(i - 1) % orderedWallets.Length];
            var (txType, amount, description) = ResolveSeedEntry(i, wallet);

            wallet.BalancePln += amount;
            wallet.ConcurrencyStamp = Guid.NewGuid();
            wallet.UpdatedAtUtc = now.AddHours(-count + i);

            if (txType == WalletTransactionType.SignupBonus)
            {
                wallet.SignupBonusClaimed = true;
            }

            newTransactions.Add(new WalletTransaction
            {
                Id = Guid.NewGuid(),
                WalletId = wallet.Id,
                AmountPln = amount,
                BalanceAfterPln = wallet.BalancePln,
                TransactionType = txType,
                Description = description,
                IdempotencyKey = idempotencyKey,
                CreatedAtUtc = now.AddHours(-count + i)
            });
        }

        if (newTransactions.Count > 0)
        {
            dbContext.WalletTransactions.AddRange(newTransactions);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var hasSeedDiscount = await dbContext.TimedDiscounts
            .AsNoTracking()
            .AnyAsync(d => d.Code == "WINTER20", cancellationToken);

        if (!hasSeedDiscount)
        {
            dbContext.TimedDiscounts.Add(new TimedDiscount
            {
                Id = Guid.NewGuid(),
                Code = "WINTER20",
                TargetAddonType = null,
                DiscountPercent = 20.00m,
                IsActive = true,
                StartsAtUtc = now.AddHours(-1),
                ExpiresAtUtc = now.AddDays(7),
                CreatedAtUtc = now
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new SeedBillingResponse(walletsCreated, newTransactions.Count);
    }

    private static (WalletTransactionType Type, decimal Amount, string Description) ResolveSeedEntry(
        int index,
        Wallet wallet)
    {
        if (!wallet.SignupBonusClaimed && index <= SeedUserIds.Length)
        {
            return (WalletTransactionType.SignupBonus, 50.00m, "One-time signup welcome bonus");
        }

        return (index % 4) switch
        {
            0 => (WalletTransactionType.TestTopUp, 25.00m + (index % 5) * 10.00m, $"Simulated wallet top-up #{index}"),
            1 when wallet.BalancePln >= 15.00m => (WalletTransactionType.AddonPurchase, -15.00m, $"LFG promotion 24h purchase #{index}"),
            2 when wallet.BalancePln >= 10.00m => (WalletTransactionType.AddonPurchase, -10.00m, $"Extended PDF report pack #{index}"),
            3 => (WalletTransactionType.AdminAdjustment, 5.00m, $"Promotional credit adjustment #{index}"),
            _ => (WalletTransactionType.TestTopUp, 30.00m, $"Simulated wallet top-up #{index}")
        };
    }
}
