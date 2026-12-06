using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Identity.Entities;

namespace SniperKOZA.Modules.Identity.Persistence;

public sealed class IdentitySeeder(
    IdentityDbContext dbContext,
    Services.PasswordHasherService passwordHasher,
    Services.AesSecretProtector aesProtector)
{
    public async Task<int> SeedDemoUsersAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var demoPasswordHash = passwordHasher.HashPassword("Sniper123!");
        var inserted = 0;

        var definitions = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Email = "admin@sniperkoza.local",
                Role = "Admin",
                SteamId64 = (string?)null
            },
            new
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Email = "radek.lider@sniperkoza.local",
                Role = "Leader",
                SteamId64 = (string?)"76561198000000001"
            },
            new
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                Email = "gracz@sniperkoza.local",
                Role = "Player",
                SteamId64 = (string?)"76561198000000002"
            }
        };

        foreach (var item in definitions)
        {
            var exists = await dbContext.Users.AnyAsync(u => u.Id == item.Id || u.Email == item.Email, cancellationToken);
            if (exists)
            {
                continue;
            }

            var user = new User
            {
                Id = item.Id,
                Email = item.Email,
                PasswordHash = demoPasswordHash,
                Role = item.Role,
                TotpEnabled = false,
                IsActive = true,
                CreatedAtUtc = now
            };

            if (!string.IsNullOrEmpty(item.SteamId64))
            {
                user.SteamLink = new SteamLink
                {
                    Id = Guid.NewGuid(),
                    UserId = item.Id,
                    SteamId64 = item.SteamId64,
                    AuthCodeEnc = aesProtector.Protect("DEMO-AUTH-CODE"),
                    KnownSharecode = "CSGO-DEMO1-DEMO2-DEMO3-DEMO4-DEMO5"
                };
            }

            dbContext.Users.Add(user);
            inserted++;
        }

        if (inserted > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return inserted;
    }
}
