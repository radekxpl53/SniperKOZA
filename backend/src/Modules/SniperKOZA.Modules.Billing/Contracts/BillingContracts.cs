using SniperKOZA.Modules.Billing.Entities;

namespace SniperKOZA.Modules.Billing.Contracts;

public sealed record WalletDto(
    Guid Id,
    Guid UserId,
    decimal BalancePln,
    bool SignupBonusClaimed,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record WalletTransactionDto(
    Guid Id,
    Guid WalletId,
    decimal AmountPln,
    decimal BalanceAfterPln,
    string TransactionType,
    string Description,
    string IdempotencyKey,
    DateTime CreatedAtUtc);

public sealed class WalletTransactionQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? SortBy { get; set; } = "createdAtUtc";
    public string? SortDirection { get; set; } = "desc";
    public WalletTransactionType? TransactionType { get; set; }
    public decimal? MinAmountPln { get; set; }
    public decimal? MaxAmountPln { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public string? Search { get; set; }
}

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record ClaimSignupBonusRequest(string? IdempotencyKey);

public sealed record TopUpWalletRequest(
    decimal AmountPln,
    string IdempotencyKey,
    string? Description);

public sealed record CreateWalletTransactionRequest(
    decimal AmountPln,
    WalletTransactionType TransactionType,
    string Description,
    string IdempotencyKey);

public sealed record SeedBillingResponse(int WalletsCreated, int TransactionsCreated);

public sealed record BillingOperationResult<T>(
    bool Success,
    int StatusCode,
    string? Error,
    T? Data)
{
    public static BillingOperationResult<T> Ok(T data) => new(true, 200, null, data);
    public static BillingOperationResult<T> Created(T data) => new(true, 201, null, data);
    public static BillingOperationResult<T> Fail(int statusCode, string error) => new(false, statusCode, error, default);
}
