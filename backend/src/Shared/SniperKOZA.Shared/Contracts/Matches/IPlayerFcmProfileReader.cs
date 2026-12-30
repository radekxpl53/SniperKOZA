namespace SniperKOZA.Shared.Contracts.Matches;

public sealed record PlayerFcmProfileDto(
    Guid UserId,
    string SteamId64,
    string? DominantTacticalRole,
    string? FcmMembershipJson,
    double Ema5Adr,
    double Ema5Kast,
    double Ema5EntrySuccess,
    double Ema5UtilityDamage,
    string? DominantWeaponRole = null);

public interface IPlayerFcmProfileReader
{
    Task<IReadOnlyList<PlayerFcmProfileDto>> GetPlayerProfilesAsync(
        IReadOnlyCollection<Guid>? userIds = null,
        CancellationToken cancellationToken = default);
}
