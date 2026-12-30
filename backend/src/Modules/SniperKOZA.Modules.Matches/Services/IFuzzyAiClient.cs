using System.Text.Json.Serialization;

namespace SniperKOZA.Modules.Matches.Services;

public sealed record FuzzyAiResult<T>(bool Success, int StatusCode, string? Error, T? Data);

public sealed record FuzzyProfileRequest(
    [property: JsonPropertyName("adr")] double Adr,
    [property: JsonPropertyName("kast")] double Kast,
    [property: JsonPropertyName("entrySuccess")] double EntrySuccess,
    [property: JsonPropertyName("utilityDamage")] double UtilityDamage,
    [property: JsonPropertyName("clutchWinrate")] double ClutchWinrate,
    [property: JsonPropertyName("flashAssists")] double FlashAssists,
    [property: JsonPropertyName("headshotPercent")] double HeadshotPercent,
    [property: JsonPropertyName("dominantWeaponCategory")] string DominantWeaponCategory);

public sealed record FuzzyProfileResponse(
    [property: JsonPropertyName("memberships")] Dictionary<string, double> Memberships,
    [property: JsonPropertyName("dominantRole")] string DominantRole,
    [property: JsonPropertyName("isFlex")] bool IsFlex,
    [property: JsonPropertyName("weaponStyle")] string WeaponStyle);

public sealed record FuzzySynergyRequest(
    [property: JsonPropertyName("adrAvg")] double AdrAvg,
    [property: JsonPropertyName("kastAvg")] double KastAvg,
    [property: JsonPropertyName("adrStd")] double AdrStd,
    [property: JsonPropertyName("assistsPerRound")] double AssistsPerRound);

public sealed record FuzzySynergyResponse(
    [property: JsonPropertyName("predictedRoundWinShare")] double PredictedRoundWinShare,
    [property: JsonPropertyName("topRules")] IReadOnlyList<string> TopRules,
    [property: JsonPropertyName("modelName")] string ModelName);

public sealed record FuzzyFcmPcaRequest(
    [property: JsonPropertyName("k")] int K,
    [property: JsonPropertyName("m")] double M,
    [property: JsonPropertyName("dataset")] string Dataset = "csds_clean+own",
    [property: JsonPropertyName("maxPoints")] int MaxPoints = 1000);

public interface IFuzzyAiClient
{
    Task<FuzzyAiResult<FuzzyProfileResponse>> ProfilePlayerAsync(
        FuzzyProfileRequest request,
        CancellationToken cancellationToken = default);

    Task<FuzzyAiResult<FuzzySynergyResponse>> PredictSynergyAsync(
        FuzzySynergyRequest request,
        CancellationToken cancellationToken = default);

    Task<FuzzyAiResult<string>> GetResearchSummaryJsonAsync(
        CancellationToken cancellationToken = default);

    Task<FuzzyAiResult<string>> RunFcmPcaJsonAsync(
        FuzzyFcmPcaRequest request,
        CancellationToken cancellationToken = default);

    Task<FuzzyAiResult<string>> GetSampleDemosJsonAsync(
        CancellationToken cancellationToken = default)
        => Task.FromResult(new FuzzyAiResult<string>(false, 501, "Not implemented", null));

    Task<FuzzyAiResult<string>> GetSampleDemoHeatmapJsonAsync(
        string fileName,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new FuzzyAiResult<string>(false, 501, "Not implemented", null));

    Task<FuzzyAiResult<string>> GetSampleDemoRoundReplayJsonAsync(
        string fileName,
        int roundNum,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new FuzzyAiResult<string>(false, 501, "Not implemented", null));
}
