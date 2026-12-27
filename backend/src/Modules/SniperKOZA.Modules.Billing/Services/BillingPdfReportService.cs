using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SniperKOZA.Modules.Billing.Persistence;

namespace SniperKOZA.Modules.Billing.Services;

public sealed class BillingPdfReportService(
    BillingDbContext dbContext,
    LfgService lfgService)
{
    public async Task<byte[]?> GenerateWalletReportAsync(Guid userId, CancellationToken cancellationToken)
    {
        var wallet = await dbContext.Wallets
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.UserId == userId, cancellationToken);

        if (wallet is null)
        {
            return null;
        }

        var transactions = await dbContext.WalletTransactions
            .AsNoTracking()
            .Where(t => t.WalletId == wallet.Id)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Take(40)
            .ToListAsync(cancellationToken);

        var activeAddons = await dbContext.ActiveAddons
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.IsActive)
            .OrderBy(a => a.ExpiresAtUtc)
            .ToListAsync(cancellationToken);

        var generatedUtc = DateTime.UtcNow;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(style => style.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Column(col =>
                {
                    col.Item().Text("SniperKOZA - Financial Wallet Report").FontSize(18).Bold().FontColor(Colors.Indigo.Darken2);
                    col.Item().Text($"User ID: {userId} | Generated UTC: {generatedUtc:yyyy-MM-dd HH:mm:ss}").FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(12);

                    col.Item().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Row(row =>
                    {
                        row.RelativeItem().Text($"Current Balance: {wallet.BalancePln:F2} PLN").Bold().FontSize(12);
                        row.RelativeItem().Text($"Signup Bonus Claimed: {(wallet.SignupBonusClaimed ? "Yes" : "No")}").FontSize(10);
                    });

                    if (activeAddons.Count > 0)
                    {
                        col.Item().Text("Active Timed Addons").FontSize(13).Bold();
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(2);
                                columns.RelativeColumn(2);
                                columns.RelativeColumn(2);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Text("Addon Type").Bold();
                                header.Cell().Text("LFG Post ID").Bold();
                                header.Cell().Text("Expires UTC").Bold();
                            });

                            foreach (var addon in activeAddons)
                            {
                                table.Cell().Text(addon.AddonType.ToString());
                                table.Cell().Text(addon.LfgPostId?.ToString() ?? "-");
                                table.Cell().Text(addon.ExpiresAtUtc.ToString("yyyy-MM-dd HH:mm"));
                            }
                        });
                    }

                    col.Item().Text($"Recent Transactions ({transactions.Count})").FontSize(13).Bold();
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(1.5f);
                            columns.RelativeColumn(1.5f);
                            columns.RelativeColumn(3);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Text("Date UTC").Bold();
                            header.Cell().Text("Type").Bold();
                            header.Cell().Text("Amount").Bold();
                            header.Cell().Text("Balance").Bold();
                            header.Cell().Text("Description").Bold();
                        });

                        foreach (var tx in transactions)
                        {
                            table.Cell().Text(tx.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm"));
                            table.Cell().Text(tx.TransactionType.ToString());
                            table.Cell().Text($"{tx.AmountPln:+0.00;-0.00} PLN");
                            table.Cell().Text($"{tx.BalanceAfterPln:F2} PLN");
                            table.Cell().Text(tx.Description);
                        }
                    });
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("SniperKOZA Billing Report - Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    public async Task<byte[]?> GenerateTacticalLfgReportAsync(Guid lfgPostId, CancellationToken cancellationToken)
    {
        var post = await lfgService.GetPostByIdAsync(lfgPostId, cancellationToken);
        if (post is null)
        {
            return null;
        }

        var matchResult = await lfgService.MatchCandidatesAsync(lfgPostId, 10, cancellationToken);
        var candidates = matchResult.Data?.Candidates ?? Array.Empty<Contracts.LfgCandidateMatchDto>();
        var missingRoles = matchResult.Data?.MissingSquadRoles ?? Array.Empty<string>();
        var generatedUtc = DateTime.UtcNow;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(style => style.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Column(col =>
                {
                    col.Item().Text("SniperKOZA - Tactical LFG & FCM Matchmaking Report").FontSize(18).Bold().FontColor(Colors.Indigo.Darken2);
                    col.Item().Text($"Squad: {post.SquadName} | Post ID: {post.Id} | Generated UTC: {generatedUtc:yyyy-MM-dd HH:mm:ss}").FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(12);

                    col.Item().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(info =>
                    {
                        info.Spacing(4);
                        info.Item().Text(post.Title).Bold().FontSize(12);
                        info.Item().Text($"Desired Role: {post.DesiredRole} | Min Premier Rank: {post.MinRank} | Maps: {string.Join(", ", post.PreferredMaps)}");
                        info.Item().Text($"Promoted: {(post.IsPromoted ? $"Yes (until {post.PromotedUntilUtc:yyyy-MM-dd HH:mm} UTC)" : "No")}");
                        info.Item().Text($"Missing Squad Roles: {(missingRoles.Count > 0 ? string.Join(", ", missingRoles) : "None")}");
                    });

                    col.Item().Text($"Top FCM Candidate Recommendations ({candidates.Count})").FontSize(13).Bold();
                    if (candidates.Count == 0)
                    {
                        col.Item().Text("No player FCM profiles are currently available for ranking.").Italic();
                    }
                    else
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(2);
                                columns.RelativeColumn(1.5f);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(4);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Text("SteamID64").Bold();
                                header.Cell().Text("Role").Bold();
                                header.Cell().Text("Score").Bold();
                                header.Cell().Text("EMA-5 ADR").Bold();
                                header.Cell().Text("FCM Explanation").Bold();
                            });

                            foreach (var c in candidates)
                            {
                                table.Cell().Text(c.SteamId64);
                                table.Cell().Text(c.DominantTacticalRole);
                                table.Cell().Text($"{c.MatchScore:F1}%");
                                table.Cell().Text($"{c.Ema5Adr:F1}");
                                table.Cell().Text(c.Explanation);
                            }
                        });
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("SniperKOZA Tactical Report - Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }
}
