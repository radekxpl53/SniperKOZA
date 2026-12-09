using SniperKOZA.Modules.Matches.Entities;

namespace SniperKOZA.Modules.Matches.Services;

public static class CareerStatsCalculator
{
    // wspolczynnik wygladzania dla EMA-5: alpha = 2 / (N + 1) = 2 / 6 = 1/3
    private const double Ema5Alpha = 2.0 / (5.0 + 1.0);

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
