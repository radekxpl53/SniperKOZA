using SniperKOZA.Modules.Matches.Entities;
using SniperKOZA.Modules.Matches.Services;
using Xunit;

namespace SniperKOZA.Modules.Matches.Tests;

public sealed class CareerStatsCalculatorTests
{
    [Fact]
    public void ApplyMatch_FirstMatch_InitializesEmaDirectlyToMatchValues()
    {
        var career = new PlayerCareerStat { SteamId64 = "76561198000000001" };
        var matchStat = new MatchPlayerStat
        {
            Adr = 95.5,
            Kast = 78.2,
            EntrySuccess = 60.0,
            UtilityDamage = 24.5,
            ClutchWinrate = 50.0,
            FlashAssists = 0.75,
            HeadshotPercent = 52.0,
            DominantWeaponCategory = "AWP"
        };

        CareerStatsCalculator.ApplyMatch(career, matchStat, DateTime.UtcNow);

        Assert.Equal(1, career.MatchesCount);
        Assert.Equal(95.5, career.Ema5Adr);
        Assert.Equal(78.2, career.Ema5Kast);
        Assert.Equal("AWP", career.DominantWeaponRole);
    }

    [Fact]
    public void ApplyMatch_SubsequentMatches_ComputesEma5WithAlphaOneThird()
    {
        var career = new PlayerCareerStat { SteamId64 = "76561198000000001" };
        var now = DateTime.UtcNow;

        CareerStatsCalculator.ApplyMatch(career, new MatchPlayerStat { Adr = 90.0 }, now);
        CareerStatsCalculator.ApplyMatch(career, new MatchPlayerStat { Adr = 120.0 }, now.AddHours(1));
        CareerStatsCalculator.ApplyMatch(career, new MatchPlayerStat { Adr = 60.0 }, now.AddHours(2));

        Assert.Equal(3, career.MatchesCount);
        Assert.Equal(86.6667, career.Ema5Adr);
    }

    [Fact]
    public void Recalculate_SkipsShortMatchesUnder10RoundsForEmaAndWeaponButKeepsTotalCount()
    {
        var career = new PlayerCareerStat { SteamId64 = "76561198299755745" };
        var fullMatch = new MatchRecord { ScoreTeamA = 13, ScoreTeamB = 10 };
        var shortMatch = new MatchRecord { ScoreTeamA = 3, ScoreTeamB = 0 };

        var stats = new List<MatchPlayerStat>
        {
            new()
            {
                MatchRecord = fullMatch,
                Adr = 81.8,
                Kast = 70.9,
                HeadshotPercent = 29.9,
                DominantWeaponCategory = "Rifle"
            },
            new()
            {
                MatchRecord = shortMatch,
                Adr = 39.0,
                Kast = 100.0,
                HeadshotPercent = 0.0,
                DominantWeaponCategory = "Pistol"
            }
        };

        CareerStatsCalculator.Recalculate(career, stats, DateTime.UtcNow);

        Assert.Equal(2, career.MatchesCount);
        Assert.Equal(81.8, career.Ema5Adr);
        Assert.Equal(70.9, career.Ema5Kast);
        Assert.Equal(29.9, career.Ema5HeadshotPercent);
        Assert.Equal("Rifle", career.DominantWeaponRole);
    }

    [Fact]
    public void Recalculate_FallsBackToShortMatchesWhenPlayerHasNoFullMatches()
    {
        var career = new PlayerCareerStat { SteamId64 = "76561198000000002" };
        var shortMatch = new MatchRecord { ScoreTeamA = 3, ScoreTeamB = 0 };

        var stats = new List<MatchPlayerStat>
        {
            new()
            {
                MatchRecord = shortMatch,
                Adr = 45.0,
                Kast = 66.7,
                DominantWeaponCategory = "Pistol"
            }
        };

        CareerStatsCalculator.Recalculate(career, stats, DateTime.UtcNow);

        Assert.Equal(1, career.MatchesCount);
        Assert.Equal(45.0, career.Ema5Adr);
        Assert.Equal("Pistol", career.DominantWeaponRole);
    }
}
