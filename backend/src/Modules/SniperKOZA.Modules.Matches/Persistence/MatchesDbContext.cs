using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Matches.Entities;

namespace SniperKOZA.Modules.Matches.Persistence;

public sealed class MatchesDbContext : DbContext
{
    public MatchesDbContext(DbContextOptions<MatchesDbContext> options)
        : base(options)
    {
    }

    public DbSet<MatchRecord> MatchRecords => Set<MatchRecord>();
    public DbSet<IngestJob> IngestJobs => Set<IngestJob>();
    public DbSet<MatchPlayerStat> MatchPlayerStats => Set<MatchPlayerStat>();
    public DbSet<PlayerCareerStat> PlayerCareerStats => Set<PlayerCareerStat>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // osobny schemat PostgreSQL dla modułu Matches
        modelBuilder.HasDefaultSchema("matches");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MatchesDbContext).Assembly);
    }
}
