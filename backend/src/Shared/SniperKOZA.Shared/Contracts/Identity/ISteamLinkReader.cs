namespace SniperKOZA.Shared.Contracts.Identity;

// dane steam użytkownika przekazywane między Identity a Matches
public sealed record SteamLinkCredentialsDto(
    Guid UserId,
    string SteamId64,
    string AuthCodeEnc,
    string? KnownSharecode);

public interface ISteamLinkReader
{
    Task<SteamLinkCredentialsDto?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Guid?> FindUserIdBySteamIdAsync(string steamId64, CancellationToken cancellationToken = default);
}
