using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SniperKOZA.Modules.Squads.Options;
using SniperKOZA.Modules.Squads.Persistence;
using SniperKOZA.Modules.Squads.Services;

namespace SniperKOZA.Modules.Squads;

public static class SquadsModuleExtensions
{
    public static IServiceCollection AddSquadsModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration["ConnectionStrings:DefaultConnection"];

        services.Configure<SquadMediaOptions>(configuration.GetSection(SquadMediaOptions.SectionName));

        services.AddDbContext<SquadsDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "squads")));

        services.AddScoped<SquadLogoStorageService>();
        services.AddScoped<SquadsService>();
        services.AddScoped<SquadsSeeder>();

        return services;
    }
}
