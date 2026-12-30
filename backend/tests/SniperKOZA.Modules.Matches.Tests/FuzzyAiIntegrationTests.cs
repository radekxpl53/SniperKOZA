using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SniperKOZA.Modules.Matches.Services;
using SniperKOZA.Shared.Contracts.Fuzzy;
using Xunit;

namespace SniperKOZA.Modules.Matches.Tests;

public sealed class FuzzyAiIntegrationTests
{
    [Fact]
    public void FcmRoleMapper_MapsAll8ModelRolesToCanonicalLfgKeys()
    {
        var raw = new Dictionary<string, double>
        {
            [FcmRoleMapper.StarCarryHardEntry] = 0.40,
            [FcmRoleMapper.OpeningSpaceCreator] = 0.25,
            [FcmRoleMapper.FlashSupport] = 0.15,
            [FcmRoleMapper.UtilitySpecialist] = 0.10,
            [FcmRoleMapper.PassiveAnchorTrader] = 0.05,
            [FcmRoleMapper.ClutchCloser] = 0.05,
            [FcmRoleMapper.AimOnlyEcoPistol] = 0.0,
            [FcmRoleMapper.LowImpactStruggling] = 0.0
        };

        var canonical = FcmRoleMapper.ToCanonicalMemberships(raw, "AWP");

        Assert.Equal(0.65, canonical["Entry"]);
        Assert.Equal(0.25, canonical["Support"]);
        Assert.Equal(0.10, canonical["Anchor"]);
        Assert.Equal(0.85, canonical["AWPer"]);
        Assert.True(canonical["Flex"] > 0.0);
    }

    [Fact]
    public void FcmRoleMapper_PreservesCanonicalDictionary()
    {
        var alreadyCanonical = new Dictionary<string, double>
        {
            ["Entry"] = 0.8,
            ["Support"] = 0.2
        };

        var mapped = FcmRoleMapper.ToCanonicalMemberships(alreadyCanonical, "Rifle");

        Assert.Equal(0.8, mapped["Entry"]);
        Assert.Equal(0.2, mapped["Support"]);
        Assert.False(mapped.ContainsKey("AWPer"));
    }

    [Fact]
    public async Task FuzzyAiClient_ReturnsProfileOnSuccess()
    {
        const string json = """
        {
          "memberships": { "Star Carry / Hard Entry": 0.998, "Opening / Space-Creator": 0.002 },
          "dominantRole": "Star Carry / Hard Entry",
          "isFlex": false,
          "weaponStyle": "Rifler"
        }
        """;

        var http = new HttpClient(new StubHandler(HttpStatusCode.OK, json))
        {
            BaseAddress = new Uri("http://fuzzy-ai.test")
        };
        var client = new FuzzyAiClient(http, NullLogger<FuzzyAiClient>.Instance);

        var result = await client.ProfilePlayerAsync(
            new FuzzyProfileRequest(96, 79, 68, 4.2, 12, 0.02, 48, "Rifle"));

        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal("Star Carry / Hard Entry", result.Data!.DominantRole);
        Assert.Equal("Rifler", result.Data.WeaponStyle);
    }

    [Fact]
    public async Task FuzzyAiClient_Returns503WhenServiceUnavailable()
    {
        var http = new HttpClient(new ThrowingHandler())
        {
            BaseAddress = new Uri("http://fuzzy-ai.test")
        };
        var client = new FuzzyAiClient(http, NullLogger<FuzzyAiClient>.Instance);

        var result = await client.PredictSynergyAsync(new FuzzySynergyRequest(80, 72, 15, 0.22));

        Assert.False(result.Success);
        Assert.Equal(503, result.StatusCode);
    }

    [Fact]
    public async Task ResearchProxyService_RejectsInvalidKAndMWith422()
    {
        var proxy = new ResearchProxyService(new DummyFuzzyClient(), NullLogger<ResearchProxyService>.Instance);

        var badK = await proxy.RunFcmPcaAsync(new FuzzyFcmPcaRequest(1, 1.25));
        var badM = await proxy.RunFcmPcaAsync(new FuzzyFcmPcaRequest(4, 1.95));

        Assert.False(badK.Success);
        Assert.Equal(422, badK.StatusCode);
        Assert.False(badM.Success);
        Assert.Equal(422, badM.StatusCode);
    }

    [Fact]
    public void BuildJsonWithCacheFlag_PrependsFlagWithoutBreakingJson()
    {
        var output = ResearchProxyService.BuildJsonWithCacheFlag("{\"k\":8,\"xb\":1.16}", true);

        Assert.Contains("\"fromCache\":true", output);
        Assert.Contains("\"k\":8", output);
        Assert.Contains("\"xb\":1.16", output);
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            return Task.FromResult(response);
        }
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("Connection refused");
    }

    private sealed class DummyFuzzyClient : IFuzzyAiClient
    {
        public Task<FuzzyAiResult<FuzzyProfileResponse>> ProfilePlayerAsync(FuzzyProfileRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new FuzzyAiResult<FuzzyProfileResponse>(false, 503, "offline", null));

        public Task<FuzzyAiResult<FuzzySynergyResponse>> PredictSynergyAsync(FuzzySynergyRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new FuzzyAiResult<FuzzySynergyResponse>(false, 503, "offline", null));

        public Task<FuzzyAiResult<string>> GetResearchSummaryJsonAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new FuzzyAiResult<string>(false, 503, "offline", null));

        public Task<FuzzyAiResult<string>> RunFcmPcaJsonAsync(FuzzyFcmPcaRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new FuzzyAiResult<string>(false, 503, "offline", null));
    }
}
