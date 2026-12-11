using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SniperKOZA.Modules.Billing.Contracts;
using SniperKOZA.Modules.Billing.Persistence;
using SniperKOZA.Modules.Billing.Services;

namespace SniperKOZA.Modules.Billing.Controllers;

[ApiController]
[Route("api/billing")]
[Tags("Billing")]
public sealed class BillingController(
    WalletService walletService,
    BillingSeeder seeder) : ControllerBase
{
    [HttpGet("wallets/{userId:guid}")]
    [EndpointSummary("Get PLN wallet by user ID")]
    [EndpointDescription("Returns the prepaid PLN wallet balance and metadata for the specified user.")]
    [ProducesResponseType(typeof(WalletDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WalletDto>> GetWallet(Guid userId, CancellationToken cancellationToken)
    {
        var wallet = await walletService.GetWalletByUserIdAsync(userId, cancellationToken);
        if (wallet is null)
        {
            return Problem(statusCode: 404, title: "Not Found", detail: $"Wallet for user {userId} was not found.");
        }

        return Ok(wallet);
    }

    [HttpPost("wallets/{userId:guid}/signup-bonus")]
    [EndpointSummary("Claim one-time signup bonus")]
    [EndpointDescription("Credits a one-time 50.00 PLN welcome bonus atomically using an idempotency key.")]
    [ProducesResponseType(typeof(WalletTransactionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(WalletTransactionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WalletTransactionDto>> ClaimSignupBonus(
        Guid userId,
        [FromBody] ClaimSignupBonusRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await walletService.ClaimSignupBonusAsync(userId, request?.IdempotencyKey, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Signup bonus failed", detail: result.Error);
        }

        return StatusCode(result.StatusCode, result.Data);
    }

    [HttpPost("wallets/{userId:guid}/top-up")]
    [EndpointSummary("Top up PLN wallet")]
    [EndpointDescription("Executes an atomic, idempotent simulated PLN top-up on the user's prepaid wallet.")]
    [ProducesResponseType(typeof(WalletTransactionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(WalletTransactionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<WalletTransactionDto>> TopUpWallet(
        Guid userId,
        [FromBody] TopUpWalletRequest request,
        CancellationToken cancellationToken)
    {
        var result = await walletService.TopUpAsync(userId, request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Top-up failed", detail: result.Error);
        }

        return StatusCode(result.StatusCode, result.Data);
    }

    [HttpPost("wallets/{userId:guid}/transactions")]
    [EndpointSummary("Execute atomic wallet transaction")]
    [EndpointDescription("Applies a debit or credit transaction atomically with balance validation and idempotency key protection.")]
    [ProducesResponseType(typeof(WalletTransactionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(WalletTransactionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<WalletTransactionDto>> CreateTransaction(
        Guid userId,
        [FromBody] CreateWalletTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await walletService.ExecuteTransactionAsync(userId, request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Transaction failed", detail: result.Error);
        }

        return StatusCode(result.StatusCode, result.Data);
    }

    [HttpGet("wallets/{userId:guid}/transactions")]
    [EndpointSummary("List wallet transactions with SFWP")]
    [EndpointDescription("Returns paginated wallet transaction history with backend sorting, filtering, searching, and pagination.")]
    [ProducesResponseType(typeof(PagedResult<WalletTransactionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<WalletTransactionDto>>> GetTransactions(
        Guid userId,
        [FromQuery] WalletTransactionQueryParameters query,
        CancellationToken cancellationToken)
    {
        var result = await walletService.GetTransactionsAsync(userId, query, cancellationToken);
        return Ok(result);
    }

    [HttpPost("seed")]
    [EndpointSummary("Seed sample billing wallets and transactions")]
    [EndpointDescription("Populates sample prepaid PLN wallets and at least 120 idempotent transactions for testing SFWP.")]
    [ProducesResponseType(typeof(SeedBillingResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<SeedBillingResponse>> SeedBillingData(
        [FromQuery] int transactionCount = 120,
        CancellationToken cancellationToken = default)
    {
        var result = await seeder.SeedAsync(transactionCount, cancellationToken);
        return Ok(result);
    }
}
