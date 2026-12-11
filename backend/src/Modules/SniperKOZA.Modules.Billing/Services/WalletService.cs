using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SniperKOZA.Modules.Billing.Contracts;
using SniperKOZA.Modules.Billing.Entities;
using SniperKOZA.Modules.Billing.Persistence;

namespace SniperKOZA.Modules.Billing.Services;

public sealed class WalletService(BillingDbContext dbContext)
{
    private const decimal SignupBonusAmountPln = 50.00m;
    private const decimal MaxTopUpAmountPln = 10000.00m;

    public async Task<WalletDto?> GetWalletByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await dbContext.Wallets
            .AsNoTracking()
            .Where(w => w.UserId == userId)
            .Select(w => new WalletDto(
                w.Id,
                w.UserId,
                w.BalancePln,
                w.SignupBonusClaimed,
                w.CreatedAtUtc,
                w.UpdatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<BillingOperationResult<WalletTransactionDto>> ClaimSignupBonusAsync(
        Guid userId,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var effectiveKey = string.IsNullOrWhiteSpace(idempotencyKey)
            ? $"signup-bonus-{userId:N}"
            : idempotencyKey.Trim();

        await using var tx = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        try
        {
            var now = DateTime.UtcNow;
            var wallet = await dbContext.Wallets
                .FirstOrDefaultAsync(w => w.UserId == userId, cancellationToken);

            if (wallet is null)
            {
                wallet = new Wallet
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    BalancePln = 0m,
                    SignupBonusClaimed = false,
                    ConcurrencyStamp = Guid.NewGuid(),
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
                dbContext.Wallets.Add(wallet);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            var existingTx = await dbContext.WalletTransactions
                .AsNoTracking()
                .Where(t => t.WalletId == wallet.Id && t.IdempotencyKey == effectiveKey)
                .Select(t => ToDto(t))
                .FirstOrDefaultAsync(cancellationToken);

            if (existingTx is not null)
            {
                await tx.CommitAsync(cancellationToken);
                return BillingOperationResult<WalletTransactionDto>.Ok(existingTx);
            }

            if (wallet.SignupBonusClaimed)
            {
                await tx.RollbackAsync(cancellationToken);
                return BillingOperationResult<WalletTransactionDto>.Fail(409, "Signup bonus has already been claimed for this wallet.");
            }

            wallet.BalancePln += SignupBonusAmountPln;
            wallet.SignupBonusClaimed = true;
            wallet.ConcurrencyStamp = Guid.NewGuid();
            wallet.UpdatedAtUtc = now;

            var transaction = new WalletTransaction
            {
                Id = Guid.NewGuid(),
                WalletId = wallet.Id,
                AmountPln = SignupBonusAmountPln,
                BalanceAfterPln = wallet.BalancePln,
                TransactionType = WalletTransactionType.SignupBonus,
                Description = "One-time signup welcome bonus",
                IdempotencyKey = effectiveKey,
                CreatedAtUtc = now
            };

            dbContext.WalletTransactions.Add(transaction);
            await dbContext.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return BillingOperationResult<WalletTransactionDto>.Created(ToDto(transaction));
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(cancellationToken);
            return BillingOperationResult<WalletTransactionDto>.Fail(409, "Concurrent wallet modification detected. Please retry.");
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            await tx.RollbackAsync(cancellationToken);
            return BillingOperationResult<WalletTransactionDto>.Fail(409, "Duplicate idempotency key or concurrent wallet creation.");
        }
    }

    public async Task<BillingOperationResult<WalletTransactionDto>> TopUpAsync(
        Guid userId,
        TopUpWalletRequest request,
        CancellationToken cancellationToken)
    {
        if (request.AmountPln <= 0m || request.AmountPln > MaxTopUpAmountPln)
        {
            return BillingOperationResult<WalletTransactionDto>.Fail(
                422,
                $"Top-up amount must be greater than 0 and at most {MaxTopUpAmountPln:F2} PLN.");
        }

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return BillingOperationResult<WalletTransactionDto>.Fail(422, "IdempotencyKey is required.");
        }

        var description = string.IsNullOrWhiteSpace(request.Description)
            ? "Simulated PLN wallet top-up"
            : request.Description.Trim();

        return await ExecuteAtomicMutationAsync(
            userId,
            decimal.Round(request.AmountPln, 2),
            WalletTransactionType.TestTopUp,
            description,
            request.IdempotencyKey.Trim(),
            createWalletIfMissing: true,
            cancellationToken);
    }

    public async Task<BillingOperationResult<WalletTransactionDto>> ExecuteTransactionAsync(
        Guid userId,
        CreateWalletTransactionRequest request,
        CancellationToken cancellationToken)
    {
        if (request.AmountPln == 0m)
        {
            return BillingOperationResult<WalletTransactionDto>.Fail(422, "Transaction amount cannot be zero.");
        }

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return BillingOperationResult<WalletTransactionDto>.Fail(422, "IdempotencyKey is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return BillingOperationResult<WalletTransactionDto>.Fail(422, "Description is required.");
        }

        return await ExecuteAtomicMutationAsync(
            userId,
            decimal.Round(request.AmountPln, 2),
            request.TransactionType,
            request.Description.Trim(),
            request.IdempotencyKey.Trim(),
            createWalletIfMissing: false,
            cancellationToken);
    }

    public async Task<PagedResult<WalletTransactionDto>> GetTransactionsAsync(
        Guid userId,
        WalletTransactionQueryParameters query,
        CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var baseQuery = dbContext.WalletTransactions
            .AsNoTracking()
            .Where(t => t.Wallet.UserId == userId);

        if (query.TransactionType.HasValue)
        {
            baseQuery = baseQuery.Where(t => t.TransactionType == query.TransactionType.Value);
        }

        if (query.MinAmountPln.HasValue)
        {
            baseQuery = baseQuery.Where(t => t.AmountPln >= query.MinAmountPln.Value);
        }

        if (query.MaxAmountPln.HasValue)
        {
            baseQuery = baseQuery.Where(t => t.AmountPln <= query.MaxAmountPln.Value);
        }

        if (query.FromUtc.HasValue)
        {
            baseQuery = baseQuery.Where(t => t.CreatedAtUtc >= query.FromUtc.Value);
        }

        if (query.ToUtc.HasValue)
        {
            baseQuery = baseQuery.Where(t => t.CreatedAtUtc <= query.ToUtc.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            baseQuery = baseQuery.Where(t =>
                EF.Functions.ILike(t.Description, $"%{term}%") ||
                EF.Functions.ILike(t.IdempotencyKey, $"%{term}%"));
        }

        var descending = !string.Equals(query.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var sortBy = query.SortBy?.Trim().ToLowerInvariant();

        baseQuery = sortBy switch
        {
            "amountpln" => descending
                ? baseQuery.OrderByDescending(t => t.AmountPln).ThenByDescending(t => t.Id)
                : baseQuery.OrderBy(t => t.AmountPln).ThenBy(t => t.Id),
            "balanceafterpln" => descending
                ? baseQuery.OrderByDescending(t => t.BalanceAfterPln).ThenByDescending(t => t.Id)
                : baseQuery.OrderBy(t => t.BalanceAfterPln).ThenBy(t => t.Id),
            "transactiontype" => descending
                ? baseQuery.OrderByDescending(t => t.TransactionType).ThenByDescending(t => t.CreatedAtUtc)
                : baseQuery.OrderBy(t => t.TransactionType).ThenBy(t => t.CreatedAtUtc),
            _ => descending
                ? baseQuery.OrderByDescending(t => t.CreatedAtUtc).ThenByDescending(t => t.Id)
                : baseQuery.OrderBy(t => t.CreatedAtUtc).ThenBy(t => t.Id)
        };

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        var items = await baseQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new WalletTransactionDto(
                t.Id,
                t.WalletId,
                t.AmountPln,
                t.BalanceAfterPln,
                t.TransactionType.ToString(),
                t.Description,
                t.IdempotencyKey,
                t.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<WalletTransactionDto>(items, page, pageSize, totalCount, totalPages);
    }

    private async Task<BillingOperationResult<WalletTransactionDto>> ExecuteAtomicMutationAsync(
        Guid userId,
        decimal amountPln,
        WalletTransactionType transactionType,
        string description,
        string idempotencyKey,
        bool createWalletIfMissing,
        CancellationToken cancellationToken)
    {
        await using var tx = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        try
        {
            var now = DateTime.UtcNow;
            var wallet = await dbContext.Wallets
                .FirstOrDefaultAsync(w => w.UserId == userId, cancellationToken);

            if (wallet is null)
            {
                if (!createWalletIfMissing)
                {
                    await tx.RollbackAsync(cancellationToken);
                    return BillingOperationResult<WalletTransactionDto>.Fail(404, $"Wallet for user {userId} was not found.");
                }

                wallet = new Wallet
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    BalancePln = 0m,
                    SignupBonusClaimed = false,
                    ConcurrencyStamp = Guid.NewGuid(),
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
                dbContext.Wallets.Add(wallet);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            var existingTx = await dbContext.WalletTransactions
                .AsNoTracking()
                .Where(t => t.WalletId == wallet.Id && t.IdempotencyKey == idempotencyKey)
                .Select(t => ToDto(t))
                .FirstOrDefaultAsync(cancellationToken);

            if (existingTx is not null)
            {
                await tx.CommitAsync(cancellationToken);
                return BillingOperationResult<WalletTransactionDto>.Ok(existingTx);
            }

            var nextBalance = wallet.BalancePln + amountPln;
            if (nextBalance < 0m)
            {
                await tx.RollbackAsync(cancellationToken);
                return BillingOperationResult<WalletTransactionDto>.Fail(422, "Insufficient wallet balance in PLN.");
            }

            wallet.BalancePln = nextBalance;
            wallet.ConcurrencyStamp = Guid.NewGuid();
            wallet.UpdatedAtUtc = now;

            var transaction = new WalletTransaction
            {
                Id = Guid.NewGuid(),
                WalletId = wallet.Id,
                AmountPln = amountPln,
                BalanceAfterPln = nextBalance,
                TransactionType = transactionType,
                Description = description,
                IdempotencyKey = idempotencyKey,
                CreatedAtUtc = now
            };

            dbContext.WalletTransactions.Add(transaction);
            await dbContext.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return BillingOperationResult<WalletTransactionDto>.Created(ToDto(transaction));
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(cancellationToken);
            return BillingOperationResult<WalletTransactionDto>.Fail(409, "Concurrent wallet modification detected. Please retry.");
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            await tx.RollbackAsync(cancellationToken);
            return BillingOperationResult<WalletTransactionDto>.Fail(409, "Duplicate idempotency key detected.");
        }
    }

    private static WalletTransactionDto ToDto(WalletTransaction t) =>
        new(
            t.Id,
            t.WalletId,
            t.AmountPln,
            t.BalanceAfterPln,
            t.TransactionType.ToString(),
            t.Description,
            t.IdempotencyKey,
            t.CreatedAtUtc);

    private static bool IsUniqueConstraintViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException pgEx && pgEx.SqlState == PostgresErrorCodes.UniqueViolation;
}
