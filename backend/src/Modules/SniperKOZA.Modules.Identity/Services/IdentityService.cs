using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SniperKOZA.Modules.Identity.Contracts;
using SniperKOZA.Modules.Identity.Entities;
using SniperKOZA.Modules.Identity.Persistence;

namespace SniperKOZA.Modules.Identity.Services;

public sealed partial class IdentityService(
    IdentityDbContext dbContext,
    PasswordHasherService passwordHasher,
    AesSecretProtector aesProtector,
    TotpService totpService,
    JwtTokenService jwtService,
    LoginRateLimiter rateLimiter)
{
    private static readonly HashSet<string> AllowedSelfRegistrationRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Player",
        "Leader"
    };

    public sealed record ServiceResult<T>(bool Success, int StatusCode, T? Data = default, string? Error = null, string? RefreshToken = null);

    public async Task<ServiceResult<AuthResponse>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        if (!IsValidEmail(email))
        {
            return Fail<AuthResponse>(422, "nieprawidłowy adres e-mail");
        }

        if (!IsStrongPassword(request.Password))
        {
            return Fail<AuthResponse>(422, "hasło musi mieć co najmniej 8 znaków oraz zawierać literę i cyfrę");
        }

        var role = string.IsNullOrWhiteSpace(request.Role) ? "Player" : request.Role.Trim();
        if (!AllowedSelfRegistrationRoles.Contains(role))
        {
            return Fail<AuthResponse>(422, "dozwolone role przy rejestracji to Player lub Leader");
        }

        var normalizedRole = char.ToUpperInvariant(role[0]) + role[1..].ToLowerInvariant();
        var exists = await dbContext.Users.AnyAsync(u => u.Email == email, cancellationToken);
        if (exists)
        {
            return Fail<AuthResponse>(409, "konto z tym adresem e-mail już istnieje");
        }

        var now = DateTime.UtcNow;
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = passwordHasher.HashPassword(request.Password),
            Role = normalizedRole,
            TotpEnabled = false,
            IsActive = true,
            CreatedAtUtc = now
        };

        dbContext.Users.Add(user);
        var (refreshRaw, _) = IssueRefreshToken(user.Id, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        var accessToken = jwtService.CreateAccessToken(user, now);
        return new ServiceResult<AuthResponse>(
            true,
            201,
            new AuthResponse(false, null, accessToken, jwtService.AccessTokenLifetimeSeconds, MapProfile(user)),
            RefreshToken: refreshRaw);
    }

    public async Task<ServiceResult<AuthResponse>> LoginAsync(
        LoginRequest request,
        string clientIp,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var now = DateTime.UtcNow;
        var rateKey = $"{email}|{clientIp}";

        if (rateLimiter.IsBlocked(rateKey, now))
        {
            return Fail<AuthResponse>(429, "zbyt wiele nieudanych prób logowania, spróbuj ponownie za kilka minut");
        }

        var user = await dbContext.Users
            .Include(u => u.SteamLink)
            .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null || !passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            rateLimiter.RecordFailure(rateKey, now);
            return Fail<AuthResponse>(401, "nieprawidłowy e-mail lub hasło");
        }

        if (!user.IsActive)
        {
            return Fail<AuthResponse>(403, "konto zostało zablokowane przez administratora");
        }

        rateLimiter.Reset(rateKey);

        if (user.TotpEnabled)
        {
            var challenge = jwtService.CreateMfaChallengeToken(user.Id, now);
            return new ServiceResult<AuthResponse>(
                true,
                200,
                new AuthResponse(true, challenge, null, null, null));
        }

        var (refreshRaw, _) = IssueRefreshToken(user.Id, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        var accessToken = jwtService.CreateAccessToken(user, now);
        return new ServiceResult<AuthResponse>(
            true,
            200,
            new AuthResponse(false, null, accessToken, jwtService.AccessTokenLifetimeSeconds, MapProfile(user)),
            RefreshToken: refreshRaw);
    }

    public async Task<ServiceResult<AuthResponse>> LoginTotpAsync(
        LoginTotpRequest request,
        string clientIp,
        CancellationToken cancellationToken = default)
    {
        var userId = jwtService.ValidateMfaChallengeToken(request.ChallengeToken);
        if (userId is null)
        {
            return Fail<AuthResponse>(401, "token wyzwania TOTP wygasł lub jest nieprawidłowy");
        }

        var now = DateTime.UtcNow;
        var rateKey = $"mfa|{userId:N}|{clientIp}";
        if (rateLimiter.IsBlocked(rateKey, now))
        {
            return Fail<AuthResponse>(429, "zbyt wiele nieudanych prób weryfikacji TOTP");
        }

        var user = await dbContext.Users
            .Include(u => u.SteamLink)
            .FirstOrDefaultAsync(u => u.Id == userId.Value, cancellationToken);

        if (user is null || !user.TotpEnabled || string.IsNullOrEmpty(user.TotpSecretEnc))
        {
            return Fail<AuthResponse>(401, "uwierzytelnianie TOTP nie jest aktywne dla tego konta");
        }

        if (!user.IsActive)
        {
            return Fail<AuthResponse>(403, "konto zostało zablokowane przez administratora");
        }

        var secret = aesProtector.Unprotect(user.TotpSecretEnc);
        if (!totpService.VerifyCode(secret, request.Code, now))
        {
            rateLimiter.RecordFailure(rateKey, now);
            return Fail<AuthResponse>(401, "nieprawidłowy 6-cyfrowy kod TOTP");
        }

        rateLimiter.Reset(rateKey);

        var (refreshRaw, _) = IssueRefreshToken(user.Id, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        var accessToken = jwtService.CreateAccessToken(user, now);
        return new ServiceResult<AuthResponse>(
            true,
            200,
            new AuthResponse(false, null, accessToken, jwtService.AccessTokenLifetimeSeconds, MapProfile(user)),
            RefreshToken: refreshRaw);
    }

    public async Task<ServiceResult<AuthResponse>> RefreshAsync(
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return Fail<AuthResponse>(401, "brak tokenu odświeżania sesji");
        }

        var tokenHash = JwtTokenService.HashOpaqueToken(refreshToken);
        var now = DateTime.UtcNow;

        var stored = await dbContext.RefreshTokens
            .Include(t => t.User)
            .ThenInclude(u => u.SteamLink)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        if (stored is null)
        {
            return Fail<AuthResponse>(401, "nieprawidłowy token odświeżania");
        }

        // ponowne użycie unieważnionego tokenu unieważnia wszystkie aktywne sesje użytkownika
        if (stored.RevokedAtUtc is not null)
        {
            await RevokeAllRefreshTokensAsync(stored.UserId, now, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Fail<AuthResponse>(401, "wykryto ponowne użycie unieważnionego tokenu sesji");
        }

        if (stored.ExpiresAtUtc <= now || !stored.User.IsActive)
        {
            stored.RevokedAtUtc = now;
            await dbContext.SaveChangesAsync(cancellationToken);
            return Fail<AuthResponse>(401, "sesja wygasła lub konto jest nieaktywne");
        }

        var (nextRaw, nextHash) = IssueRefreshToken(stored.UserId, now);
        stored.RevokedAtUtc = now;
        stored.ReplacedByTokenHash = nextHash;
        await dbContext.SaveChangesAsync(cancellationToken);

        var accessToken = jwtService.CreateAccessToken(stored.User, now);
        return new ServiceResult<AuthResponse>(
            true,
            200,
            new AuthResponse(false, null, accessToken, jwtService.AccessTokenLifetimeSeconds, MapProfile(stored.User)),
            RefreshToken: nextRaw);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var hash = JwtTokenService.HashOpaqueToken(refreshToken);
        var token = await dbContext.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is not null && token.RevokedAtUtc is null)
        {
            token.RevokedAtUtc = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<ServiceResult<PasswordResetResponseDto>> RequestPasswordResetAsync(
        PasswordResetRequestDto request,
        bool isDevelopment,
        CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        string? devToken = null;
        if (user is not null && user.IsActive)
        {
            var now = DateTime.UtcNow;
            var activeTokens = await dbContext.PasswordResetTokens
                .Where(t => t.UserId == user.Id && t.UsedAtUtc == null && t.ExpiresAtUtc > now)
                .ToListAsync(cancellationToken);

            foreach (var old in activeTokens)
            {
                old.UsedAtUtc = now;
            }

            var rawToken = JwtTokenService.GenerateOpaqueToken();
            dbContext.PasswordResetTokens.Add(new PasswordResetToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = JwtTokenService.HashOpaqueToken(rawToken),
                CreatedAtUtc = now,
                ExpiresAtUtc = now.AddMinutes(30)
            });

            await dbContext.SaveChangesAsync(cancellationToken);
            if (isDevelopment)
            {
                devToken = rawToken;
            }
        }

        return new ServiceResult<PasswordResetResponseDto>(
            true,
            200,
            new PasswordResetResponseDto(
                "Jeśli konto istnieje, wygenerowano jednorazowy token resetu hasła.",
                devToken));
    }

    public async Task<ServiceResult<object>> ConfirmPasswordResetAsync(
        PasswordResetConfirmRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return Fail<object>(422, "token resetu hasła jest wymagany");
        }

        if (!IsStrongPassword(request.NewPassword))
        {
            return Fail<object>(422, "nowe hasło musi mieć co najmniej 8 znaków oraz zawierać literę i cyfrę");
        }

        var now = DateTime.UtcNow;
        var hash = JwtTokenService.HashOpaqueToken(request.Token.Trim());

        var token = await dbContext.PasswordResetTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (token is null || token.UsedAtUtc is not null || token.ExpiresAtUtc <= now)
        {
            return Fail<object>(422, "token resetu hasła jest nieprawidłowy lub wygasł");
        }

        token.User.PasswordHash = passwordHasher.HashPassword(request.NewPassword);
        token.UsedAtUtc = now;
        await RevokeAllRefreshTokensAsync(token.UserId, now, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ServiceResult<object>(true, 200, new { message = "Hasło zostało zmienione." });
    }

    public async Task<ServiceResult<TotpSetupResponse>> SetupTotpAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return Fail<TotpSetupResponse>(404, "użytkownik nie istnieje");
        }

        var secret = totpService.GenerateSecret();
        user.TotpSecretEnc = aesProtector.Protect(secret);
        // 4-krokowe TOTP: nie aktywujemy przed wpisaniem pierwszego poprawnego kodu
        user.TotpEnabled = false;
        await dbContext.SaveChangesAsync(cancellationToken);

        var uri = totpService.BuildOtpAuthUri(user.Email, secret);
        var qrUrl = totpService.BuildQrCodeUrl(uri);

        return new ServiceResult<TotpSetupResponse>(true, 200, new TotpSetupResponse(secret, uri, qrUrl));
    }

    public async Task<ServiceResult<UserProfileDto>> ConfirmTotpAsync(
        Guid userId,
        string code,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .Include(u => u.SteamLink)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return Fail<UserProfileDto>(404, "użytkownik nie istnieje");
        }

        if (string.IsNullOrEmpty(user.TotpSecretEnc))
        {
            return Fail<UserProfileDto>(422, "najpierw uruchom konfigurację TOTP");
        }

        var secret = aesProtector.Unprotect(user.TotpSecretEnc);
        if (!totpService.VerifyCode(secret, code, DateTime.UtcNow))
        {
            return Fail<UserProfileDto>(422, "nieprawidłowy 6-cyfrowy kod weryfikacyjny TOTP");
        }

        user.TotpEnabled = true;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ServiceResult<UserProfileDto>(true, 200, MapProfile(user));
    }

    public async Task<ServiceResult<UserProfileDto>> DisableTotpAsync(
        Guid userId,
        string code,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .Include(u => u.SteamLink)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return Fail<UserProfileDto>(404, "użytkownik nie istnieje");
        }

        if (!user.TotpEnabled || string.IsNullOrEmpty(user.TotpSecretEnc))
        {
            return Fail<UserProfileDto>(422, "TOTP nie jest włączone");
        }

        var secret = aesProtector.Unprotect(user.TotpSecretEnc);
        if (!totpService.VerifyCode(secret, code, DateTime.UtcNow))
        {
            return Fail<UserProfileDto>(422, "nieprawidłowy 6-cyfrowy kod TOTP");
        }

        user.TotpEnabled = false;
        user.TotpSecretEnc = null;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ServiceResult<UserProfileDto>(true, 200, MapProfile(user));
    }

    public async Task<ServiceResult<UserProfileDto>> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.SteamLink)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return Fail<UserProfileDto>(404, "użytkownik nie istnieje");
        }

        return new ServiceResult<UserProfileDto>(true, 200, MapProfile(user));
    }

    public async Task<ServiceResult<UserProfileDto>> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .Include(u => u.SteamLink)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return Fail<UserProfileDto>(404, "użytkownik nie istnieje");
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var newEmail = NormalizeEmail(request.Email);
            if (!IsValidEmail(newEmail))
            {
                return Fail<UserProfileDto>(422, "nieprawidłowy adres e-mail");
            }

            if (!string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase))
            {
                var taken = await dbContext.Users.AnyAsync(u => u.Email == newEmail && u.Id != userId, cancellationToken);
                if (taken)
                {
                    return Fail<UserProfileDto>(409, "adres e-mail jest już zajęty");
                }

                user.Email = newEmail;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            if (string.IsNullOrWhiteSpace(request.CurrentPassword)
                || !passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            {
                return Fail<UserProfileDto>(422, "aktualne hasło jest nieprawidłowe");
            }

            if (!IsStrongPassword(request.NewPassword))
            {
                return Fail<UserProfileDto>(422, "nowe hasło musi mieć co najmniej 8 znaków oraz zawierać literę i cyfrę");
            }

            user.PasswordHash = passwordHasher.HashPassword(request.NewPassword);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new ServiceResult<UserProfileDto>(true, 200, MapProfile(user));
    }

    public async Task<ServiceResult<SteamLinkStatusDto>> GetSteamLinkAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var link = await dbContext.SteamLinks
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);

        if (link is null)
        {
            return new ServiceResult<SteamLinkStatusDto>(
                true,
                200,
                new SteamLinkStatusDto(false, null, false, null, null));
        }

        var hasAuthCode = !string.IsNullOrWhiteSpace(link.AuthCodeEnc);
        return new ServiceResult<SteamLinkStatusDto>(
            true,
            200,
            new SteamLinkStatusDto(
                true,
                link.SteamId64,
                hasAuthCode,
                hasAuthCode ? "****-****-****" : null,
                link.KnownSharecode));
    }

    public async Task<ServiceResult<AuthResponse>> LoginOrRegisterWithSteamAsync(
        string steamId64,
        CancellationToken cancellationToken = default)
    {
        var normalizedSteamId = steamId64?.Trim() ?? string.Empty;
        if (!SteamIdRegex().IsMatch(normalizedSteamId) || !normalizedSteamId.StartsWith("7656119", StringComparison.Ordinal))
        {
            return Fail<AuthResponse>(422, "nieprawidłowy identyfikator SteamID64");
        }

        var now = DateTime.UtcNow;
        var existingLink = await dbContext.SteamLinks
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.SteamId64 == normalizedSteamId, cancellationToken);

        User user;
        if (existingLink is not null)
        {
            user = existingLink.User;
            if (!user.IsActive)
            {
                return Fail<AuthResponse>(403, "konto zostało zablokowane przez administratora");
            }
        }
        else
        {
            var syntheticEmail = $"{normalizedSteamId}@steam.local";
            var randomSecret = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

            user = new User
            {
                Id = Guid.NewGuid(),
                Email = syntheticEmail,
                PasswordHash = passwordHasher.HashPassword(randomSecret),
                Role = "Player",
                TotpEnabled = false,
                IsActive = true,
                CreatedAtUtc = now
            };

            var link = new SteamLink
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                SteamId64 = normalizedSteamId,
                AuthCodeEnc = string.Empty,
                KnownSharecode = null,
                User = user
            };

            user.SteamLink = link;
            dbContext.Users.Add(user);
            dbContext.SteamLinks.Add(link);
        }

        var (refreshRaw, _) = IssueRefreshToken(user.Id, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        var accessToken = jwtService.CreateAccessToken(user, now);
        return new ServiceResult<AuthResponse>(
            true,
            200,
            new AuthResponse(false, null, accessToken, jwtService.AccessTokenLifetimeSeconds, MapProfile(user)),
            RefreshToken: refreshRaw);
    }

    public async Task<ServiceResult<SteamLinkStatusDto>> UpsertSteamLinkAsync(
        Guid userId,
        UpsertSteamLinkRequest request,
        CancellationToken cancellationToken = default)
    {
        var steamId = request.SteamId64?.Trim() ?? string.Empty;
        if (!SteamIdRegex().IsMatch(steamId))
        {
            return Fail<SteamLinkStatusDto>(422, "SteamID64 musi składać się z 17 cyfr");
        }

        var authCode = request.AuthCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(authCode))
        {
            return Fail<SteamLinkStatusDto>(422, "Game Authentication Code jest wymagany");
        }

        var sharecode = string.IsNullOrWhiteSpace(request.KnownSharecode) ? null : request.KnownSharecode.Trim();
        if (sharecode is not null && !SharecodeRegex().IsMatch(sharecode))
        {
            return Fail<SteamLinkStatusDto>(422, "nieprawidłowy format KnownSharecode (CSGO-xxxxx-...)");
        }

        var steamIdTaken = await dbContext.SteamLinks
            .AnyAsync(s => s.SteamId64 == steamId && s.UserId != userId, cancellationToken);
        if (steamIdTaken)
        {
            return Fail<SteamLinkStatusDto>(409, "to konto SteamID64 jest już przypisane do innego użytkownika");
        }

        var existing = await dbContext.SteamLinks.FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        var encryptedCode = aesProtector.Protect(authCode);

        if (existing is null)
        {
            existing = new SteamLink
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                SteamId64 = steamId,
                AuthCodeEnc = encryptedCode,
                KnownSharecode = sharecode
            };
            dbContext.SteamLinks.Add(existing);
        }
        else
        {
            existing.SteamId64 = steamId;
            existing.AuthCodeEnc = encryptedCode;
            existing.KnownSharecode = sharecode;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new ServiceResult<SteamLinkStatusDto>(
            true,
            200,
            new SteamLinkStatusDto(true, existing.SteamId64, true, "****-****-****", existing.KnownSharecode));
    }

    public async Task<ServiceResult<object>> DeleteSteamLinkAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var link = await dbContext.SteamLinks.FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        if (link is null)
        {
            return Fail<object>(404, "konto nie ma przypisanego SteamLink");
        }

        dbContext.SteamLinks.Remove(link);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new ServiceResult<object>(true, 204);
    }

    private (string RawToken, string TokenHash) IssueRefreshToken(Guid userId, DateTime utcNow)
    {
        var raw = JwtTokenService.GenerateOpaqueToken();
        var hash = JwtTokenService.HashOpaqueToken(raw);

        dbContext.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = hash,
            CreatedAtUtc = utcNow,
            ExpiresAtUtc = utcNow.AddDays(jwtService.RefreshTokenDays)
        });

        return (raw, hash);
    }

    private async Task RevokeAllRefreshTokensAsync(Guid userId, DateTime utcNow, CancellationToken cancellationToken)
    {
        var active = await dbContext.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in active)
        {
            token.RevokedAtUtc = utcNow;
        }
    }

    private static UserProfileDto MapProfile(User user)
    {
        return new UserProfileDto(
            user.Id,
            user.Email,
            user.Role,
            user.TotpEnabled,
            user.AvatarPath,
            user.IsActive,
            user.CreatedAtUtc,
            user.SteamLink is not null,
            user.SteamLink?.SteamId64);
    }

    private static string NormalizeEmail(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    private static bool IsValidEmail(string email) =>
        !string.IsNullOrWhiteSpace(email) && EmailRegex().IsMatch(email);

    private static bool IsStrongPassword(string? password) =>
        !string.IsNullOrWhiteSpace(password)
        && password.Length >= 8
        && password.Any(char.IsLetter)
        && password.Any(char.IsDigit);

    private static ServiceResult<T> Fail<T>(int statusCode, string error) => new(false, statusCode, default, error);

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^\d{17}$")]
    private static partial Regex SteamIdRegex();

    [GeneratedRegex(@"^CSGO-[A-Za-z0-9]{5}(-[A-Za-z0-9]{5}){4}$")]
    private static partial Regex SharecodeRegex();
}
