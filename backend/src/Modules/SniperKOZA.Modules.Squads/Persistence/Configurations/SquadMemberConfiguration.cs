using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Squads.Entities;

namespace SniperKOZA.Modules.Squads.Persistence.Configurations;

internal sealed class SquadMemberConfiguration : IEntityTypeConfiguration<SquadMember>
{
    public void Configure(EntityTypeBuilder<SquadMember> builder)
    {
        builder.ToTable("squad_members");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Id).HasColumnName("id");
        builder.Property(m => m.SquadId).HasColumnName("squad_id").IsRequired();
        builder.Property(m => m.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(m => m.DisplayName).HasColumnName("display_name").HasMaxLength(80).IsRequired();
        builder.Property(m => m.TacticalRole).HasColumnName("tactical_role").HasMaxLength(32).IsRequired();
        builder.Property(m => m.IsCaptain).HasColumnName("is_captain").IsRequired();
        builder.Property(m => m.JoinedAtUtc).HasColumnName("joined_at_utc").IsRequired();

        builder.HasIndex(m => new { m.SquadId, m.UserId }).IsUnique();

        builder.HasOne(m => m.Squad)
            .WithMany(s => s.Members)
            .HasForeignKey(m => m.SquadId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
