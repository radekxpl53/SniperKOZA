using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Matches.Persistence;
using SniperKOZA.Shared.Contracts.Matches;

namespace SniperKOZA.Modules.Matches.Services;

public sealed class PlayerFcmProfileReader(MatchesDbContext dbContext) : IPlayerFcmProfileReader
{
    public async Task<IReadOnlyList<PlayerFcmProfileDto>> GetPlayerProfilesAsync(
        IReadOnlyCollection<Guid>? userIds = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.PlayerCareerStats
            .AsNoTracking()
            .Where(p => p.UserId.HasValue);

        if (userIds is not null && userIds.Count > 0)
        {
            query = query.Where(p => p.UserId.HasValue && userIds.Contains(p.UserId.Value));
        }

        return await query
            .Select(p => new PlayerFcmProfileDto(
                p.UserId!.Value,
                p.SteamId64,
                p.DominantTacticalRole,
                p.FcmMembershipJson,
                p.Ema5Adr,
                p.Ema5Kast,
                p.Ema5EntrySuccess,
                p.Ema5UtilityDamage,
                p.DominantWeaponRole))
            .ToListAsync(cancellationToken);
    }
}
