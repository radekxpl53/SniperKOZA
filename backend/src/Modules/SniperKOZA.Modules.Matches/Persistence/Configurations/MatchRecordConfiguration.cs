using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Matches.Entities;

namespace SniperKOZA.Modules.Matches.Persistence.Configurations;

internal sealed class MatchRecordConfiguration : IEntityTypeConfiguration<MatchRecord>
{
    public void Configure(EntityTypeBuilder<MatchRecord> builder)
    {
        builder.ToTable("match_records");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Id).HasColumnName("id");
        builder.Property(m => m.MatchId).HasColumnName("match_id").HasMaxLength(64).IsRequired();
        builder.Property(m => m.MapName).HasColumnName("map_name").HasMaxLength(64).IsRequired();
        builder.Property(m => m.PlayedAtUtc).HasColumnName("played_at_utc");
        builder.Property(m => m.ScoreTeamA).HasColumnName("score_team_a").IsRequired();
        builder.Property(m => m.ScoreTeamB).HasColumnName("score_team_b").IsRequired();
        builder.Property(m => m.ReplayStatus)
            .HasColumnName("replay_status")
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(m => m.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();

        builder.HasIndex(m => m.MatchId).IsUnique();
        builder.HasIndex(m => m.PlayedAtUtc);
    }
}
