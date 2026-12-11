using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Billing.Entities;

namespace SniperKOZA.Modules.Billing.Persistence.Configurations;

public sealed class ActiveAddonConfiguration : IEntityTypeConfiguration<ActiveAddon>
{
    public void Configure(EntityTypeBuilder<ActiveAddon> builder)
    {
        builder.ToTable("active_addons");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Id)
            .HasColumnName("id");

        builder.Property(a => a.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(a => a.LfgPostId)
            .HasColumnName("lfg_post_id");

        builder.Property(a => a.AddonType)
            .HasColumnName("addon_type")
            .HasConversion<string>()
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(a => a.IsActive)
            .HasColumnName("is_active")
            .IsRequired();

        builder.Property(a => a.ExpiresAtUtc)
            .HasColumnName("expires_at_utc")
            .IsRequired();

        builder.Property(a => a.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        builder.HasIndex(a => new { a.UserId, a.IsActive });
        builder.HasIndex(a => new { a.IsActive, a.ExpiresAtUtc });
    }
}
