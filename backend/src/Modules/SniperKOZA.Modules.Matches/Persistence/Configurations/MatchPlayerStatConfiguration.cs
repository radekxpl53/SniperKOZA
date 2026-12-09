using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Matches.Entities;

namespace SniperKOZA.Modules.Matches.Persistence.Configurations;

internal sealed class MatchPlayerStatConfiguration : IEntityTypeConfiguration<MatchPlayerStat>
{
    public void Configure(EntityTypeBuilder<MatchPlayerStat> builder)
    {
        builder.ToTable("match_player_stats");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id).HasColumnName("id");
        builder.Property(s => s.MatchRecordId).HasColumnName("match_record_id").IsRequired();
        builder.Property(s => s.SteamId64).HasColumnName("steam_id64").HasMaxLength(32).IsRequired();
        builder.Property(s => s.UserId).HasColumnName("user_id");
        builder.Property(s => s.TeamSide).HasColumnName("team_side").HasMaxLength(16).IsRequired();
        builder.Property(s => s.WonMatch).HasColumnName("won_match").IsRequired();

        builder.Property(s => s.Kills).HasColumnName("kills").IsRequired();
        builder.Property(s => s.Deaths).HasColumnName("deaths").IsRequired();
        builder.Property(s => s.Assists).HasColumnName("assists").IsRequired();
        builder.Property(s => s.Adr).HasColumnName("adr").IsRequired();
        builder.Property(s => s.Kast).HasColumnName("kast").IsRequired();
        builder.Property(s => s.EntrySuccess).HasColumnName("entry_success").IsRequired();
        builder.Property(s => s.FirstKills).HasColumnName("first_kills").IsRequired();
        builder.Property(s => s.FirstDeaths).HasColumnName("first_deaths").IsRequired();
        builder.Property(s => s.TradeKills).HasColumnName("trade_kills").IsRequired();
        builder.Property(s => s.ClutchWinrate).HasColumnName("clutch_winrate").IsRequired();
        builder.Property(s => s.UtilityDamage).HasColumnName("utility_damage").IsRequired();
        builder.Property(s => s.FlashAssists).HasColumnName("flash_assists").IsRequired();
        builder.Property(s => s.HeadshotPercent).HasColumnName("headshot_percent").IsRequired();
        builder.Property(s => s.ImpactRating).HasColumnName("impact_rating").IsRequired();
        builder.Property(s => s.ConsistencyIndex).HasColumnName("consistency_index").IsRequired();
        builder.Property(s => s.DominantWeaponCategory).HasColumnName("dominant_weapon_category").HasMaxLength(32).IsRequired();
        builder.Property(s => s.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();

        builder.HasIndex(s => s.SteamId64);
        builder.HasIndex(s => new { s.MatchRecordId, s.SteamId64 }).IsUnique();

        builder.HasOne(s => s.MatchRecord)
            .WithMany(m => m.PlayerStats)
            .HasForeignKey(s => s.MatchRecordId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
