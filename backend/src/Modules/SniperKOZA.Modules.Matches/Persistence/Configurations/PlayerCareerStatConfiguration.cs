using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Matches.Entities;

namespace SniperKOZA.Modules.Matches.Persistence.Configurations;

internal sealed class PlayerCareerStatConfiguration : IEntityTypeConfiguration<PlayerCareerStat>
{
    public void Configure(EntityTypeBuilder<PlayerCareerStat> builder)
    {
        builder.ToTable("player_career_stats");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id).HasColumnName("id");
        builder.Property(p => p.SteamId64).HasColumnName("steam_id64").HasMaxLength(32).IsRequired();
        builder.Property(p => p.UserId).HasColumnName("user_id");
        builder.Property(p => p.MatchesCount).HasColumnName("matches_count").IsRequired();

        builder.Property(p => p.Ema5Adr).HasColumnName("ema5_adr").IsRequired();
        builder.Property(p => p.Ema5Kast).HasColumnName("ema5_kast").IsRequired();
        builder.Property(p => p.Ema5EntrySuccess).HasColumnName("ema5_entry_success").IsRequired();
        builder.Property(p => p.Ema5UtilityDamage).HasColumnName("ema5_utility_damage").IsRequired();
        builder.Property(p => p.Ema5ClutchWinrate).HasColumnName("ema5_clutch_winrate").IsRequired();
        builder.Property(p => p.Ema5FlashAssists).HasColumnName("ema5_flash_assists").IsRequired();
        builder.Property(p => p.Ema5HeadshotPercent).HasColumnName("ema5_headshot_percent").IsRequired();

        builder.Property(p => p.FcmMembershipJson).HasColumnName("fcm_membership_json").HasColumnType("jsonb");
        builder.Property(p => p.DominantTacticalRole).HasColumnName("dominant_tactical_role").HasMaxLength(64);
        builder.Property(p => p.DominantWeaponRole).HasColumnName("dominant_weapon_role").HasMaxLength(64);
        builder.Property(p => p.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();

        builder.HasIndex(p => p.SteamId64).IsUnique();
    }
}
