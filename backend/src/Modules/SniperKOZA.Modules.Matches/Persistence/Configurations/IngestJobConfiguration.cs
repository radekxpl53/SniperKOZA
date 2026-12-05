using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Matches.Entities;

namespace SniperKOZA.Modules.Matches.Persistence.Configurations;

internal sealed class IngestJobConfiguration : IEntityTypeConfiguration<IngestJob>
{
    public void Configure(EntityTypeBuilder<IngestJob> builder)
    {
        builder.ToTable("ingest_jobs");
        builder.HasKey(j => j.Id);

        builder.Property(j => j.Id).HasColumnName("id");
        builder.Property(j => j.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(j => j.SteamId64).HasColumnName("steam_id64").HasMaxLength(32).IsRequired();
        builder.Property(j => j.MatchId).HasColumnName("match_id").HasMaxLength(64);
        builder.Property(j => j.SourceType)
            .HasColumnName("source_type")
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(j => j.TempFilePath).HasColumnName("temp_file_path").HasMaxLength(512);
        builder.Property(j => j.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(j => j.ErrorMessage).HasColumnName("error_message").HasMaxLength(1024);
        builder.Property(j => j.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(j => j.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();

        builder.HasIndex(j => j.UserId);
        // para (steam_id64, match_id) pilnuje idempotentności zadań dla znanych meczów
        builder.HasIndex(j => new { j.SteamId64, j.MatchId }).IsUnique();
    }
}
