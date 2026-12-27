using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Billing.Contracts;
using SniperKOZA.Modules.Billing.Persistence;

namespace SniperKOZA.Modules.Billing.Services;

public sealed class AddonExpirationWorker(BillingDbContext dbContext)
{
    public async Task<ExpireUtcResult> ExpireElapsedAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;

        var expiredAddons = await dbContext.ActiveAddons
            .Where(a => a.IsActive && a.ExpiresAtUtc <= nowUtc)
            .ToListAsync(cancellationToken);

        foreach (var addon in expiredAddons)
        {
            addon.IsActive = false;
        }

        var expiredPosts = await dbContext.LfgPosts
            .Where(p => p.IsPromoted && (p.PromotedUntilUtc == null || p.PromotedUntilUtc <= nowUtc))
            .ToListAsync(cancellationToken);

        foreach (var post in expiredPosts)
        {
            post.IsPromoted = false;
            post.PromotedUntilUtc = null;
            post.UpdatedAtUtc = nowUtc;
        }

        var expiredDiscounts = await dbContext.TimedDiscounts
            .Where(d => d.IsActive && d.ExpiresAtUtc <= nowUtc)
            .ToListAsync(cancellationToken);

        foreach (var discount in expiredDiscounts)
        {
            discount.IsActive = false;
        }

        if (expiredAddons.Count > 0 || expiredPosts.Count > 0 || expiredDiscounts.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new ExpireUtcResult(
            expiredAddons.Count,
            expiredPosts.Count,
            expiredDiscounts.Count,
            nowUtc);
    }
}
