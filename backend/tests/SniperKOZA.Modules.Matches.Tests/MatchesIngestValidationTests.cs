using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SniperKOZA.Modules.Matches.Options;
using SniperKOZA.Modules.Matches.Persistence;
using SniperKOZA.Modules.Matches.Services;
using SniperKOZA.Shared.Contracts.Identity;
using Xunit;

namespace SniperKOZA.Modules.Matches.Tests;

public sealed class MatchesIngestValidationTests
{
    [Theory]
    [InlineData("76561198000000001", true)]
    [InlineData("76561199123456789", true)]
    [InlineData("7656119800000001", false)]
    [InlineData("12345678901234567", false)]
    [InlineData("7656119800000000a", false)]
    [InlineData("", false)]
    public void IsValidSteamId64_ValidatesFormat(string input, bool expected)
    {
        Assert.Equal(expected, MatchesIngestService.IsValidSteamId64(input));
    }

    [Theory]
    [InlineData("premier_mirage.dem", ".dem")]
    [InlineData("premier_mirage.DEM.BZ2", ".dem.bz2")]
    [InlineData("../../evil.exe", null)]
    [InlineData("archive.zip", null)]
    [InlineData("", null)]
    public void ExtractAllowedDemoExtension_AllowsOnlyDemFormats(string fileName, string? expected)
    {
        Assert.Equal(expected, MatchesIngestService.ExtractAllowedDemoExtension(fileName));
    }

    [Fact]
    public async Task QueueManualUploadAsync_RejectsEmptyFile_With422()
    {
        var dbOptions = new DbContextOptionsBuilder<MatchesDbContext>()
            .UseNpgsql("Host=localhost;Database=unused")
            .Options;

        await using var db = new MatchesDbContext(dbOptions);
        var service = new MatchesIngestService(
            db,
            new StubSteamLinkReader(),
            new StubQueuePublisher(),
            Microsoft.Extensions.Options.Options.Create(new IngestOptions { MaxDemoSizeMb = 350 }));

        await using var emptyStream = new MemoryStream(Encoding.UTF8.GetBytes(string.Empty));
        var result = await service.QueueManualUploadAsync(
            Guid.NewGuid(),
            "76561198000000001",
            emptyStream,
            "match.dem",
            0);

        Assert.False(result.Success);
        Assert.Equal(422, result.StatusCode);
    }

    private sealed class StubSteamLinkReader : ISteamLinkReader
    {
        public Task<SteamLinkCredentialsDto?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<SteamLinkCredentialsDto?>(null);

        public Task<Guid?> FindUserIdBySteamIdAsync(string steamId64, CancellationToken cancellationToken = default)
            => Task.FromResult<Guid?>(null);
    }

    private sealed class StubQueuePublisher : IIngestQueuePublisher
    {
        public Task<bool> PublishGcResolveAsync(GcResolveQueueMessage message, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<bool> PublishDemoParseAsync(DemoParseQueueMessage message, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
    }
}
