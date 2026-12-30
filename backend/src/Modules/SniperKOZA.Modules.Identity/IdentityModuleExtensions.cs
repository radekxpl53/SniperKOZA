using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SniperKOZA.Modules.Identity.Options;
using SniperKOZA.Modules.Identity.Persistence;
using SniperKOZA.Modules.Identity.Services;
using SniperKOZA.Shared.Contracts.Identity;

namespace SniperKOZA.Modules.Identity;

public static class IdentityModuleExtensions
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration["ConnectionStrings:DefaultConnection"];

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<EncryptionOptions>(configuration.GetSection(EncryptionOptions.SectionName));
        services.Configure<MediaOptions>(configuration.GetSection(MediaOptions.SectionName));

        services.AddDbContext<IdentityDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "identity")));

        services.AddSingleton<PasswordHasherService>();
        services.AddSingleton<AesSecretProtector>();
        services.AddSingleton<TotpService>();
        services.AddSingleton<JwtTokenService>();
        services.AddSingleton<LoginRateLimiter>();

        services.AddHttpClient<SteamOpenIdService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        });

        services.AddScoped<IdentityService>();
        services.AddScoped<AdminUsersService>();
        services.AddScoped<AvatarStorageService>();
        services.AddScoped<ISteamLinkReader, SteamLinkReader>();
        services.AddScoped<IdentitySeeder>();

        return services;
    }
}
