using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SniperKOZA.Modules.Squads.Contracts;
using SniperKOZA.Modules.Squads.Options;
using SniperKOZA.Modules.Squads.Persistence;
using SniperKOZA.Modules.Squads.Services;
using Xunit;

namespace SniperKOZA.Modules.Squads.Tests;

public sealed class SquadsServiceTests
{
    private sealed class TestHostEnvironment(string rootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "SniperKOZA.Tests";
        public string ContentRootPath { get; set; } = rootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static (SquadsService Service, SquadLogoStorageService Logos, SquadsDbContext Db) CreateSut(string? rootPath = null)
    {
        var options = new DbContextOptionsBuilder<SquadsDbContext>()
            .UseInMemoryDatabase($"squads-test-{Guid.NewGuid():N}")
            .Options;

        var db = new SquadsDbContext(options);
        var logos = new SquadLogoStorageService(
            db,
            Microsoft.Extensions.Options.Options.Create(new SquadMediaOptions { LogoStoragePath = "logos" }),
            new TestHostEnvironment(rootPath ?? Path.GetTempPath()));

        return (new SquadsService(db, logos), logos, db);
    }

    [Fact]
    public async Task CreateSquad_AddsCaptainAndEnforcesMaxFiveMembers()
    {
        var (service, _, _) = CreateSut();
        var leaderId = Guid.NewGuid();

        var created = await service.CreateSquadAsync(
            leaderId,
            new CreateSquadRequest("Koza Five", "KZ5", "Testowy skład", "15000+", "Radek", "IGL"));

        Assert.True(created.Success);
        Assert.Equal(201, created.StatusCode);
        Assert.Equal(1, created.Data!.MemberCount);

        var squadId = created.Data.Id;
        var roles = new[] { "Entry", "Anchor", "Support", "AWPer" };
        foreach (var role in roles)
        {
            var added = await service.AddMemberAsync(
                squadId,
                leaderId,
                isAdmin: false,
                new AddSquadMemberRequest(Guid.NewGuid(), $"Player_{role}", role));

            Assert.True(added.Success);
        }

        // szósty gracz ponad limit 5 musi zostać odrzucony
        var sixth = await service.AddMemberAsync(
            squadId,
            leaderId,
            isAdmin: false,
            new AddSquadMemberRequest(Guid.NewGuid(), "SixthPlayer", "Flex"));

        Assert.False(sixth.Success);
        Assert.Equal(422, sixth.StatusCode);
    }

    [Fact]
    public async Task SquadOwnership_BlocksOtherUsersButAllowsAdmin()
    {
        var (service, _, _) = CreateSut();
        var leaderId = Guid.NewGuid();
        var intruderId = Guid.NewGuid();

        var created = await service.CreateSquadAsync(leaderId, new CreateSquadRequest("Team A", "TA", null, null));
        var squadId = created.Data!.Id;

        var forbidden = await service.UpdateSquadAsync(
            squadId,
            intruderId,
            isAdmin: false,
            new UpdateSquadRequest("Hacked", null, null, null));
        Assert.False(forbidden.Success);
        Assert.Equal(403, forbidden.StatusCode);

        var byAdmin = await service.UpdateSquadAsync(
            squadId,
            intruderId,
            isAdmin: true,
            new UpdateSquadRequest("Team A Edited", "TA2", null, null));
        Assert.True(byAdmin.Success);
        Assert.Equal("Team A Edited", byAdmin.Data!.Name);
    }

    [Fact]
    public async Task SquadLogo_ValidatesSignatureAndEnforcesLeaderPermissions()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"sk-logo-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            var (service, logos, _) = CreateSut(tempRoot);
            var leaderId = Guid.NewGuid();
            var otherId = Guid.NewGuid();

            var created = await service.CreateSquadAsync(leaderId, new CreateSquadRequest("Logo Squad", "LS", null, null));
            var squadId = created.Data!.Id;

            var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02 };
            var pngFile = new FormFile(new MemoryStream(pngHeader), 0, pngHeader.Length, "file", "logo.png");

            var forbidden = await logos.SaveLogoAsync(squadId, otherId, isAdmin: false, pngFile);
            Assert.False(forbidden.Success);
            Assert.Equal(403, forbidden.StatusCode);

            pngFile = new FormFile(new MemoryStream(pngHeader), 0, pngHeader.Length, "file", "logo.png");
            var uploaded = await logos.SaveLogoAsync(squadId, leaderId, isAdmin: false, pngFile);
            Assert.True(uploaded.Success);
            Assert.StartsWith("/api/squads/logos/", uploaded.LogoUrl);

            var file = logos.OpenLogo(Path.GetFileName(uploaded.LogoUrl!));
            Assert.True(file.Found);
            file.Stream?.Dispose();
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
