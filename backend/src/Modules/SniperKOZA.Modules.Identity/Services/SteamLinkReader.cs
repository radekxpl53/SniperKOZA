using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Identity.Persistence;
using SniperKOZA.Shared.Contracts.Identity;

namespace SniperKOZA.Modules.Identity.Services;

internal sealed class SteamLinkReader(IdentityDbContext dbContext) : ISteamLinkReader
{
    public async Task<SteamLinkCredentialsDto?> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        // AsNoTracking bo tylko czytamy dane pod synchronizację, bez edycji encji
        return await dbContext.SteamLinks
            .AsNoTracking()
            .Where(link => link.UserId == userId)
            .Select(link => new SteamLinkCredentialsDto(
                link.UserId,
                link.SteamId64,
                link.AuthCodeEnc,
                link.KnownSharecode))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Guid?> FindUserIdBySteamIdAsync(
        string steamId64,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(steamId64))
        {
            return null;
        }

        var normalized = steamId64.Trim();

        return await dbContext.SteamLinks
            .AsNoTracking()
            .Where(link => link.SteamId64 == normalized)
            .Select(link => (Guid?)link.UserId)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
