using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace SniperKOZA.Modules.Matches.Services;

public sealed class FuzzyAiClient(
    HttpClient httpClient,
    ILogger<FuzzyAiClient> logger) : IFuzzyAiClient
{
    public async Task<FuzzyAiResult<FuzzyProfileResponse>> ProfilePlayerAsync(
        FuzzyProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync("/api/fuzzy/profile", request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new FuzzyAiResult<FuzzyProfileResponse>(false, (int)response.StatusCode, body, null);
            }

            var payload = await response.Content.ReadFromJsonAsync<FuzzyProfileResponse>(cancellationToken: cancellationToken);
            return payload is null
                ? new FuzzyAiResult<FuzzyProfileResponse>(false, 502, "Pusta odpowiedz z serwisu fuzzy-ai.", null)
                : new FuzzyAiResult<FuzzyProfileResponse>(true, (int)response.StatusCode, null, payload);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Nie udalo sie polaczyc z fuzzy-ai (/api/fuzzy/profile).");
            return new FuzzyAiResult<FuzzyProfileResponse>(false, 503, "Serwis fuzzy-ai jest chwilowo niedostepny.", null);
        }
    }

    public async Task<FuzzyAiResult<FuzzySynergyResponse>> PredictSynergyAsync(
        FuzzySynergyRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync("/api/fuzzy/synergy", request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new FuzzyAiResult<FuzzySynergyResponse>(false, (int)response.StatusCode, body, null);
            }

            var payload = await response.Content.ReadFromJsonAsync<FuzzySynergyResponse>(cancellationToken: cancellationToken);
            return payload is null
                ? new FuzzyAiResult<FuzzySynergyResponse>(false, 502, "Pusta odpowiedz z serwisu fuzzy-ai.", null)
                : new FuzzyAiResult<FuzzySynergyResponse>(true, (int)response.StatusCode, null, payload);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Nie udalo sie polaczyc z fuzzy-ai (/api/fuzzy/synergy).");
            return new FuzzyAiResult<FuzzySynergyResponse>(false, 503, "Serwis fuzzy-ai jest chwilowo niedostepny.", null);
        }
    }

    public async Task<FuzzyAiResult<string>> GetResearchSummaryJsonAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.GetAsync("/api/fuzzy/research/summary", cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new FuzzyAiResult<string>(false, (int)response.StatusCode, body, null);
            }

            return new FuzzyAiResult<string>(true, (int)response.StatusCode, null, body);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Nie udalo sie pobrac podsumowania badan z fuzzy-ai.");
            return new FuzzyAiResult<string>(false, 503, "Serwis fuzzy-ai jest chwilowo niedostepny.", null);
        }
    }

    public async Task<FuzzyAiResult<string>> RunFcmPcaJsonAsync(
        FuzzyFcmPcaRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync("/api/fuzzy/research/fcm-pca", request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new FuzzyAiResult<string>(false, (int)response.StatusCode, body, null);
            }

            return new FuzzyAiResult<string>(true, (int)response.StatusCode, null, body);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Nie udalo sie uruchomic przeliczenia FCM+PCA w fuzzy-ai.");
            return new FuzzyAiResult<string>(false, 503, "Serwis fuzzy-ai jest chwilowo niedostepny.", null);
        }
    }

    public async Task<FuzzyAiResult<string>> GetSampleDemosJsonAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.GetAsync("/api/parser/sample-demos", cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return response.IsSuccessStatusCode
                ? new FuzzyAiResult<string>(true, (int)response.StatusCode, null, body)
                : new FuzzyAiResult<string>(false, (int)response.StatusCode, body, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Nie udalo sie pobrac listy lokalnych plikow demo z fuzzy-ai.");
            return new FuzzyAiResult<string>(false, 503, "Serwis fuzzy-ai jest chwilowo niedostepny.", null);
        }
    }

    public async Task<FuzzyAiResult<string>> GetSampleDemoHeatmapJsonAsync(
        string fileName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.GetAsync(
                $"/api/parser/sample-demos/{Uri.EscapeDataString(fileName)}/heatmap",
                cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return response.IsSuccessStatusCode
                ? new FuzzyAiResult<string>(true, (int)response.StatusCode, null, body)
                : new FuzzyAiResult<string>(false, (int)response.StatusCode, body, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Nie udalo sie pobrac heatmapy z fuzzy-ai.");
            return new FuzzyAiResult<string>(false, 503, "Serwis fuzzy-ai jest chwilowo niedostepny.", null);
        }
    }

    public async Task<FuzzyAiResult<string>> GetSampleDemoRoundReplayJsonAsync(
        string fileName,
        int roundNum,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.GetAsync(
                $"/api/parser/sample-demos/{Uri.EscapeDataString(fileName)}/rounds/{roundNum}/replay",
                cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return response.IsSuccessStatusCode
                ? new FuzzyAiResult<string>(true, (int)response.StatusCode, null, body)
                : new FuzzyAiResult<string>(false, (int)response.StatusCode, body, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Nie udalo sie pobrac replayu 2D z fuzzy-ai.");
            return new FuzzyAiResult<string>(false, 503, "Serwis fuzzy-ai jest chwilowo niedostepny.", null);
        }
    }
}
