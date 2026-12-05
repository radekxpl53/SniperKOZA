namespace SniperKOZA.Modules.Matches.Entities;

public sealed class PlayerCareerStat
{
    public Guid Id { get; set; }
    public string SteamId64 { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public int MatchesCount { get; set; }

    // wykładnicze średnie kroczące EMA-5 dla 7 cech wejściowych modelu FCM
    public double Ema5Adr { get; set; }
    public double Ema5Kast { get; set; }
    public double Ema5EntrySuccess { get; set; }
    public double Ema5UtilityDamage { get; set; }
    public double Ema5ClutchWinrate { get; set; }
    public double Ema5FlashAssists { get; set; }
    public double Ema5HeadshotPercent { get; set; }

    // wektor przynależności rozmytej z FastAPI zapisany jako jsonb
    public string? FcmMembershipJson { get; set; }
    public string? DominantTacticalRole { get; set; }
    public string? DominantWeaponRole { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
