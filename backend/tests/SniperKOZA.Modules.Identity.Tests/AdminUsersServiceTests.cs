using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SniperKOZA.Modules.Identity.Contracts;
using SniperKOZA.Modules.Identity.Controllers;
using SniperKOZA.Modules.Identity.Entities;
using SniperKOZA.Modules.Identity.Options;
using SniperKOZA.Modules.Identity.Persistence;
using SniperKOZA.Modules.Identity.Services;
using Xunit;

namespace SniperKOZA.Modules.Identity.Tests;

public sealed class AdminUsersServiceTests
{
    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "SniperKOZA.Tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static (AdminUsersService Service, IdentityDbContext Db, Guid AdminId) CreateSut()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"admin-test-{Guid.NewGuid():N}")
            .Options;

        var db = new IdentityDbContext(options);
        var hasher = new PasswordHasherService();
        var avatarStorage = new AvatarStorageService(
            db,
            Microsoft.Extensions.Options.Options.Create(new MediaOptions { AvatarStoragePath = Path.GetTempPath() }),
            new TestHostEnvironment());

        var adminId = Guid.NewGuid();
        db.Users.Add(new User
        {
            Id = adminId,
            Email = "admin@sniperkoza.local",
            PasswordHash = hasher.HashPassword("Sniper123!"),
            Role = "Admin",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        });
        db.SaveChanges();

        return (new AdminUsersService(db, hasher, avatarStorage), db, adminId);
    }

    [Fact]
    public void AdminController_RequiresAdminRole()
    {
        var authorizeAttr = typeof(AdminController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false)
            .Cast<AuthorizeAttribute>()
            .SingleOrDefault();

        Assert.NotNull(authorizeAttr);
        Assert.Equal("Admin", authorizeAttr!.Roles);
    }

    [Fact]
    public async Task AdminCrud_CreatesFiltersUpdatesAndDeletesUsers()
    {
        var (service, db, adminId) = CreateSut();

        var created = await service.CreateUserAsync(new AdminCreateUserRequest("leader@test.local", "Sniper123!", "Leader"));
        Assert.True(created.Success);
        Assert.Equal(201, created.StatusCode);
        Assert.Equal("Leader", created.Data!.Role);

        var player = await service.CreateUserAsync(new AdminCreateUserRequest("player@test.local", "Sniper123!", "Player"));
        Assert.True(player.Success);

        var filtered = await service.GetUsersAsync(new AdminUsersQuery(Search: "leader", Role: "Leader", Page: 1, PageSize: 10));
        Assert.Equal(1, filtered.TotalCount);
        Assert.Single(filtered.Items);

        // dezaktywacja użytkownika przez admina powinna unieważnić aktywne sesje
        var targetId = player.Data!.Id;
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = targetId,
            TokenHash = "hash-1",
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(5)
        });
        await db.SaveChangesAsync();

        var deactivated = await service.UpdateUserAsync(
            targetId,
            adminId,
            new AdminUpdateUserRequest(null, "Leader", IsActive: false));

        Assert.True(deactivated.Success);
        Assert.False(deactivated.Data!.IsActive);
        Assert.Equal("Leader", deactivated.Data.Role);
        Assert.All(db.RefreshTokens.Where(t => t.UserId == targetId), t => Assert.NotNull(t.RevokedAtUtc));

        var deleted = await service.DeleteUserAsync(targetId, adminId);
        Assert.True(deleted.Success);
        Assert.Equal(204, deleted.StatusCode);
    }

    [Fact]
    public async Task AdminProtection_PreventsSelfLockoutOrSelfDemotion()
    {
        var (service, _, adminId) = CreateSut();

        var selfDeactivate = await service.UpdateUserAsync(
            adminId,
            adminId,
            new AdminUpdateUserRequest(null, null, IsActive: false));
        Assert.False(selfDeactivate.Success);
        Assert.Equal(422, selfDeactivate.StatusCode);

        var selfDemote = await service.UpdateUserAsync(
            adminId,
            adminId,
            new AdminUpdateUserRequest(null, "Player", null));
        Assert.False(selfDemote.Success);
        Assert.Equal(422, selfDemote.StatusCode);

        var selfDelete = await service.DeleteUserAsync(adminId, adminId);
        Assert.False(selfDelete.Success);
        Assert.Equal(422, selfDelete.StatusCode);
    }
}
