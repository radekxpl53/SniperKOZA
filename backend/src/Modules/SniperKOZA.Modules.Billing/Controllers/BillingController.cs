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
    PromotionsService promotionsService,
    AddonExpirationWorker expirationWorker,
    BillingPdfReportService pdfReportService,
    BillingSeeder seeder) : ControllerBase
{
    [HttpGet("catalog")]
    [EndpointSummary("Get addon and promotion catalog")]
    [EndpointDescription("Returns available LFG promotions, cosmetic packs, and PDF report packs with any active UTC timed discounts applied.")]
    [ProducesResponseType(typeof(IReadOnlyList<AddonCatalogItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AddonCatalogItemDto>>> GetCatalog(CancellationToken cancellationToken)
    {
        var items = await promotionsService.GetCatalogAsync(cancellationToken);
        return Ok(items);
    }

    [HttpGet("discounts")]
    [EndpointSummary("List active timed discounts")]
    [EndpointDescription("Returns currently active or upcoming timed promotional discounts based on UTC time.")]
    [ProducesResponseType(typeof(IReadOnlyList<TimedDiscountDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TimedDiscountDto>>> GetDiscounts(CancellationToken cancellationToken)
    {
        var items = await promotionsService.GetActiveDiscountsAsync(cancellationToken);
        return Ok(items);
    }

    [HttpPost("discounts")]
    [EndpointSummary("Create a timed promotional discount")]
    [EndpointDescription("Creates a time-limited percentage discount code expiring automatically in UTC.")]
    [ProducesResponseType(typeof(TimedDiscountDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TimedDiscountDto>> CreateDiscount(
        [FromBody] CreateTimedDiscountRequest request,
        CancellationToken cancellationToken)
    {
        var result = await promotionsService.CreateDiscountAsync(request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Discount creation failed", detail: result.Error);
        }

        return StatusCode(result.StatusCode, result.Data);
    }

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

    [HttpGet("wallets/{userId:guid}/addons")]
    [EndpointSummary("List user addons and promotions")]
    [EndpointDescription("Returns active and expired timed addons purchased by the specified user.")]
    [ProducesResponseType(typeof(IReadOnlyList<ActiveAddonDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ActiveAddonDto>>> GetUserAddons(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var addons = await promotionsService.GetUserAddonsAsync(userId, cancellationToken);
        return Ok(addons);
    }

    [HttpPost("wallets/{userId:guid}/purchases")]
    [EndpointSummary("Purchase timed addon or LFG promotion")]
    [EndpointDescription("Purchases an LFG promotion (24h/72h/7d), cosmetic pack, or extended PDF report pack atomically from the PLN wallet, applying active UTC discounts.")]
    [ProducesResponseType(typeof(PurchaseAddonResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PurchaseAddonResponse>> PurchaseAddon(
        Guid userId,
        [FromBody] PurchaseAddonRequest request,
        CancellationToken cancellationToken)
    {
        var result = await promotionsService.PurchaseAddonAsync(userId, request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Addon purchase failed", detail: result.Error);
        }

        return StatusCode(result.StatusCode, result.Data);
    }

    [HttpGet("wallets/{userId:guid}/report.pdf")]
    [EndpointSummary("Export wallet financial report as PDF")]
    [EndpointDescription("Generates a QuestPDF report containing PLN balance, active addons, and recent wallet transactions.")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadWalletReport(Guid userId, CancellationToken cancellationToken)
    {
        var pdfBytes = await pdfReportService.GenerateWalletReportAsync(userId, cancellationToken);
        if (pdfBytes is null)
        {
            return Problem(statusCode: 404, title: "Not Found", detail: $"Wallet for user {userId} was not found.");
        }

        return File(pdfBytes, "application/pdf", $"sniperkoza-wallet-{userId}.pdf");
    }

    [HttpPost("workers/expire-utc")]
    [EndpointSummary("Trigger UTC expiration sweep")]
    [EndpointDescription("Executes the Hangfire UTC expiration worker logic on-demand to deactivate elapsed LFG promotions, addons, and discounts.")]
    [ProducesResponseType(typeof(ExpireUtcResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<ExpireUtcResult>> RunUtcExpiration(CancellationToken cancellationToken)
    {
        var result = await expirationWorker.ExpireElapsedAsync(cancellationToken);
        return Ok(result);
    }

    [HttpPost("seed")]
    [EndpointSummary("Seed sample billing wallets, transactions, and discount")]
    [EndpointDescription("Populates sample prepaid PLN wallets, transactions, and an active UTC discount code for testing SFWP.")]
    [ProducesResponseType(typeof(SeedBillingResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<SeedBillingResponse>> SeedBillingData(
        [FromQuery] int transactionCount = 120,
        CancellationToken cancellationToken = default)
    {
        var result = await seeder.SeedAsync(transactionCount, cancellationToken);
        return Ok(result);
    }
}
