using SniperKOZA.Modules.Matches.Entities;

namespace SniperKOZA.Modules.Matches.Services;

public static class CareerStatsCalculator
{
    // minimalna liczba rund, zeby mecz byl uwzgledniany w EMA-5 i roli FCM (zgodnie z ANFIS)
    public const int MinTotalRounds = 10;

    // wspolczynnik wygladzania dla EMA-5: alpha = 2 / (N + 1) = 2 / 6 = 1/3
    private const double Ema5Alpha = 2.0 / (5.0 + 1.0);

    public static bool HasEnoughRounds(int scoreTeamA, int scoreTeamB)
        => scoreTeamA + scoreTeamB >= MinTotalRounds;

    public static void Recalculate(
        PlayerCareerStat career,
        IReadOnlyList<MatchPlayerStat> chronologicalStats,
        DateTime utcNow)
    {
        if (chronologicalStats.Count == 0)
        {
            return;
        }

        var qualifying = chronologicalStats
            .Where(s => s.MatchRecord is null || HasEnoughRounds(s.MatchRecord.ScoreTeamA, s.MatchRecord.ScoreTeamB))
            .ToList();

        // Fallback: jesli gracz ma wylacznie krotkie mecze (<10 rund), liczymy z nich zeby nie pokazywac zer
        var emaSource = qualifying.Count > 0 ? qualifying : chronologicalStats;

        career.MatchesCount = 0;
        career.Ema5Adr = 0;
        career.Ema5Kast = 0;
        career.Ema5EntrySuccess = 0;
        career.Ema5UtilityDamage = 0;
        career.Ema5ClutchWinrate = 0;
        career.Ema5FlashAssists = 0;
        career.Ema5HeadshotPercent = 0;
        career.DominantWeaponRole = null;

        foreach (var stat in emaSource)
        {
            ApplyMatch(career, stat, utcNow);
        }

        // Historia i licznik kariery nadal obejmuja wszystkie rozegrane mecze (w tym krotkie)
        career.MatchesCount = chronologicalStats.Count;
        career.UpdatedAtUtc = utcNow;
    }

    public static void ApplyMatch(PlayerCareerStat career, MatchPlayerStat matchStat, DateTime utcNow)
    {
        var previousCount = career.MatchesCount;

        career.Ema5Adr = NextEma(career.Ema5Adr, matchStat.Adr, previousCount);
        career.Ema5Kast = NextEma(career.Ema5Kast, matchStat.Kast, previousCount);
        career.Ema5EntrySuccess = NextEma(career.Ema5EntrySuccess, matchStat.EntrySuccess, previousCount);
        career.Ema5UtilityDamage = NextEma(career.Ema5UtilityDamage, matchStat.UtilityDamage, previousCount);
        career.Ema5ClutchWinrate = NextEma(career.Ema5ClutchWinrate, matchStat.ClutchWinrate, previousCount);
        career.Ema5FlashAssists = NextEma(career.Ema5FlashAssists, matchStat.FlashAssists, previousCount);
        career.Ema5HeadshotPercent = NextEma(career.Ema5HeadshotPercent, matchStat.HeadshotPercent, previousCount);

        career.MatchesCount = previousCount + 1;
        career.UserId ??= matchStat.UserId;
        career.DominantWeaponRole = matchStat.DominantWeaponCategory;
        career.UpdatedAtUtc = utcNow;
    }

    public static double NextEma(double currentValue, double newValue, int previousMatchesCount)
    {
        // przy pierwszym meczu nie ciagniemy sredniej w dol od zera
        if (previousMatchesCount <= 0)
        {
            return Math.Round(newValue, 4);
        }

        var updated = currentValue + Ema5Alpha * (newValue - currentValue);
        return Math.Round(updated, 4);
    }
}
