using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Squads.Persistence;
using SniperKOZA.Shared.Contracts.Squads;

namespace SniperKOZA.Modules.Squads.Services;

public sealed class SquadProfileReader(SquadsDbContext dbContext) : ISquadProfileReader
{
    public async Task<SquadSummaryForLfgDto?> GetSquadForLfgAsync(Guid squadId, CancellationToken cancellationToken = default)
    {
        return await dbContext.Squads
            .AsNoTracking()
            .Where(s => s.Id == squadId)
            .Select(s => new SquadSummaryForLfgDto(
                s.Id,
                s.LeaderId,
                s.Name,
                s.TargetRank,
                s.Members.Select(m => m.TacticalRole).ToList()))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
