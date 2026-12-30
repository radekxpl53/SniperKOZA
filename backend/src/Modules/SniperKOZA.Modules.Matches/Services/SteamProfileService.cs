using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SniperKOZA.Shared.Contracts.Steam;
using StackExchange.Redis;

namespace SniperKOZA.Modules.Matches.Services;

public sealed record SteamPlayerProfile(
    string SteamId64,
    string PersonaName,
    string AvatarUrl);

/// <summary>
/// Batchowe pobieranie prawdziwych nickow i avatarow Steam (ISteamUser/GetPlayerSummaries/v2)
/// z cache w Redisie (TTL 6h). Gdy brakuje Steam:WebApiKey, zwraca pusty slownik bez bledow.
/// </summary>
public sealed class SteamProfileService(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<SteamProfileService> logger,
    IConnectionMultiplexer? redis = null) : ISteamProfileResolver
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(6);
    private static readonly TimeSpan NegativeCacheTtl = TimeSpan.FromMinutes(30);
    private const string CachePrefix = "cache:steam:profile:";
    private const string NotFoundSentinel = "__NOT_FOUND__";

    async Task<IReadOnlyDictionary<string, ResolvedSteamProfile>> ISteamProfileResolver.ResolveProfilesAsync(
        IEnumerable<string> steamIds,
        CancellationToken cancellationToken)
    {
        var profiles = await ResolveProfilesAsync(steamIds, cancellationToken);
        return profiles.ToDictionary(
            kv => kv.Key,
            kv => new ResolvedSteamProfile(kv.Value.SteamId64, kv.Value.PersonaName, kv.Value.AvatarUrl),
            StringComparer.Ordinal);
    }

    public async Task<IReadOnlyDictionary<string, SteamPlayerProfile>> ResolveProfilesAsync(
        IEnumerable<string> steamIds,
        CancellationToken cancellationToken = default)
    {
        var uniqueIds = steamIds
            .Where(MatchesIngestService.IsValidSteamId64)
            .Select(s => s.Trim())
            .Distinct(StringComparer.Ordinal)
            .Take(100)
            .ToList();

        var result = new Dictionary<string, SteamPlayerProfile>(StringComparer.Ordinal);
        if (uniqueIds.Count == 0)
        {
            return result;
        }

        var missingIds = new List<string>();
        foreach (var steamId in uniqueIds)
        {
            var cached = await TryReadCacheAsync(steamId);
            if (cached is null)
            {
                missingIds.Add(steamId);
            }
            else if (cached != NotFoundSentinel)
            {
                try
                {
                    var profile = JsonSerializer.Deserialize<SteamPlayerProfile>(cached);
                    if (profile is not null && !string.IsNullOrWhiteSpace(profile.PersonaName))
                    {
                        result[steamId] = profile;
                    }
                }
                catch (JsonException)
                {
                    missingIds.Add(steamId);
                }
            }
        }

        var apiKey = configuration["Steam:WebApiKey"]?.Trim();
        if (missingIds.Count == 0 || string.IsNullOrWhiteSpace(apiKey))
        {
            return result;
        }

        try
        {
            var url = $"/ISteamUser/GetPlayerSummaries/v2/?key={Uri.EscapeDataString(apiKey)}&steamids={string.Join(",", missingIds)}";
            using var response = await httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Steam GetPlayerSummaries zwrocilo status {StatusCode}.", (int)response.StatusCode);
                return result;
            }

            var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var payload = await JsonSerializer.DeserializeAsync<SteamSummariesEnvelope>(stream, cancellationToken: cancellationToken);
            var players = payload?.Response?.Players ?? [];

            var foundSet = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in players)
            {
                if (string.IsNullOrWhiteSpace(p.SteamId) || string.IsNullOrWhiteSpace(p.PersonaName))
                {
                    continue;
                }

                var avatar = !string.IsNullOrWhiteSpace(p.AvatarFull)
                    ? p.AvatarFull
                    : (!string.IsNullOrWhiteSpace(p.AvatarMedium) ? p.AvatarMedium : (p.Avatar ?? string.Empty));

                var profile = new SteamPlayerProfile(p.SteamId, p.PersonaName.Trim(), avatar);
                result[p.SteamId] = profile;
                foundSet.Add(p.SteamId);
                await TryWriteCacheAsync(p.SteamId, JsonSerializer.Serialize(profile), CacheTtl);
            }

            foreach (var id in missingIds.Where(id => !foundSet.Contains(id)))
            {
                await TryWriteCacheAsync(id, NotFoundSentinel, NegativeCacheTtl);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Nie udalo sie pobrac profili ze Steam Web API.");
        }

        return result;
    }

    private async Task<string?> TryReadCacheAsync(string steamId)
    {
        if (redis is null || !redis.IsConnected)
        {
            return null;
        }

        try
        {
            var value = await redis.GetDatabase().StringGetAsync($"{CachePrefix}{steamId}");
            return value.HasValue ? value.ToString() : null;
        }
        catch
        {
            return null;
        }
    }

    private async Task TryWriteCacheAsync(string steamId, string payload, TimeSpan ttl)
    {
        if (redis is null || !redis.IsConnected)
        {
            return;
        }

        try
        {
            await redis.GetDatabase().StringSetAsync($"{CachePrefix}{steamId}", payload, ttl);
        }
        catch
        {
        }
    }

    private sealed class SteamSummariesEnvelope
    {
        [JsonPropertyName("response")]
        public SteamSummariesResponse? Response { get; set; }
    }

    private sealed class SteamSummariesResponse
    {
        [JsonPropertyName("players")]
        public List<SteamSummaryPlayer>? Players { get; set; }
    }

    private sealed class SteamSummaryPlayer
    {
        [JsonPropertyName("steamid")]
        public string? SteamId { get; set; }

        [JsonPropertyName("personaname")]
        public string? PersonaName { get; set; }

        [JsonPropertyName("avatar")]
        public string? Avatar { get; set; }

        [JsonPropertyName("avatarmedium")]
        public string? AvatarMedium { get; set; }

        [JsonPropertyName("avatarfull")]
        public string? AvatarFull { get; set; }
    }
}
