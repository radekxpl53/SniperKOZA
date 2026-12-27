using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Billing.Contracts;
using SniperKOZA.Modules.Billing.Entities;
using SniperKOZA.Modules.Billing.Persistence;

namespace SniperKOZA.Modules.Billing.Services;

public sealed class PromotionsService(
    BillingDbContext dbContext,
    WalletService walletService)
{
    private static readonly IReadOnlyDictionary<AddonType, (string Name, string Description, int DurationHours, decimal BasePricePln)> Catalog =
        new Dictionary<AddonType, (string, string, int, decimal)>
        {
            [AddonType.LfgPromotion24h] = ("LFG Boost 24h", "Pin LFG post at the top of search results for 24 hours.", 24, 15.00m),
            [AddonType.LfgPromotion72h] = ("LFG Boost 72h", "Pin LFG post at the top of search results for 72 hours.", 72, 35.00m),
            [AddonType.LfgPromotion7d] = ("LFG Boost 7 Days", "Pin LFG post at the top of search results for 7 days.", 168, 65.00m),
            [AddonType.ProfileCosmeticPack] = ("Cosmetic Profile Pack", "Unlock custom profile badge and nickname styling for 30 days.", 720, 20.00m),
            [AddonType.ExtendedPdfReports] = ("Extended PDF Reports", "Unlock unlimited tactical and financial PDF exports for 30 days.", 720, 25.00m)
        };

    public async Task<IReadOnlyList<AddonCatalogItemDto>> GetCatalogAsync(CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;
        var activeDiscounts = await dbContext.TimedDiscounts
            .AsNoTracking()
            .Where(d => d.IsActive && d.StartsAtUtc <= nowUtc && d.ExpiresAtUtc > nowUtc)
            .OrderByDescending(d => d.DiscountPercent)
            .ToListAsync(cancellationToken);

        return Catalog
            .Select(entry =>
            {
                var matchingDiscount = activeDiscounts.FirstOrDefault(d =>
                    d.TargetAddonType is null || d.TargetAddonType == entry.Key);

                var effectivePrice = matchingDiscount is null
                    ? entry.Value.BasePricePln
                    : decimal.Round(entry.Value.BasePricePln * (1m - matchingDiscount.DiscountPercent / 100m), 2);

                return new AddonCatalogItemDto(
                    entry.Key,
                    entry.Value.Name,
                    entry.Value.Description,
                    entry.Value.DurationHours,
                    entry.Value.BasePricePln,
                    effectivePrice,
                    matchingDiscount?.Code,
                    matchingDiscount?.DiscountPercent);
            })
            .ToList();
    }

    public async Task<IReadOnlyList<TimedDiscountDto>> GetActiveDiscountsAsync(CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;
        return await dbContext.TimedDiscounts
            .AsNoTracking()
            .Where(d => d.IsActive && d.ExpiresAtUtc > nowUtc)
            .OrderBy(d => d.ExpiresAtUtc)
            .Select(d => new TimedDiscountDto(
                d.Id,
                d.Code,
                d.TargetAddonType.HasValue ? d.TargetAddonType.Value.ToString() : null,
                d.DiscountPercent,
                d.IsActive,
                d.StartsAtUtc,
                d.ExpiresAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<BillingOperationResult<TimedDiscountDto>> CreateDiscountAsync(
        CreateTimedDiscountRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Trim().Length < 3 || request.Code.Trim().Length > 64)
        {
            return BillingOperationResult<TimedDiscountDto>.Fail(422, "Discount code must be between 3 and 64 characters.");
        }

        if (request.DiscountPercent <= 0m || request.DiscountPercent > 90m)
        {
            return BillingOperationResult<TimedDiscountDto>.Fail(422, "DiscountPercent must be between 0.01 and 90.00.");
        }

        if (request.DurationHours < 1 || request.DurationHours > 720)
        {
            return BillingOperationResult<TimedDiscountDto>.Fail(422, "DurationHours must be between 1 and 720.");
        }

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var exists = await dbContext.TimedDiscounts
            .AsNoTracking()
            .AnyAsync(d => d.Code == normalizedCode, cancellationToken);

        if (exists)
        {
            return BillingOperationResult<TimedDiscountDto>.Fail(409, $"Discount code {normalizedCode} already exists.");
        }

        var nowUtc = DateTime.UtcNow;
        var entity = new TimedDiscount
        {
            Id = Guid.NewGuid(),
            Code = normalizedCode,
            TargetAddonType = request.TargetAddonType,
            DiscountPercent = decimal.Round(request.DiscountPercent, 2),
            IsActive = true,
            StartsAtUtc = nowUtc,
            ExpiresAtUtc = nowUtc.AddHours(request.DurationHours),
            CreatedAtUtc = nowUtc
        };

        dbContext.TimedDiscounts.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return BillingOperationResult<TimedDiscountDto>.Created(new TimedDiscountDto(
            entity.Id,
            entity.Code,
            entity.TargetAddonType?.ToString(),
            entity.DiscountPercent,
            entity.IsActive,
            entity.StartsAtUtc,
            entity.ExpiresAtUtc));
    }

    public async Task<IReadOnlyList<ActiveAddonDto>> GetUserAddonsAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await dbContext.ActiveAddons
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsActive)
            .ThenByDescending(a => a.ExpiresAtUtc)
            .Select(a => new ActiveAddonDto(
                a.Id,
                a.UserId,
                a.LfgPostId,
                a.AddonType.ToString(),
                a.IsActive,
                a.ExpiresAtUtc,
                a.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<BillingOperationResult<PurchaseAddonResponse>> PurchaseAddonAsync(
        Guid userId,
        PurchaseAddonRequest request,
        CancellationToken cancellationToken)
    {
        if (!Catalog.TryGetValue(request.AddonType, out var item))
        {
            return BillingOperationResult<PurchaseAddonResponse>.Fail(422, "Unknown addon type.");
        }

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return BillingOperationResult<PurchaseAddonResponse>.Fail(422, "IdempotencyKey is required.");
        }

        var isLfgBoost = request.AddonType is AddonType.LfgPromotion24h or AddonType.LfgPromotion72h or AddonType.LfgPromotion7d;
        LfgPost? targetPost = null;

        if (isLfgBoost)
        {
            if (!request.LfgPostId.HasValue)
            {
                return BillingOperationResult<PurchaseAddonResponse>.Fail(422, "LfgPostId is required for LFG promotion purchases.");
            }

            targetPost = await dbContext.LfgPosts.FirstOrDefaultAsync(p => p.Id == request.LfgPostId.Value, cancellationToken);
            if (targetPost is null)
            {
                return BillingOperationResult<PurchaseAddonResponse>.Fail(404, $"LFG post {request.LfgPostId.Value} was not found.");
            }
        }

        var nowUtc = DateTime.UtcNow;
        TimedDiscount? appliedDiscount = null;

        if (!string.IsNullOrWhiteSpace(request.DiscountCode))
        {
            var code = request.DiscountCode.Trim().ToUpperInvariant();
            appliedDiscount = await dbContext.TimedDiscounts
                .AsNoTracking()
                .FirstOrDefaultAsync(d =>
                    d.Code == code &&
                    d.IsActive &&
                    d.StartsAtUtc <= nowUtc &&
                    d.ExpiresAtUtc > nowUtc &&
                    (d.TargetAddonType == null || d.TargetAddonType == request.AddonType),
                    cancellationToken);

            if (appliedDiscount is null)
            {
                return BillingOperationResult<PurchaseAddonResponse>.Fail(422, $"Discount code {code} is invalid or expired.");
            }
        }
        else
        {
            appliedDiscount = await dbContext.TimedDiscounts
                .AsNoTracking()
                .Where(d =>
                    d.IsActive &&
                    d.StartsAtUtc <= nowUtc &&
                    d.ExpiresAtUtc > nowUtc &&
                    (d.TargetAddonType == null || d.TargetAddonType == request.AddonType))
                .OrderByDescending(d => d.DiscountPercent)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var discountPercent = appliedDiscount?.DiscountPercent ?? 0m;
        var finalPrice = decimal.Round(item.BasePricePln * (1m - discountPercent / 100m), 2);
        var description = appliedDiscount is null
            ? $"Purchase: {item.Name}"
            : $"Purchase: {item.Name} (discount {appliedDiscount.Code} -{discountPercent:0.##}%)";

        var txResult = await walletService.ExecuteTransactionAsync(
            userId,
            new CreateWalletTransactionRequest(
                -finalPrice,
                WalletTransactionType.AddonPurchase,
                description,
                request.IdempotencyKey.Trim()),
            cancellationToken);

        if (!txResult.Success || txResult.Data is null)
        {
            return BillingOperationResult<PurchaseAddonResponse>.Fail(txResult.StatusCode, txResult.Error ?? "Wallet transaction failed.");
        }

        var expiresAtUtc = nowUtc.AddHours(item.DurationHours);
        var addon = new ActiveAddon
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LfgPostId = targetPost?.Id,
            AddonType = request.AddonType,
            IsActive = true,
            ExpiresAtUtc = expiresAtUtc,
            CreatedAtUtc = nowUtc
        };

        dbContext.ActiveAddons.Add(addon);

        if (targetPost is not null)
        {
            var baseExpiry = targetPost.IsPromoted && targetPost.PromotedUntilUtc.HasValue && targetPost.PromotedUntilUtc.Value > nowUtc
                ? targetPost.PromotedUntilUtc.Value
                : nowUtc;

            targetPost.IsPromoted = true;
            targetPost.PromotedUntilUtc = baseExpiry.AddHours(item.DurationHours);
            targetPost.UpdatedAtUtc = nowUtc;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var addonDto = new ActiveAddonDto(
            addon.Id,
            addon.UserId,
            addon.LfgPostId,
            addon.AddonType.ToString(),
            addon.IsActive,
            addon.ExpiresAtUtc,
            addon.CreatedAtUtc);

        return BillingOperationResult<PurchaseAddonResponse>.Created(
            new PurchaseAddonResponse(
                addonDto,
                txResult.Data,
                item.BasePricePln,
                finalPrice,
                discountPercent,
                appliedDiscount?.Code));
    }
}
