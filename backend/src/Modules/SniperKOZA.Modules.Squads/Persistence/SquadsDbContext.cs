using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Squads.Entities;

namespace SniperKOZA.Modules.Squads.Persistence;

public sealed class SquadsDbContext : DbContext
{
    public SquadsDbContext(DbContextOptions<SquadsDbContext> options)
        : base(options)
    {
    }

    public DbSet<Squad> Squads => Set<Squad>();
    public DbSet<SquadMember> SquadMembers => Set<SquadMember>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // osobny schemat PostgreSQL dla modułu Squads
        modelBuilder.HasDefaultSchema("squads");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SquadsDbContext).Assembly);
    }
}
