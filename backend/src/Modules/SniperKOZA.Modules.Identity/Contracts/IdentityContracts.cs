namespace SniperKOZA.Modules.Identity.Contracts;

public sealed record RegisterRequest(string Email, string Password, string? Role = null);

public sealed record LoginRequest(string Email, string Password);

public sealed record LoginTotpRequest(string ChallengeToken, string Code);

public sealed record AuthResponse(
    bool RequiresTotp,
    string? ChallengeToken,
    string? AccessToken,
    int? ExpiresInSeconds,
    UserProfileDto? User);

public sealed record TotpSetupResponse(string Secret, string OtpAuthUri, string QrCodeUrl);

public sealed record TotpConfirmRequest(string Code);

public sealed record PasswordResetRequestDto(string Email);

public sealed record PasswordResetResponseDto(string Message, string? DevResetToken);

public sealed record PasswordResetConfirmRequest(string Token, string NewPassword);

public sealed record UpdateProfileRequest(string? Email, string? CurrentPassword, string? NewPassword);

public sealed record UserProfileDto(
    Guid Id,
    string Email,
    string Role,
    bool TotpEnabled,
    string? AvatarUrl,
    bool IsActive,
    DateTime CreatedAtUtc,
    bool SteamLinked,
    string? SteamId64,
    string? PersonaName = null,
    string? SteamAvatarUrl = null);

public sealed record SteamLinkStatusDto(
    bool Linked,
    string? SteamId64,
    bool HasAuthCode,
    string? MaskedAuthCode,
    string? KnownSharecode);

public sealed record UpsertSteamLinkRequest(
    string SteamId64,
    string AuthCode,
    string? KnownSharecode);
