using SniperKOZA.Modules.Matches.Entities;

namespace SniperKOZA.Modules.Matches.Services;

public sealed record GcResolveQueueMessage(
    Guid JobId,
    Guid UserId,
    string SteamId64,
    string AuthCodeEnc,
    string? KnownSharecode,
    DateTime RequestedAtUtc);

public sealed record DemoParseQueueMessage(
    Guid JobId,
    Guid UserId,
    string SteamId64,
    string TempFilePath,
    IngestSourceType SourceType,
    DateTime RequestedAtUtc,
    DateTime? PlayedAtUtc = null);

public interface IIngestQueuePublisher
{
    Task<bool> PublishGcResolveAsync(GcResolveQueueMessage message, CancellationToken cancellationToken = default);
    Task<bool> PublishDemoParseAsync(DemoParseQueueMessage message, CancellationToken cancellationToken = default);
}
