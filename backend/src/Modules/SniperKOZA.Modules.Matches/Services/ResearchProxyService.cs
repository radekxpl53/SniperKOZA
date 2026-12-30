using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace SniperKOZA.Modules.Matches.Services;

public sealed record CachedResearchResult(bool Success, int StatusCode, bool FromCache, string? Error, string? JsonBody);

public sealed class ResearchProxyService(
    IFuzzyAiClient fuzzyAiClient,
    ILogger<ResearchProxyService> logger,
    IConnectionMultiplexer? redis = null)
{
    private static readonly TimeSpan SummaryTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan FcmPcaTtl = TimeSpan.FromMinutes(15);

    public async Task<CachedResearchResult> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        const string cacheKey = "cache:research:summary:v1";
        var cached = await TryReadCacheAsync(cacheKey);
        if (cached is not null)
        {
            return new CachedResearchResult(true, 200, true, null, cached);
        }

        var response = await fuzzyAiClient.GetResearchSummaryJsonAsync(cancellationToken);
        if (!response.Success || response.Data is null)
        {
            return new CachedResearchResult(false, response.StatusCode, false, response.Error, null);
        }

        await TryWriteCacheAsync(cacheKey, response.Data, SummaryTtl);
        return new CachedResearchResult(true, 200, false, null, response.Data);
    }

    public async Task<CachedResearchResult> RunFcmPcaAsync(
        FuzzyFcmPcaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.K < 2 || request.K > 10)
        {
            return new CachedResearchResult(false, 422, false, "Parametr k musi miescic sie w przedziale 2..10.", null);
        }

        if (request.M <= 1.0 || request.M > 1.70)
        {
            return new CachedResearchResult(false, 422, false, "Parametr m musi miescic sie w przedziale (1.0, 1.70] (powyzej 1.75 nastepuje kolaps centroidow).", null);
        }

        var safeMaxPoints = Math.Clamp(request.MaxPoints, 100, 2000);
        var normalizedDataset = string.IsNullOrWhiteSpace(request.Dataset) ? "csds_clean+own" : request.Dataset.Trim().ToLowerInvariant();
        var cacheKey = $"cache:fcm_pca:{normalizedDataset}:k{request.K}:m{request.M:F2}:n{safeMaxPoints}";

        var cached = await TryReadCacheAsync(cacheKey);
        if (cached is not null)
        {
            return new CachedResearchResult(true, 200, true, null, cached);
        }

        var normalizedRequest = request with { Dataset = normalizedDataset, MaxPoints = safeMaxPoints };
        var response = await fuzzyAiClient.RunFcmPcaJsonAsync(normalizedRequest, cancellationToken);
        if (!response.Success || response.Data is null)
        {
            return new CachedResearchResult(false, response.StatusCode, false, response.Error, null);
        }

        await TryWriteCacheAsync(cacheKey, response.Data, FcmPcaTtl);
        return new CachedResearchResult(true, 200, false, null, response.Data);
    }

    public async Task<FuzzyAiResult<FuzzySynergyResponse>> PredictSynergyAsync(
        FuzzySynergyRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.AdrAvg < 0 || request.AdrStd < 0 || request.AssistsPerRound < 0)
        {
            return new FuzzyAiResult<FuzzySynergyResponse>(false, 422, "Wartosci adrAvg, adrStd i assistsPerRound nie moga byc ujemne.", null);
        }

        if (request.KastAvg < 0 || request.KastAvg > 100)
        {
            return new FuzzyAiResult<FuzzySynergyResponse>(false, 422, "Wartosc kastAvg musi miescic sie w przedziale 0..100.", null);
        }

        if (request.AssistsPerRound > 5.0)
        {
            return new FuzzyAiResult<FuzzySynergyResponse>(false, 422, "Wartosc assistsPerRound musi miescic sie w przedziale 0..5.", null);
        }

        return await fuzzyAiClient.PredictSynergyAsync(request, cancellationToken);
    }

    public async Task<CachedResearchResult> GetSampleDemosAsync(CancellationToken cancellationToken = default)
    {
        const string cacheKey = "cache:research:sample_demos:v1";
        var cached = await TryReadCacheAsync(cacheKey);
        if (cached is not null)
        {
            return new CachedResearchResult(true, 200, true, null, cached);
        }

        var response = await fuzzyAiClient.GetSampleDemosJsonAsync(cancellationToken);
        if (!response.Success || response.Data is null)
        {
            return new CachedResearchResult(false, response.StatusCode, false, response.Error, null);
        }

        await TryWriteCacheAsync(cacheKey, response.Data, SummaryTtl);
        return new CachedResearchResult(true, 200, false, null, response.Data);
    }

    public async Task<CachedResearchResult> GetSampleDemoHeatmapAsync(
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var safeName = Path.GetFileName(fileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(safeName) || safeName != fileName || !safeName.EndsWith(".dem", StringComparison.OrdinalIgnoreCase))
        {
            return new CachedResearchResult(false, 422, false, "Nieprawidlowa nazwa pliku demo.", null);
        }

        var cacheKey = $"cache:research:heatmap:v3:{safeName}";
        var cached = await TryReadCacheAsync(cacheKey);
        if (cached is not null)
        {
            return new CachedResearchResult(true, 200, true, null, cached);
        }

        var response = await fuzzyAiClient.GetSampleDemoHeatmapJsonAsync(safeName, cancellationToken);
        if (!response.Success || response.Data is null)
        {
            return new CachedResearchResult(false, response.StatusCode, false, response.Error, null);
        }

        await TryWriteCacheAsync(cacheKey, response.Data, TimeSpan.FromMinutes(30));
        return new CachedResearchResult(true, 200, false, null, response.Data);
    }

    public async Task<CachedResearchResult> GetSampleDemoRoundReplayAsync(
        string fileName,
        int roundNum,
        CancellationToken cancellationToken = default)
    {
        var safeName = Path.GetFileName(fileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(safeName) || safeName != fileName || !safeName.EndsWith(".dem", StringComparison.OrdinalIgnoreCase))
        {
            return new CachedResearchResult(false, 422, false, "Nieprawidlowa nazwa pliku demo.", null);
        }

        if (roundNum < 1 || roundNum > 60)
        {
            return new CachedResearchResult(false, 422, false, "Numer rundy musi miescic sie w zakresie 1..60.", null);
        }

        var cacheKey = $"cache:research:replay:v1:{safeName}:r{roundNum}";
        var cached = await TryReadCacheAsync(cacheKey);
        if (cached is not null)
        {
            return new CachedResearchResult(true, 200, true, null, cached);
        }

        var response = await fuzzyAiClient.GetSampleDemoRoundReplayJsonAsync(safeName, roundNum, cancellationToken);
        if (!response.Success || response.Data is null)
        {
            return new CachedResearchResult(false, response.StatusCode, false, response.Error, null);
        }

        await TryWriteCacheAsync(cacheKey, response.Data, TimeSpan.FromMinutes(30));
        return new CachedResearchResult(true, 200, false, null, response.Data);
    }

    public static string BuildJsonWithCacheFlag(string rawJson, bool fromCache)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return rawJson;
            }

            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartObject();
                writer.WriteBoolean("fromCache", fromCache);
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (!string.Equals(prop.Name, "fromCache", StringComparison.OrdinalIgnoreCase))
                    {
                        prop.WriteTo(writer);
                    }
                }
                writer.WriteEndObject();
            }

            return System.Text.Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (JsonException)
        {
            return rawJson;
        }
    }

    private async Task<string?> TryReadCacheAsync(string key)
    {
        if (redis is null || !redis.IsConnected)
        {
            return null;
        }

        try
        {
            var value = await redis.GetDatabase().StringGetAsync(key);
            return value.HasValue ? value.ToString() : null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Nie udalo sie odczytac cache Redis dla klucza {Key}.", key);
            return null;
        }
    }

    private async Task TryWriteCacheAsync(string key, string json, TimeSpan ttl)
    {
        if (redis is null || !redis.IsConnected)
        {
            return;
        }

        try
        {
            await redis.GetDatabase().StringSetAsync(key, json, ttl);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Nie udalo sie zapisac cache Redis dla klucza {Key}.", key);
        }
    }
}
