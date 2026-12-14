using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Squads.Entities;

namespace SniperKOZA.Modules.Squads.Persistence.Configurations;

internal sealed class SquadConfiguration : IEntityTypeConfiguration<Squad>
{
    public void Configure(EntityTypeBuilder<Squad> builder)
    {
        builder.ToTable("squads");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id).HasColumnName("id");
        builder.Property(s => s.LeaderId).HasColumnName("leader_id").IsRequired();
        builder.Property(s => s.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
        builder.Property(s => s.Tag).HasColumnName("tag").HasMaxLength(12);
        builder.Property(s => s.Description).HasColumnName("description").HasMaxLength(500);
        builder.Property(s => s.TargetRank).HasColumnName("target_rank").HasMaxLength(64);
        builder.Property(s => s.LogoPath).HasColumnName("logo_path").HasMaxLength(512);
        builder.Property(s => s.RoleBalanceIndex).HasColumnName("role_balance_index");
        builder.Property(s => s.PredictedWinShare).HasColumnName("predicted_win_share");
        builder.Property(s => s.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(s => s.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();

        builder.HasIndex(s => s.Name).IsUnique();
        builder.HasIndex(s => s.LeaderId);
    }
}
