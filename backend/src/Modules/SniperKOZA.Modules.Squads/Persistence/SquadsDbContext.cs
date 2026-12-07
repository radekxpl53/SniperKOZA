using Microsoft.EntityFrameworkCore;

namespace SniperKOZA.Modules.Squads.Persistence;

public sealed class SquadsDbContext : DbContext
{
    public SquadsDbContext(DbContextOptions<SquadsDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // osobny schemat PostgreSQL dla modułu Squads
        modelBuilder.HasDefaultSchema("squads");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SquadsDbContext).Assembly);
    }
}
