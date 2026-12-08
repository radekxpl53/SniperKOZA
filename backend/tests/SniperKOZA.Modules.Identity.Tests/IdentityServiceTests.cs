using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SniperKOZA.Modules.Identity.Contracts;
using SniperKOZA.Modules.Identity.Options;
using SniperKOZA.Modules.Identity.Persistence;
using SniperKOZA.Modules.Identity.Services;
using Xunit;

namespace SniperKOZA.Modules.Identity.Tests;

public sealed class IdentityServiceTests
{
    private sealed class TestHostEnvironment(string rootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "SniperKOZA.Tests";
        public string ContentRootPath { get; set; } = rootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static (IdentityService Service, IdentityDbContext Db, TotpService Totp, AesSecretProtector Aes) CreateSut()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"identity-test-{Guid.NewGuid():N}")
            .Options;

        var db = new IdentityDbContext(dbOptions);
        var env = new TestHostEnvironment(Path.GetTempPath());
        var hasher = new PasswordHasherService();
        var aes = new AesSecretProtector(
            Microsoft.Extensions.Options.Options.Create(new EncryptionOptions { AesKey = "unit-test-aes-key" }),
            env);
        var totp = new TotpService();
        var jwt = new JwtTokenService(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions { Secret = "unit-test-jwt-secret-key" }),
            env);
        var limiter = new LoginRateLimiter();

        var service = new IdentityService(db, hasher, aes, totp, jwt, limiter);
        return (service, db, totp, aes);
    }

    [Fact]
    public async Task Register_RejectsAdminRoleAndDuplicateEmail()
    {
        var (service, _, _, _) = CreateSut();

        var adminAttempt = await service.RegisterAsync(new RegisterRequest("admin@test.local", "Sniper123!", "Admin"));
        Assert.False(adminAttempt.Success);
        Assert.Equal(422, adminAttempt.StatusCode);

        var ok = await service.RegisterAsync(new RegisterRequest("gracz@test.local", "Sniper123!", "Player"));
        Assert.True(ok.Success);
        Assert.Equal(201, ok.StatusCode);
        Assert.NotNull(ok.Data?.AccessToken);

        var duplicate = await service.RegisterAsync(new RegisterRequest("GRACZ@test.local", "Sniper123!", "Player"));
        Assert.False(duplicate.Success);
        Assert.Equal(409, duplicate.StatusCode);
    }

    [Fact]
    public async Task TotpFourStepFlow_RequiresVerificationBeforeEnablingAndDuringLogin()
    {
        var (service, _, totp, _) = CreateSut();
        var reg = await service.RegisterAsync(new RegisterRequest("totp@test.local", "Sniper123!"));
        var userId = reg.Data!.User!.Id;

        var setup = await service.SetupTotpAsync(userId);
        Assert.True(setup.Success);
        Assert.Contains("otpauth://totp/", setup.Data!.OtpAuthUri);

        // przed potwierdzeniem kodem TOTP pozostaje wyłączone
        var badConfirm = await service.ConfirmTotpAsync(userId, "000000");
        Assert.False(badConfirm.Success);

        var profileBefore = await service.GetProfileAsync(userId);
        Assert.False(profileBefore.Data!.TotpEnabled);

        var validCode = totp.ComputeCode(setup.Data.Secret, DateTime.UtcNow);
        var confirmed = await service.ConfirmTotpAsync(userId, validCode);
        Assert.True(confirmed.Success);
        Assert.True(confirmed.Data!.TotpEnabled);

        var step1 = await service.LoginAsync(new LoginRequest("totp@test.local", "Sniper123!"), "127.0.0.1");
        Assert.True(step1.Success);
        Assert.True(step1.Data!.RequiresTotp);
        Assert.Null(step1.Data.AccessToken);
        Assert.NotNull(step1.Data.ChallengeToken);

        var step2 = await service.LoginTotpAsync(
            new LoginTotpRequest(step1.Data.ChallengeToken!, totp.ComputeCode(setup.Data.Secret, DateTime.UtcNow)),
            "127.0.0.1");

        Assert.True(step2.Success);
        Assert.False(step2.Data!.RequiresTotp);
        Assert.NotNull(step2.Data.AccessToken);
    }

    [Fact]
    public async Task RefreshToken_RotatesAndRevokesOnReuse()
    {
        var (service, db, _, _) = CreateSut();
        var reg = await service.RegisterAsync(new RegisterRequest("refresh@test.local", "Sniper123!"));
        var firstRefresh = reg.RefreshToken!;

        var rotated = await service.RefreshAsync(firstRefresh);
        Assert.True(rotated.Success);
        Assert.NotNull(rotated.RefreshToken);
        Assert.NotEqual(firstRefresh, rotated.RefreshToken);

        // ponowne użycie starego tokenu powinno unieważnić wszystkie tokeny użytkownika
        var reuse = await service.RefreshAsync(firstRefresh);
        Assert.False(reuse.Success);
        Assert.Equal(401, reuse.StatusCode);

        var secondRefreshAfterReuse = await service.RefreshAsync(rotated.RefreshToken);
        Assert.False(secondRefreshAfterReuse.Success);
        Assert.All(db.RefreshTokens, t => Assert.NotNull(t.RevokedAtUtc));
    }

    [Fact]
    public async Task PasswordReset_WorksOnceAndInvalidatesSessions()
    {
        var (service, db, _, _) = CreateSut();
        await service.RegisterAsync(new RegisterRequest("reset@test.local", "Sniper123!"));

        var resetReq = await service.RequestPasswordResetAsync(new PasswordResetRequestDto("reset@test.local"), isDevelopment: true);
        var token = resetReq.Data!.DevResetToken!;

        var confirm = await service.ConfirmPasswordResetAsync(new PasswordResetConfirmRequest(token, "NoweHaslo99!"));
        Assert.True(confirm.Success);

        // ponowne użycie tego samego tokenu resetu musi być odrzucone
        var secondConfirm = await service.ConfirmPasswordResetAsync(new PasswordResetConfirmRequest(token, "InneHaslo99!"));
        Assert.False(secondConfirm.Success);

        var oldLogin = await service.LoginAsync(new LoginRequest("reset@test.local", "Sniper123!"), "127.0.0.1");
        Assert.False(oldLogin.Success);

        var newLogin = await service.LoginAsync(new LoginRequest("reset@test.local", "NoweHaslo99!"), "127.0.0.1");
        Assert.True(newLogin.Success);
        Assert.Contains(db.RefreshTokens, t => t.RevokedAtUtc != null);
    }

    [Fact]
    public async Task SteamLink_EncryptsAuthCodeAndMasksResponse()
    {
        var (service, db, _, aes) = CreateSut();
        var reg = await service.RegisterAsync(new RegisterRequest("steam@test.local", "Sniper123!"));
        var userId = reg.Data!.User!.Id;

        var saved = await service.UpsertSteamLinkAsync(
            userId,
            new UpsertSteamLinkRequest("76561198012345678", "AAAA-BBBB-CCCC", "CSGO-11111-22222-33333-44444-55555"));

        Assert.True(saved.Success);
        Assert.Equal("76561198012345678", saved.Data!.SteamId64);
        Assert.True(saved.Data.HasAuthCode);
        Assert.DoesNotContain("AAAA-BBBB-CCCC", saved.Data.MaskedAuthCode ?? string.Empty);

        var entity = await db.SteamLinks.FirstAsync(s => s.UserId == userId);
        Assert.NotEqual("AAAA-BBBB-CCCC", entity.AuthCodeEnc);
        Assert.Equal("AAAA-BBBB-CCCC", aes.Unprotect(entity.AuthCodeEnc));
    }

    [Fact]
    public async Task AvatarStorage_ValidatesPngSignatureAndBlocksPathTraversal()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"sk-avatar-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            var (service, db, _, _) = CreateSut();
            var reg = await service.RegisterAsync(new RegisterRequest("avatar@test.local", "Sniper123!"));
            var userId = reg.Data!.User!.Id;

            var storage = new AvatarStorageService(
                db,
                Microsoft.Extensions.Options.Options.Create(new MediaOptions { AvatarStoragePath = "avatars" }),
                new TestHostEnvironment(tempRoot));

            var fakeBytes = new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00 };
            var fakeFile = new FormFile(new MemoryStream(fakeBytes), 0, fakeBytes.Length, "file", "fake.png");
            var rejected = await storage.SaveAvatarAsync(userId, fakeFile);
            Assert.False(rejected.Success);
            Assert.Equal(422, rejected.StatusCode);

            var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00 };
            var pngFile = new FormFile(new MemoryStream(pngHeader), 0, pngHeader.Length, "file", "avatar.png");
            var uploaded = await storage.SaveAvatarAsync(userId, pngFile);
            Assert.True(uploaded.Success);
            Assert.StartsWith("/api/identity/avatars/", uploaded.AvatarUrl);

            var fileName = Path.GetFileName(uploaded.AvatarUrl!);
            var opened = storage.OpenAvatar(fileName);
            Assert.True(opened.Found);
            opened.Stream?.Dispose();

            var traversal = storage.OpenAvatar("../appsettings.json");
            Assert.False(traversal.Found);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}
