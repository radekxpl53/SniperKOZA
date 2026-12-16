namespace SniperKOZA.Modules.Identity.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = "SniperKOZA";
    public string Audience { get; set; } = "SniperKOZA.Client";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}

public sealed class EncryptionOptions
{
    public const string SectionName = "Encryption";

    public string AesKey { get; set; } = string.Empty;
}

public sealed class MediaOptions
{
    public const string SectionName = "Media";

    public string AvatarStoragePath { get; set; } = "storage/avatars";
    public long MaxAvatarBytes { get; set; } = 2 * 1024 * 1024;
}
