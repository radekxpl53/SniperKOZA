using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Billing.Entities;

namespace SniperKOZA.Modules.Billing.Persistence.Configurations;

public sealed class TimedDiscountConfiguration : IEntityTypeConfiguration<TimedDiscount>
{
    public void Configure(EntityTypeBuilder<TimedDiscount> builder)
    {
        builder.ToTable("timed_discounts");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Id)
            .HasColumnName("id");

        builder.Property(d => d.Code)
            .HasColumnName("code")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(d => d.TargetAddonType)
            .HasColumnName("target_addon_type")
            .HasConversion<string>()
            .HasMaxLength(64);

        builder.Property(d => d.DiscountPercent)
            .HasColumnName("discount_percent")
            .HasPrecision(5, 2)
            .IsRequired();

        builder.Property(d => d.IsActive)
            .HasColumnName("is_active")
            .IsRequired();

        builder.Property(d => d.StartsAtUtc)
            .HasColumnName("starts_at_utc")
            .IsRequired();

        builder.Property(d => d.ExpiresAtUtc)
            .HasColumnName("expires_at_utc")
            .IsRequired();

        builder.Property(d => d.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        builder.HasIndex(d => d.Code)
            .IsUnique();

        builder.HasIndex(d => new { d.IsActive, d.ExpiresAtUtc });
    }
}
