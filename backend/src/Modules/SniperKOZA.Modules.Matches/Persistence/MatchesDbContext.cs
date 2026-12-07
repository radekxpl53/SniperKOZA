using Microsoft.EntityFrameworkCore;

namespace SniperKOZA.Modules.Matches.Persistence;

public sealed class MatchesDbContext : DbContext
{
    public MatchesDbContext(DbContextOptions<MatchesDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // osobny schemat PostgreSQL dla modułu Matches
        modelBuilder.HasDefaultSchema("matches");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MatchesDbContext).Assembly);
    }
}
