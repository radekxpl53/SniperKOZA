using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Billing.Contracts;
using SniperKOZA.Modules.Billing.Entities;

namespace SniperKOZA.Modules.Billing.Persistence;

public sealed class LfgSeeder(BillingDbContext dbContext)
{
    private static readonly string[] Roles = ["Entry", "Support", "Anchor", "AWPer", "IGL", "Flex"];
    private static readonly string[] MapPools =
    [
        "Mirage,Inferno,Ancient",
        "Anubis,Nuke,Mirage",
        "Dust2,Mirage,Vertigo",
        "Ancient,Nuke,Inferno",
        "Train,Anubis,Mirage"
    ];

    private static readonly (Guid SquadId, Guid LeaderId, string Name)[] SampleSquads =
    [
        (Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"), Guid.Parse("11111111-1111-1111-1111-111111111101"), "KOZA Prime"),
        (Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"), Guid.Parse("11111111-1111-1111-1111-111111111102"), "Dust2 Demons"),
        (Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3"), Guid.Parse("11111111-1111-1111-1111-111111111103"), "Anubis Tacticians"),
        (Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa4"), Guid.Parse("11111111-1111-1111-1111-111111111104"), "Nuke Utility")
    ];

    public async Task<SeedLfgResponse> SeedAsync(int postCount = 45, CancellationToken cancellationToken = default)
    {
        var targetCount = Math.Clamp(postCount, 10, 500);
        var existingCount = await dbContext.LfgPosts.CountAsync(cancellationToken);
        if (existingCount >= targetCount)
        {
            return new SeedLfgResponse(0);
        }

        var now = DateTime.UtcNow;
        var toCreate = targetCount - existingCount;
        var posts = new List<LfgPost>(toCreate);

        for (var i = 1; i <= toCreate; i++)
        {
            var index = existingCount + i;
            var squad = SampleSquads[(index - 1) % SampleSquads.Length];
            var role = Roles[(index - 1) % Roles.Length];
            var minRank = 10000 + ((index % 4) * 5000);
            var isPromoted = index % 5 == 0;

            posts.Add(new LfgPost
            {
                Id = Guid.NewGuid(),
                SquadId = squad.SquadId,
                AuthorUserId = squad.LeaderId,
                SquadName = squad.Name,
                Title = $"{squad.Name} looking for {role} ({minRank}+ Premier)",
                Description = $"Structured 5-stack seeking a reliable {role} player for evening Premier sessions and utility practice #{index}.",
                DesiredRole = role,
                MinRank = minRank,
                PreferredMaps = MapPools[(index - 1) % MapPools.Length],
                IsActive = true,
                IsPromoted = isPromoted,
                PromotedUntilUtc = isPromoted ? now.AddHours(72) : null,
                CreatedAtUtc = now.AddHours(-toCreate + i),
                UpdatedAtUtc = now.AddHours(-toCreate + i)
            });
        }

        dbContext.LfgPosts.AddRange(posts);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new SeedLfgResponse(posts.Count);
    }
}
