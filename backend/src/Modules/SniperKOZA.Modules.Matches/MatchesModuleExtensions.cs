using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SniperKOZA.Modules.Matches.Controllers;
using SniperKOZA.Modules.Matches.Options;
using SniperKOZA.Modules.Matches.Persistence;
using SniperKOZA.Modules.Matches.Services;
using SniperKOZA.Shared.Contracts.Matches;
using StackExchange.Redis;

namespace SniperKOZA.Modules.Matches;

public static class MatchesModuleExtensions
{
    public static IServiceCollection AddMatchesModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration["ConnectionStrings:DefaultConnection"];

        services.AddDbContext<MatchesDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "matches")));

        services.Configure<IngestOptions>(options =>
        {
            var section = configuration.GetSection(IngestOptions.SectionName);
            var tempDir = section[nameof(IngestOptions.DemoTempDirectory)];
            if (!string.IsNullOrWhiteSpace(tempDir))
            {
                options.DemoTempDirectory = tempDir;
            }

            if (int.TryParse(section[nameof(IngestOptions.MaxDemoSizeMb)], out var maxMb) && maxMb > 0)
            {
                options.MaxDemoSizeMb = maxMb;
            }
        });

        var redisConnection = configuration["ConnectionStrings:Redis"];
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            // AbortOnConnectFail = false zeby API nie padalo na starcie gdy Redis wstaje chwilke pozniej
            var redisOptions = ConfigurationOptions.Parse(redisConnection);
            redisOptions.AbortOnConnectFail = false;

            services.TryAddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisOptions));
        }

        var fuzzyAiBaseUrl = configuration["Services:FuzzyAiBaseUrl"];
        if (string.IsNullOrWhiteSpace(fuzzyAiBaseUrl))
        {
            fuzzyAiBaseUrl = "http://localhost:8000";
        }

        services.AddHttpClient<IFuzzyAiClient, FuzzyAiClient>(client =>
        {
            client.BaseAddress = new Uri(fuzzyAiBaseUrl.TrimEnd('/'));
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        services.AddHttpClient<SteamProfileService>(client =>
        {
            client.BaseAddress = new Uri("https://api.steampowered.com");
            client.Timeout = TimeSpan.FromSeconds(8);
        });
        services.AddScoped<SniperKOZA.Shared.Contracts.Steam.ISteamProfileResolver>(sp =>
            sp.GetRequiredService<SteamProfileService>());

        services.AddScoped<IIngestQueuePublisher, RedisIngestQueuePublisher>();
        services.AddScoped<IIngestJobsReader, IngestJobsReader>();
        services.AddScoped<MatchesIngestService>();
        services.AddScoped<MatchesQueryService>();
        services.AddScoped<ResearchProxyService>();
        services.AddScoped<MatchesSeeder>();
        services.AddScoped<IPlayerFcmProfileReader, PlayerFcmProfileReader>();

        services.AddControllers()
            .AddApplicationPart(typeof(MatchesController).Assembly);

        return services;
    }
}
