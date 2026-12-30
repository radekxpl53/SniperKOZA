namespace SniperKOZA.Shared.Contracts.Steam;

public sealed record ResolvedSteamProfile(
    string SteamId64,
    string PersonaName,
    string AvatarUrl);

public interface ISteamProfileResolver
{
    Task<IReadOnlyDictionary<string, ResolvedSteamProfile>> ResolveProfilesAsync(
        IEnumerable<string> steamIds,
        CancellationToken cancellationToken = default);
}
