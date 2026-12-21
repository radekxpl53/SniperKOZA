using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SniperKOZA.Modules.Billing.Controllers;
using SniperKOZA.Modules.Billing.Persistence;
using SniperKOZA.Modules.Billing.Services;

namespace SniperKOZA.Modules.Billing;

public static class BillingModuleExtensions
{
    public static IServiceCollection AddBillingModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration["ConnectionStrings:DefaultConnection"];

        services.AddDbContext<BillingDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "billing")));

        services.AddScoped<WalletService>();
        services.AddScoped<BillingSeeder>();
        services.AddScoped<LfgService>();
        services.AddScoped<LfgSeeder>();

        services.AddControllers()
            .AddApplicationPart(typeof(BillingController).Assembly);

        return services;
    }
}
