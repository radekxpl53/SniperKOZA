using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SniperKOZA.Modules.Matches.Services;

namespace SniperKOZA.Modules.Matches.Controllers;

[ApiController]
[Route("api/research")]
[Tags("Research")]
public sealed class ResearchController(ResearchProxyService researchService) : ControllerBase
{
    /// <summary>pobiera podsumowanie wynikow benchmarkow FCM vs K-Means, ANFIS vs MLP i regul TSK (z cache Redis)</summary>
    [HttpGet("summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken)
    {
        var result = await researchService.GetSummaryAsync(cancellationToken);
        if (!result.Success || result.JsonBody is null)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad pobierania danych badawczych", detail: result.Error);
        }

        var enriched = ResearchProxyService.BuildJsonWithCacheFlag(result.JsonBody, result.FromCache);
        return Content(enriched, "application/json");
    }

    /// <summary>uruchamia przeliczenie FCM oraz projekcji PCA 3D dla zadanych parametrow k i m (z cache Redis)</summary>
    [HttpPost("fcm-pca")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RunFcmPca(
        [FromBody] FuzzyFcmPcaRequest request,
        CancellationToken cancellationToken)
    {
        var result = await researchService.RunFcmPcaAsync(request, cancellationToken);
        if (!result.Success || result.JsonBody is null)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad przeliczenia FCM/PCA", detail: result.Error);
        }

        var enriched = ResearchProxyService.BuildJsonWithCacheFlag(result.JsonBody, result.FromCache);
        return Content(enriched, "application/json");
    }

    /// <summary>oblicza predykcje synergii 5-osobowego skladu modelem ANFIS (TSK) wraz z top 3 regulami XAI</summary>
    [HttpPost("synergy")]
    [ProducesResponseType(typeof(FuzzySynergyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<FuzzySynergyResponse>> PredictSynergy(
        [FromBody] FuzzySynergyRequest request,
        CancellationToken cancellationToken)
    {
        var result = await researchService.PredictSynergyAsync(request, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad predykcji synergii ANFIS", detail: result.Error);
        }

        return Ok(result.Data);
    }

    /// <summary>zwraca liste lokalnych plikow .dem dostepnych do analizy heatmapy 2D</summary>
    [HttpGet("sample-demos")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSampleDemos(CancellationToken cancellationToken)
    {
        var result = await researchService.GetSampleDemosAsync(cancellationToken);
        if (!result.Success || result.JsonBody is null)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad pobierania listy dem", detail: result.Error);
        }

        return Content(ResearchProxyService.BuildJsonWithCacheFlag(result.JsonBody, result.FromCache), "application/json");
    }

    /// <summary>pobiera pozycje zabojstw i smierci X/Y dla heatmapy 2D wybranego pliku .dem (z cache Redis)</summary>
    [HttpGet("sample-demos/{fileName}/heatmap")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetSampleDemoHeatmap(string fileName, CancellationToken cancellationToken)
    {
        var result = await researchService.GetSampleDemoHeatmapAsync(fileName, cancellationToken);
        if (!result.Success || result.JsonBody is null)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad pobierania heatmapy", detail: result.Error);
        }

        return Content(ResearchProxyService.BuildJsonWithCacheFlag(result.JsonBody, result.FromCache), "application/json");
    }

    /// <summary>pobiera uproszczony 2D replay pojedynczej rundy z pliku .dem (z cache Redis)</summary>
    [HttpGet("sample-demos/{fileName}/rounds/{roundNum:int}/replay")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetSampleDemoRoundReplay(string fileName, int roundNum, CancellationToken cancellationToken)
    {
        var result = await researchService.GetSampleDemoRoundReplayAsync(fileName, roundNum, cancellationToken);
        if (!result.Success || result.JsonBody is null)
        {
            return Problem(statusCode: result.StatusCode, title: "Blad pobierania replayu 2D", detail: result.Error);
        }

        return Content(ResearchProxyService.BuildJsonWithCacheFlag(result.JsonBody, result.FromCache), "application/json");
    }
}
