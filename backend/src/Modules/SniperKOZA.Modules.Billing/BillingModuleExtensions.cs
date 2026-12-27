using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuestPDF.Infrastructure;
using SniperKOZA.Modules.Billing.Controllers;
using SniperKOZA.Modules.Billing.Persistence;
using SniperKOZA.Modules.Billing.Services;

namespace SniperKOZA.Modules.Billing;

public static class BillingModuleExtensions
{
    public static IServiceCollection AddBillingModule(this IServiceCollection services, IConfiguration configuration)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        var connectionString = configuration["ConnectionStrings:DefaultConnection"];

        services.AddDbContext<BillingDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "billing")));

        services.AddScoped<WalletService>();
        services.AddScoped<BillingSeeder>();
        services.AddScoped<LfgService>();
        services.AddScoped<LfgSeeder>();
        services.AddScoped<PromotionsService>();
        services.AddScoped<AddonExpirationWorker>();
        services.AddScoped<BillingPdfReportService>();

        services.AddControllers()
            .AddApplicationPart(typeof(BillingController).Assembly);

        return services;
    }
}
