namespace SniperKOZA.Modules.Matches.Entities;

public sealed class MatchPlayerStat
{
    public Guid Id { get; set; }
    public Guid MatchRecordId { get; set; }
    public string SteamId64 { get; set; } = string.Empty;

    // opcjonalne powiązanie jeśli gracz ma konto w SniperKOZA
    public Guid? UserId { get; set; }
    public string TeamSide { get; set; } = string.Empty;
    public bool WonMatch { get; set; }

    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Assists { get; set; }
    public double Adr { get; set; }
    public double Kast { get; set; }
    public double EntrySuccess { get; set; }
    public int FirstKills { get; set; }
    public int FirstDeaths { get; set; }
    public int TradeKills { get; set; }
    public double ClutchWinrate { get; set; }
    public double UtilityDamage { get; set; }
    public double FlashAssists { get; set; }
    public double HeadshotPercent { get; set; }
    public double ImpactRating { get; set; }
    public double ConsistencyIndex { get; set; }
    public string DominantWeaponCategory { get; set; } = "Rifle";
    public DateTime CreatedAtUtc { get; set; }

    public MatchRecord MatchRecord { get; set; } = null!;
}
