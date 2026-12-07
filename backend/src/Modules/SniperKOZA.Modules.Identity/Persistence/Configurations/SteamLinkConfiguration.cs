using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SniperKOZA.Modules.Identity.Entities;

namespace SniperKOZA.Modules.Identity.Persistence.Configurations;

internal sealed class SteamLinkConfiguration : IEntityTypeConfiguration<SteamLink>
{
    public void Configure(EntityTypeBuilder<SteamLink> builder)
    {
        builder.ToTable("steam_links");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id).HasColumnName("id");
        builder.Property(s => s.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(s => s.SteamId64).HasColumnName("steam_id64").HasMaxLength(32).IsRequired();
        builder.Property(s => s.AuthCodeEnc).HasColumnName("auth_code_enc").HasMaxLength(512).IsRequired();
        builder.Property(s => s.KnownSharecode).HasColumnName("known_sharecode").HasMaxLength(64);

        builder.HasIndex(s => s.UserId).IsUnique();
        builder.HasIndex(s => s.SteamId64).IsUnique();

        builder.HasOne(s => s.User)
            .WithOne(u => u.SteamLink)
            .HasForeignKey<SteamLink>(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
