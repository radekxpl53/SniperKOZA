using SniperKOZA.Modules.Billing.Entities;

namespace SniperKOZA.Modules.Billing.Contracts;

public sealed record AddonCatalogItemDto(
    AddonType AddonType,
    string Name,
    string Description,
    int DurationHours,
    decimal BasePricePln,
    decimal EffectivePricePln,
    string? ActiveDiscountCode,
    decimal? DiscountPercent);

public sealed record TimedDiscountDto(
    Guid Id,
    string Code,
    string? TargetAddonType,
    decimal DiscountPercent,
    bool IsActive,
    DateTime StartsAtUtc,
    DateTime ExpiresAtUtc);

public sealed record CreateTimedDiscountRequest(
    string Code,
    AddonType? TargetAddonType,
    decimal DiscountPercent,
    int DurationHours);

public sealed record PurchaseAddonRequest(
    AddonType AddonType,
    Guid? LfgPostId,
    string? DiscountCode,
    string IdempotencyKey);

public sealed record ActiveAddonDto(
    Guid Id,
    Guid UserId,
    Guid? LfgPostId,
    string AddonType,
    bool IsActive,
    DateTime ExpiresAtUtc,
    DateTime CreatedAtUtc);

public sealed record PurchaseAddonResponse(
    ActiveAddonDto Addon,
    WalletTransactionDto Transaction,
    decimal BasePricePln,
    decimal FinalPricePln,
    decimal DiscountAppliedPercent,
    string? DiscountCode);

public sealed record ExpireUtcResult(
    int ExpiredAddonsCount,
    int ExpiredPromotionsCount,
    int ExpiredDiscountsCount,
    DateTime ExecutedAtUtc);
