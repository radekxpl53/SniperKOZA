namespace SniperKOZA.Modules.Matches.Options;

public sealed class IngestOptions
{
    public const string SectionName = "Ingest";

    public string DemoTempDirectory { get; set; } = "/tmp/demos";
    public int MaxDemoSizeMb { get; set; } = 350;
}
