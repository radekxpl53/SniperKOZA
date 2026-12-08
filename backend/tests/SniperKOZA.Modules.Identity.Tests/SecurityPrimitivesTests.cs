using System.Security.Cryptography;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SniperKOZA.Modules.Identity.Options;
using SniperKOZA.Modules.Identity.Services;
using Xunit;

namespace SniperKOZA.Modules.Identity.Tests;

public sealed class SecurityPrimitivesTests
{
    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "SniperKOZA.Tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Fact]
    public void PasswordHasher_HashesAndVerifiesCorrectly()
    {
        var hasher = new PasswordHasherService();
        var hash = hasher.HashPassword("Sniper123!");

        Assert.True(hasher.VerifyPassword("Sniper123!", hash));
        Assert.False(hasher.VerifyPassword("WrongPass1!", hash));
    }

    [Fact]
    public void AesSecretProtector_RoundTripsAndRejectsTamperedPayload()
    {
        var protector = new AesSecretProtector(
            Microsoft.Extensions.Options.Options.Create(new EncryptionOptions { AesKey = "test-aes-key-32-chars" }),
            new TestHostEnvironment());

        var encrypted = protector.Protect("AUTH-CODE-12345");
        Assert.NotEqual("AUTH-CODE-12345", encrypted);
        Assert.Equal("AUTH-CODE-12345", protector.Unprotect(encrypted));

        var tampered = encrypted[..^2] + (encrypted.EndsWith("AA", StringComparison.Ordinal) ? "BB" : "AA");
        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(tampered));
    }

    [Fact]
    public void TotpService_GeneratesAndVerifiesCodesWithWindow()
    {
        var totp = new TotpService();
        var secret = totp.GenerateSecret();
        var now = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

        var code = totp.ComputeCode(secret, now);
        Assert.Equal(6, code.Length);
        Assert.True(totp.VerifyCode(secret, code, now));
        Assert.True(totp.VerifyCode(secret, code, now.AddSeconds(25)));
        Assert.False(totp.VerifyCode(secret, "000000", now.AddMinutes(10)));
    }

    [Fact]
    public void LoginRateLimiter_BlocksAfterFiveFailuresAndResets()
    {
        var limiter = new LoginRateLimiter();
        var now = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
        const string key = "user@test.local|127.0.0.1";

        for (var i = 0; i < 5; i++)
        {
            Assert.False(limiter.IsBlocked(key, now));
            limiter.RecordFailure(key, now.AddSeconds(i));
        }

        Assert.True(limiter.IsBlocked(key, now.AddSeconds(10)));
        limiter.Reset(key);
        Assert.False(limiter.IsBlocked(key, now.AddSeconds(11)));
    }
}
