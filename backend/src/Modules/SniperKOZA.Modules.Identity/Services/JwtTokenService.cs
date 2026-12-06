using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SniperKOZA.Modules.Identity.Entities;
using SniperKOZA.Modules.Identity.Options;

namespace SniperKOZA.Modules.Identity.Services;

public sealed class JwtTokenService
{
    public const string PurposeClaim = "purpose";
    public const string MfaChallengePurpose = "mfa_challenge";

    private readonly JwtOptions _options;
    private readonly SymmetricSecurityKey _signingKey;

    public JwtTokenService(IOptions<JwtOptions> options, IHostEnvironment environment)
    {
        _options = options.Value;
        var secret = _options.Secret?.Trim();

        if (string.IsNullOrEmpty(secret))
        {
            if (!environment.IsDevelopment())
            {
                throw new InvalidOperationException("Jwt:Secret musi być ustawione poza środowiskiem Development.");
            }

            // sekret awaryjny wyłącznie do lokalnych testów w trybie Development
            secret = "sniperkoza-dev-jwt-secret-key-minimum-32-bytes-long";
        }

        var keyBytes = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        _signingKey = new SymmetricSecurityKey(keyBytes);
    }

    public int AccessTokenLifetimeSeconds => Math.Max(1, _options.AccessTokenMinutes) * 60;
    public int RefreshTokenDays => Math.Max(1, _options.RefreshTokenDays);

    public string CreateAccessToken(User user, DateTime utcNow)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: utcNow,
            expires: utcNow.AddMinutes(Math.Max(1, _options.AccessTokenMinutes)),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string CreateMfaChallengeToken(Guid userId, DateTime utcNow)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(PurposeClaim, MfaChallengePurpose),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: utcNow,
            expires: utcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public Guid? ValidateMfaChallengeToken(string challengeToken)
    {
        if (string.IsNullOrWhiteSpace(challengeToken))
        {
            return null;
        }

        var handler = new JwtSecurityTokenHandler();
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = _options.Issuer,
            ValidateAudience = true,
            ValidAudience = _options.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = _signingKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(15)
        };

        try
        {
            var principal = handler.ValidateToken(challengeToken, parameters, out _);
            var purpose = principal.FindFirstValue(PurposeClaim);
            if (purpose != MfaChallengePurpose)
            {
                return null;
            }

            var idValue = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(idValue, out var userId) ? userId : null;
        }
        catch (SecurityTokenException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    public static string GenerateOpaqueToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public static string HashOpaqueToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }

    public SymmetricSecurityKey GetSigningKey() => _signingKey;
}
