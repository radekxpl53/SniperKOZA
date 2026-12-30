using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;
using SniperKOZA.Modules.Identity.Options;
using SniperKOZA.Modules.Identity.Persistence;
using SniperKOZA.Modules.Identity.Services;

namespace SniperKOZA.Modules.Identity.Tests;

public sealed class SteamOpenIdTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "SniperKOZA.Tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static IdentityService CreateIdentityService(out IdentityDbContext db)
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"steam-openid-{Guid.NewGuid():N}")
            .Options;
        db = new IdentityDbContext(options);
        var env = new TestHostEnvironment();

        var jwtOptions = Microsoft.Extensions.Options.Options.Create(new JwtOptions
        {
            Secret = "super-secret-test-key-with-more-than-32-chars!!",
            Issuer = "SniperKOZA",
            Audience = "SniperKOZA.Client",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        });
        var encOptions = Microsoft.Extensions.Options.Options.Create(new EncryptionOptions
        {
            AesKey = "test-aes-key-32-bytes-minimum-xx"
        });

        return new IdentityService(
            db,
            new PasswordHasherService(),
            new AesSecretProtector(encOptions, env),
            new TotpService(),
            new JwtTokenService(jwtOptions, env),
            new LoginRateLimiter());
    }

    [Fact]
    public void BuildLoginRedirectUrl_ProducesValidOpenIdParams_AndBlocksOpenRedirect()
    {
        var service = new SteamOpenIdService(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))), NullLogger<SteamOpenIdService>.Instance);

        var safe = service.SanitizeReturnPath("https://evil.example/phish", "http://localhost:5173");
        Assert.Equal("/matches", safe);

        var allowed = service.SanitizeReturnPath("http://localhost:5173/research?tab=1", "http://localhost:5173");
        Assert.Equal("/research?tab=1", allowed);

        var redirect = service.BuildLoginRedirectUrl("http://localhost:8080/api/identity/steam/callback", "abc123", "/matches");
        Assert.StartsWith("https://steamcommunity.com/openid/login?", redirect);
        Assert.Contains("openid.mode=checkid_setup", redirect);
        Assert.Contains("state%3Dabc123", redirect);
    }

    [Fact]
    public async Task VerifyCallbackAsync_AcceptsValidSignature_AndRejectsForgedResponse()
    {
        const string steamId = "76561198303885566";
        var validClient = new HttpClient(new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("ns:http://specs.openid.net/auth/2.0\nis_valid:true\n", Encoding.UTF8)
            }));
        var validService = new SteamOpenIdService(validClient, NullLogger<SteamOpenIdService>.Instance);

        var goodParams = new Dictionary<string, string>
        {
            ["openid.mode"] = "id_res",
            ["openid.claimed_id"] = $"https://steamcommunity.com/openid/id/{steamId}",
            ["openid.sig"] = "fake-sig"
        };
        Assert.Equal(steamId, await validService.VerifyCallbackAsync(goodParams));

        var forgedClient = new HttpClient(new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("ns:http://specs.openid.net/auth/2.0\nis_valid:false\n", Encoding.UTF8)
            }));
        var forgedService = new SteamOpenIdService(forgedClient, NullLogger<SteamOpenIdService>.Instance);
        Assert.Null(await forgedService.VerifyCallbackAsync(goodParams));

        var badClaim = new Dictionary<string, string>
        {
            ["openid.mode"] = "id_res",
            ["openid.claimed_id"] = "https://attacker.com/openid/id/76561198303885566"
        };
        Assert.Null(await validService.VerifyCallbackAsync(badClaim));
    }

    [Fact]
    public async Task LoginOrRegisterWithSteamAsync_CreatesSteamOnlyUser_AndReusesExistingAccount()
    {
        const string steamId = "76561198303885566";
        var service = CreateIdentityService(out var db);
        await using var _ = db;

        var first = await service.LoginOrRegisterWithSteamAsync(steamId);
        Assert.True(first.Success);
        Assert.NotNull(first.RefreshToken);
        Assert.NotNull(first.Data?.AccessToken);
        Assert.Equal(steamId, first.Data!.User!.SteamId64);
        Assert.True(first.Data.User.SteamLinked);

        var linkStatus = await service.GetSteamLinkAsync(first.Data.User.Id);
        Assert.True(linkStatus.Success);
        Assert.False(linkStatus.Data!.HasAuthCode);

        var second = await service.LoginOrRegisterWithSteamAsync(steamId);
        Assert.True(second.Success);
        Assert.Equal(first.Data.User.Id, second.Data!.User!.Id);

        var userEntity = await db.Users.FirstAsync(u => u.Id == first.Data.User.Id);
        userEntity.IsActive = false;
        await db.SaveChangesAsync();

        var blocked = await service.LoginOrRegisterWithSteamAsync(steamId);
        Assert.False(blocked.Success);
        Assert.Equal(403, blocked.StatusCode);
    }
}
