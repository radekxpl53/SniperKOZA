using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Squads.Entities;

namespace SniperKOZA.Modules.Squads.Persistence;

public sealed class SquadsSeeder(SquadsDbContext dbContext)
{
    public async Task<int> SeedDemoSquadsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var leaderId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var playerId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var inserted = 0;

        var definitions = new[]
        {
            new Squad
            {
                Id = Guid.Parse("aaaa1111-1111-1111-1111-111111111111"),
                LeaderId = leaderId,
                Name = "SniperKOZA Academy",
                Tag = "SKZA",
                Description = "Zgrany 5-osobowy skład Premier pod analizę luk taktycznych i granatów.",
                TargetRank = "15000+ Premier",
                RoleBalanceIndex = 0.84,
                PredictedWinShare = 0.58,
                CreatedAtUtc = now.AddDays(-5),
                UpdatedAtUtc = now.AddDays(-1),
                Members =
                {
                    new SquadMember { Id = Guid.NewGuid(), UserId = leaderId, DisplayName = "RadekLider", TacticalRole = "IGL", IsCaptain = true, JoinedAtUtc = now.AddDays(-5) },
                    new SquadMember { Id = Guid.NewGuid(), UserId = playerId, DisplayName = "GraczDemo", TacticalRole = "Entry", IsCaptain = false, JoinedAtUtc = now.AddDays(-4) },
                    new SquadMember { Id = Guid.NewGuid(), UserId = Guid.Parse("44444444-4444-4444-4444-444444444441"), DisplayName = "KubaEntry", TacticalRole = "Support", IsCaptain = false, JoinedAtUtc = now.AddDays(-3) },
                    new SquadMember { Id = Guid.NewGuid(), UserId = Guid.Parse("44444444-4444-4444-4444-444444444442"), DisplayName = "WiktorClutch", TacticalRole = "Anchor", IsCaptain = false, JoinedAtUtc = now.AddDays(-2) }
                }
            },
            new Squad
            {
                Id = Guid.Parse("aaaa2222-2222-2222-2222-222222222222"),
                LeaderId = leaderId,
                Name = "Mirage Anchors PL",
                Tag = "MAPL",
                Description = "Wieczorne granie Premier na Mirage / Inferno, szukamy głównego AWPer-a.",
                TargetRank = "12000+ Premier",
                RoleBalanceIndex = 0.72,
                PredictedWinShare = 0.52,
                CreatedAtUtc = now.AddDays(-3),
                UpdatedAtUtc = now,
                Members =
                {
                    new SquadMember { Id = Guid.NewGuid(), UserId = leaderId, DisplayName = "RadekLider", TacticalRole = "Support", IsCaptain = true, JoinedAtUtc = now.AddDays(-3) },
                    new SquadMember { Id = Guid.NewGuid(), UserId = Guid.Parse("44444444-4444-4444-4444-444444444443"), DisplayName = "MarekMid", TacticalRole = "Lurker", IsCaptain = false, JoinedAtUtc = now.AddDays(-2) }
                }
            }
        };

        foreach (var squad in definitions)
        {
            var exists = await dbContext.Squads.AnyAsync(s => s.Id == squad.Id || s.Name == squad.Name, cancellationToken);
            if (exists)
            {
                continue;
            }

            dbContext.Squads.Add(squad);
            inserted++;
        }

        if (inserted > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return inserted;
    }
}
