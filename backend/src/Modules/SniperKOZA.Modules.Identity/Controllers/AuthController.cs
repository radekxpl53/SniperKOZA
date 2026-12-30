using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using SniperKOZA.Modules.Identity.Contracts;
using SniperKOZA.Modules.Identity.Persistence;
using SniperKOZA.Modules.Identity.Services;
using SniperKOZA.Shared.Contracts.Steam;

namespace SniperKOZA.Modules.Identity.Controllers;

[ApiController]
[Route("api/identity")]
[Tags("Identity - Auth")]
public sealed class AuthController(
    IdentityService identityService,
    JwtTokenService jwtService,
    IdentitySeeder seeder,
    IHostEnvironment environment,
    ISteamProfileResolver? steamProfileResolver = null) : ControllerBase
{
    private const string RefreshCookieName = "sniperkoza_refresh_token";

    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AuthResponse>> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await identityService.RegisterAsync(request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd rejestracji", detail: result.Error);
        }

        if (!string.IsNullOrEmpty(result.RefreshToken))
        {
            AppendRefreshCookie(result.RefreshToken);
        }

        return StatusCode(StatusCodes.Status201Created, result.Data);
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var result = await identityService.LoginAsync(request, ip, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd logowania", detail: result.Error);
        }

        if (!string.IsNullOrEmpty(result.RefreshToken))
        {
            AppendRefreshCookie(result.RefreshToken);
        }

        return Ok(await EnrichAuthAsync(result.Data, cancellationToken));
    }

    [HttpPost("login/totp")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponse>> LoginTotp(
        [FromBody] LoginTotpRequest request,
        CancellationToken cancellationToken)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var result = await identityService.LoginTotpAsync(request, ip, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd weryfikacji TOTP", detail: result.Error);
        }

        if (!string.IsNullOrEmpty(result.RefreshToken))
        {
            AppendRefreshCookie(result.RefreshToken);
        }

        return Ok(await EnrichAuthAsync(result.Data, cancellationToken));
    }

    [HttpPost("refresh")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(RefreshCookieName, out var refreshToken);
        var result = await identityService.RefreshAsync(refreshToken, cancellationToken);
        if (!result.Success)
        {
            DeleteRefreshCookie();
            return Problem(statusCode: result.StatusCode, title: "Błąd odświeżania sesji", detail: result.Error);
        }

        if (!string.IsNullOrEmpty(result.RefreshToken))
        {
            AppendRefreshCookie(result.RefreshToken);
        }

        return Ok(await EnrichAuthAsync(result.Data, cancellationToken));
    }

    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(RefreshCookieName, out var refreshToken);
        await identityService.LogoutAsync(refreshToken, cancellationToken);
        DeleteRefreshCookie();
        return NoContent();
    }

    [HttpPost("password-reset/request")]
    [ProducesResponseType(typeof(PasswordResetResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PasswordResetResponseDto>> RequestPasswordReset(
        [FromBody] PasswordResetRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await identityService.RequestPasswordResetAsync(
            request,
            environment.IsDevelopment(),
            cancellationToken);

        return Ok(result.Data);
    }

    [HttpPost("password-reset/confirm")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ConfirmPasswordReset(
        [FromBody] PasswordResetConfirmRequest request,
        CancellationToken cancellationToken)
    {
        var result = await identityService.ConfirmPasswordResetAsync(request, cancellationToken);
        if (!result.Success)
        {
            return Problem(statusCode: result.StatusCode, title: "Błąd resetu hasła", detail: result.Error);
        }

        DeleteRefreshCookie();
        return Ok(result.Data);
    }

    private async Task<AuthResponse?> EnrichAuthAsync(AuthResponse? response, CancellationToken cancellationToken)
    {
        if (response?.User?.SteamId64 is not string sid || steamProfileResolver is null)
        {
            return response;
        }

        var resolved = await steamProfileResolver.ResolveProfilesAsync([sid], cancellationToken);
        if (resolved.TryGetValue(sid, out var steam))
        {
            return response with
            {
                User = response.User with
                {
                    PersonaName = steam.PersonaName,
                    SteamAvatarUrl = steam.AvatarUrl
                }
            };
        }

        return response;
    }

    [HttpPost("seed")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SeedUsers(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return Problem(statusCode: 403, title: "Forbidden", detail: "Seeder dostępny tylko w trybie Development.");
        }

        var inserted = await seeder.SeedDemoUsersAsync(cancellationToken);
        return Ok(new { insertedUsers = inserted });
    }

    private void AppendRefreshCookie(string refreshToken)
    {
        Response.Cookies.Append(RefreshCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/api/identity",
            Expires = DateTimeOffset.UtcNow.AddDays(jwtService.RefreshTokenDays)
        });
    }

    private void DeleteRefreshCookie()
    {
        Response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/api/identity"
        });
    }
}
