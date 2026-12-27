using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Billing.Entities;

namespace SniperKOZA.Modules.Billing.Persistence;

public sealed class BillingDbContext : DbContext
{
    public BillingDbContext(DbContextOptions<BillingDbContext> options)
        : base(options)
    {
    }

    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<ActiveAddon> ActiveAddons => Set<ActiveAddon>();
    public DbSet<LfgPost> LfgPosts => Set<LfgPost>();
    public DbSet<TimedDiscount> TimedDiscounts => Set<TimedDiscount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("billing");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BillingDbContext).Assembly);
    }
}
