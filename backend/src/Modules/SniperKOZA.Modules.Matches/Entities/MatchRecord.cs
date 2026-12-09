namespace SniperKOZA.Modules.Matches.Entities;

public sealed class MatchRecord
{
    public Guid Id { get; set; }

    // unikalny identyfikator meczu z CS2 lub hash pliku przy uploadzie ręcznym
    public string MatchId { get; set; } = string.Empty;
    public string MapName { get; set; } = string.Empty;
    public DateTime? PlayedAtUtc { get; set; }
    public int ScoreTeamA { get; set; }
    public int ScoreTeamB { get; set; }
    public ReplayStatus ReplayStatus { get; set; } = ReplayStatus.Pending;
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<MatchPlayerStat> PlayerStats { get; set; } = new List<MatchPlayerStat>();
}
