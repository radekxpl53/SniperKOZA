namespace SniperKOZA.Modules.Matches.Entities;

public enum IngestSourceType
{
    SteamGc = 1,
    ManualUpload = 2
}

public enum IngestJobStatus
{
    Queued = 1,
    Resolving = 2,
    Parsing = 3,
    Completed = 4,
    Failed = 5
}

public enum ReplayStatus
{
    Pending = 1,
    Parsed = 2,
    ExpiredReplay = 3,
    Failed = 4
}
