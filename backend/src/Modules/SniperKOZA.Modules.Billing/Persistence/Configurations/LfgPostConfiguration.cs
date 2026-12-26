using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Billing.Entities;

namespace SniperKOZA.Modules.Billing.Persistence.Configurations;

public sealed class LfgPostConfiguration : IEntityTypeConfiguration<LfgPost>
{
    public void Configure(EntityTypeBuilder<LfgPost> builder)
    {
        builder.ToTable("lfg_posts");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id)
            .HasColumnName("id");

        builder.Property(p => p.SquadId)
            .HasColumnName("squad_id")
            .IsRequired();

        builder.Property(p => p.AuthorUserId)
            .HasColumnName("author_user_id")
            .IsRequired();

        builder.Property(p => p.SquadName)
            .HasColumnName("squad_name")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(p => p.Title)
            .HasColumnName("title")
            .HasMaxLength(140)
            .IsRequired();

        builder.Property(p => p.Description)
            .HasColumnName("description")
            .HasMaxLength(1200)
            .IsRequired();

        builder.Property(p => p.DesiredRole)
            .HasColumnName("desired_role")
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(p => p.MinRank)
            .HasColumnName("min_rank")
            .IsRequired();

        builder.Property(p => p.PreferredMaps)
            .HasColumnName("preferred_maps")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(p => p.IsActive)
            .HasColumnName("is_active")
            .IsRequired();

        builder.Property(p => p.IsPromoted)
            .HasColumnName("is_promoted")
            .IsRequired();

        builder.Property(p => p.PromotedUntilUtc)
            .HasColumnName("promoted_until_utc");

        builder.Property(p => p.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        builder.Property(p => p.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .IsRequired();

        builder.HasIndex(p => p.SquadId);
        builder.HasIndex(p => new { p.IsActive, p.IsPromoted, p.CreatedAtUtc });
        builder.HasIndex(p => new { p.DesiredRole, p.MinRank });
    }
}
