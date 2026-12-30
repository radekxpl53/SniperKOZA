using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using SniperKOZA.Modules.Identity.Services;

namespace SniperKOZA.Modules.Identity.Controllers;

[ApiController]
[Route("api/identity/steam")]
[Tags("Identity - Steam OpenID")]
public sealed class SteamAuthController(
    SteamOpenIdService openIdService,
    IdentityService identityService,
    JwtTokenService jwtService,
    IConfiguration configuration) : ControllerBase
{
    private const string RefreshCookieName = "sniperkoza_refresh_token";
    private const string StateCookieName = "sniperkoza_steam_openid_state";

    [HttpGet("login")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public IActionResult BeginSteamLogin([FromQuery] string? returnUrl = null)
    {
        var frontendBase = GetFrontendBaseUrl();
        var safeReturnPath = openIdService.SanitizeReturnPath(returnUrl, frontendBase);
        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        // Lax wymagane, aby przegladarka odeslala ciasteczko przy powrocie GET ze Steam
        Response.Cookies.Append(StateCookieName, state, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/identity/steam",
            Expires = DateTimeOffset.UtcNow.AddMinutes(10)
        });

        var callbackUrl = $"{Request.Scheme}://{Request.Host}/api/identity/steam/callback";
        var redirectUrl = openIdService.BuildLoginRedirectUrl(callbackUrl, state, safeReturnPath);
        return Redirect(redirectUrl);
    }

    [HttpGet("callback")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CompleteSteamLogin(
        [FromQuery] string? state = null,
        [FromQuery] string? returnUrl = null,
        CancellationToken cancellationToken = default)
    {
        var frontendBase = GetFrontendBaseUrl();
        var safeReturnPath = openIdService.SanitizeReturnPath(returnUrl, frontendBase);

        Request.Cookies.TryGetValue(StateCookieName, out var expectedState);
        Response.Cookies.Delete(StateCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/identity/steam"
        });

        if (string.IsNullOrWhiteSpace(expectedState)
            || string.IsNullOrWhiteSpace(state)
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedState),
                Encoding.UTF8.GetBytes(state)))
        {
            return Redirect(AppendQuery(frontendBase, "/auth", "steam=error&reason=invalid_state"));
        }

        var queryDict = SteamOpenIdService.ToDictionary(Request.Query);
        var steamId64 = await openIdService.VerifyCallbackAsync(queryDict, cancellationToken);
        if (steamId64 is null)
        {
            return Redirect(AppendQuery(frontendBase, "/auth", "steam=error&reason=invalid_signature"));
        }

        var result = await identityService.LoginOrRegisterWithSteamAsync(steamId64, cancellationToken);
        if (!result.Success || string.IsNullOrEmpty(result.RefreshToken))
        {
            var reason = result.StatusCode == 403 ? "account_disabled" : "login_failed";
            return Redirect(AppendQuery(frontendBase, "/auth", $"steam=error&reason={reason}"));
        }

        // Token odswiezania trafia wylacznie do HttpOnly cookie (zero tokenow w URL!)
        Response.Cookies.Append(RefreshCookieName, result.RefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/api/identity",
            Expires = DateTimeOffset.UtcNow.AddDays(jwtService.RefreshTokenDays)
        });

        return Redirect(AppendQuery(frontendBase, safeReturnPath, "steam=ok"));
    }

    private string GetFrontendBaseUrl()
    {
        var configured = configuration["Frontend:BaseUrl"];
        if (string.IsNullOrWhiteSpace(configured))
        {
            return "http://localhost:5173";
        }
        return configured.Trim().TrimEnd('/');
    }

    private static string AppendQuery(string baseUrl, string path, string query)
    {
        var sep = path.Contains('?') ? "&" : "?";
        return $"{baseUrl}{path}{sep}{query}";
    }
}
