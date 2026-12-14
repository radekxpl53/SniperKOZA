namespace SniperKOZA.Modules.Squads.Options;

public sealed class SquadMediaOptions
{
    public const string SectionName = "SquadMedia";

    public string LogoStoragePath { get; set; } = "storage/squad-logos";
    public long MaxLogoBytes { get; set; } = 2 * 1024 * 1024;
}
