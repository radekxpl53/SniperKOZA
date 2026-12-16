using System.Collections.Concurrent;

namespace SniperKOZA.Modules.Identity.Services;

public sealed class LoginRateLimiter
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private readonly ConcurrentDictionary<string, List<DateTime>> _attempts = new(StringComparer.OrdinalIgnoreCase);

    public bool IsBlocked(string key, DateTime utcNow)
    {
        if (!_attempts.TryGetValue(key, out var timestamps))
        {
            return false;
        }

        lock (timestamps)
        {
            PruneOld(timestamps, utcNow);
            return timestamps.Count >= MaxFailures;
        }
    }

    public void RecordFailure(string key, DateTime utcNow)
    {
        var timestamps = _attempts.GetOrAdd(key, _ => new List<DateTime>());
        lock (timestamps)
        {
            PruneOld(timestamps, utcNow);
            timestamps.Add(utcNow);
        }
    }

    public void Reset(string key)
    {
        _attempts.TryRemove(key, out _);
    }

    private static void PruneOld(List<DateTime> timestamps, DateTime utcNow)
    {
        var cutoff = utcNow.Subtract(Window);
        timestamps.RemoveAll(t => t < cutoff);
    }
}
