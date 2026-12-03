namespace SniperKOZA.Modules.Identity.Entities;

public sealed class SteamLink
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string SteamId64 { get; set; } = string.Empty;

    // kod AuthCode szyfrowany AES przed zapisem do bazy
    public string AuthCodeEnc { get; set; } = string.Empty;
    public string? KnownSharecode { get; set; }

    public User User { get; set; } = null!;
}
