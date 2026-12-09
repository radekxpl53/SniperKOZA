using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace SniperKOZA.Modules.Matches.Services;

internal sealed class RedisIngestQueuePublisher(
    ILogger<RedisIngestQueuePublisher> logger,
    IConnectionMultiplexer? redis = null) : IIngestQueuePublisher
{
    public const string GcResolveQueueKey = "queue:gc_resolve";
    public const string DemoParseQueueKey = "queue:demo_parse";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<bool> PublishGcResolveAsync(GcResolveQueueMessage message, CancellationToken cancellationToken = default)
        => PushJsonAsync(GcResolveQueueKey, message, message.JobId);

    public Task<bool> PublishDemoParseAsync(DemoParseQueueMessage message, CancellationToken cancellationToken = default)
        => PushJsonAsync(DemoParseQueueKey, message, message.JobId);

    private async Task<bool> PushJsonAsync<T>(string queueKey, T payload, Guid jobId)
    {
        if (redis is null || !redis.IsConnected)
        {
            logger.LogWarning("Redis niedostepny - zadanie {JobId} zapisane w DB, ale nie wrzucone na kolejke {QueueKey}.", jobId, queueKey);
            return false;
        }

        try
        {
            var db = redis.GetDatabase();
            var json = JsonSerializer.Serialize(payload, JsonOptions);
            await db.ListRightPushAsync(queueKey, json);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Blad wysylki zadania {JobId} na kolejke {QueueKey}.", jobId, queueKey);
            return false;
        }
    }
}
