using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Matches.Entities;
using SniperKOZA.Modules.Matches.Services;

namespace SniperKOZA.Modules.Matches.Persistence;

public sealed class MatchesSeeder(MatchesDbContext dbContext)
{
    private static readonly string[] Maps =
    [
        "de_mirage", "de_inferno", "de_nuke", "de_ancient", "de_anubis", "de_vertigo", "de_dust2"
    ];

    private static readonly string[] TacticalRoles = ["Entry", "Anchor", "Support", "Lurker", "Flex"];
    private static readonly string[] WeaponCategories = ["Rifle", "AWP", "Hybrid", "SMG"];

    // 10 przykladowych kont SteamId64 pod realistyczne mecze 5v5
    private static readonly string[] SampleSteamIds =
    [
        "76561198000000001", "76561198000000002", "76561198000000003", "76561198000000004", "76561198000000005",
        "76561198000000006", "76561198000000007", "76561198000000008", "76561198000000009", "76561198000000010"
    ];

    public async Task<int> SeedSampleMatchesAsync(int matchCount = 35, CancellationToken cancellationToken = default)
    {
        if (await dbContext.MatchRecords.AnyAsync(cancellationToken))
        {
            return 0;
        }

        var rng = new Random(42);
        var baseDate = new DateTime(2026, 11, 15, 18, 0, 0, DateTimeKind.Utc);
        var careers = new Dictionary<string, PlayerCareerStat>(StringComparer.Ordinal);

        for (var i = 0; i < matchCount; i++)
        {
            var playedAt = baseDate.AddHours(i * 9);
            var teamAWon = rng.Next(2) == 0;
            var loserScore = rng.Next(4, 12);
            var scoreA = teamAWon ? 13 : loserScore;
            var scoreB = teamAWon ? loserScore : 13;

            var match = new MatchRecord
            {
                Id = Guid.NewGuid(),
                MatchId = $"CS2-PREMIER-{2026001 + i}",
                MapName = Maps[i % Maps.Length],
                PlayedAtUtc = playedAt,
                ScoreTeamA = scoreA,
                ScoreTeamB = scoreB,
                ReplayStatus = i % 10 == 9 ? ReplayStatus.ExpiredReplay : ReplayStatus.Parsed,
                CreatedAtUtc = playedAt.AddMinutes(45)
            };

            dbContext.MatchRecords.Add(match);

            for (var p = 0; p < SampleSteamIds.Length; p++)
            {
                var steamId = SampleSteamIds[p];
                var isTeamA = p < 5;
                var won = isTeamA ? teamAWon : !teamAWon;
                var roleBias = p % 5;

                var stat = new MatchPlayerStat
                {
                    Id = Guid.NewGuid(),
                    MatchRecordId = match.Id,
                    SteamId64 = steamId,
                    TeamSide = isTeamA ? "CT" : "T",
                    WonMatch = won,
                    Kills = rng.Next(10, 29),
                    Deaths = rng.Next(9, 22),
                    Assists = rng.Next(2, 10),
                    Adr = Math.Round(55 + rng.NextDouble() * 55 + (roleBias == 0 ? 10 : 0), 2),
                    Kast = Math.Round(55 + rng.NextDouble() * 32, 2),
                    EntrySuccess = Math.Round(25 + rng.NextDouble() * 50 + (roleBias == 0 ? 15 : 0), 2),
                    FirstKills = rng.Next(0, 6),
                    FirstDeaths = rng.Next(0, 5),
                    TradeKills = rng.Next(1, 6),
                    ClutchWinrate = Math.Round(rng.NextDouble() * 65 + (roleBias == 3 ? 15 : 0), 2),
                    UtilityDamage = Math.Round(1.0 + rng.NextDouble() * 7.5 + (roleBias == 2 ? 3.0 : 0), 2),
                    FlashAssists = Math.Round(rng.NextDouble() * 1.1 + (roleBias == 2 ? 0.3 : 0), 2),
                    HeadshotPercent = Math.Round(28 + rng.NextDouble() * 42, 2),
                    ImpactRating = Math.Round(0.8 + rng.NextDouble() * 0.7, 2),
                    ConsistencyIndex = Math.Round(0.12 + rng.NextDouble() * 0.58, 3),
                    DominantWeaponCategory = WeaponCategories[p % WeaponCategories.Length],
                    CreatedAtUtc = match.CreatedAtUtc
                };

                dbContext.MatchPlayerStats.Add(stat);

                if (!careers.TryGetValue(steamId, out var career))
                {
                    career = new PlayerCareerStat
                    {
                        Id = Guid.NewGuid(),
                        SteamId64 = steamId,
                        DominantTacticalRole = TacticalRoles[roleBias],
                        FcmMembershipJson = roleBias switch
                        {
                            0 => "{\"Entry\":0.62,\"Anchor\":0.10,\"Support\":0.14,\"Lurker\":0.08,\"Flex\":0.06}",
                            1 => "{\"Entry\":0.11,\"Anchor\":0.60,\"Support\":0.15,\"Lurker\":0.08,\"Flex\":0.06}",
                            2 => "{\"Entry\":0.12,\"Anchor\":0.14,\"Support\":0.58,\"Lurker\":0.07,\"Flex\":0.09}",
                            3 => "{\"Entry\":0.15,\"Anchor\":0.12,\"Support\":0.11,\"Lurker\":0.54,\"Flex\":0.08}",
                            _ => "{\"Entry\":0.24,\"Anchor\":0.22,\"Support\":0.20,\"Lurker\":0.14,\"Flex\":0.20}"
                        }
                    };
                    careers[steamId] = career;
                    dbContext.PlayerCareerStats.Add(career);
                }

                CareerStatsCalculator.ApplyMatch(career, stat, match.CreatedAtUtc);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return matchCount;
    }
}
