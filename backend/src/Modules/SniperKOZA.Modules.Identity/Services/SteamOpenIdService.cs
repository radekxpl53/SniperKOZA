using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace SniperKOZA.Modules.Identity.Services;

public sealed partial class SteamOpenIdService(
    HttpClient httpClient,
    ILogger<SteamOpenIdService> logger)
{
    public const string OpenIdEndpoint = "https://steamcommunity.com/openid/login";
    public const string OpenIdNamespace = "http://specs.openid.net/auth/2.0";
    public const string IdentifierSelect = "http://specs.openid.net/auth/2.0/identifier_select";

    public string BuildLoginRedirectUrl(string callbackUrl, string state, string safeReturnPath)
    {
        var returnTo = $"{callbackUrl}?state={Uri.EscapeDataString(state)}&returnUrl={Uri.EscapeDataString(safeReturnPath)}";
        var callbackUri = new Uri(callbackUrl);
        var realm = $"{callbackUri.Scheme}://{callbackUri.Authority}/";

        var query = new Dictionary<string, string>
        {
            ["openid.ns"] = OpenIdNamespace,
            ["openid.mode"] = "checkid_setup",
            ["openid.return_to"] = returnTo,
            ["openid.realm"] = realm,
            ["openid.identity"] = IdentifierSelect,
            ["openid.claimed_id"] = IdentifierSelect
        };

        var qs = string.Join("&", query.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        return $"{OpenIdEndpoint}?{qs}";
    }

    public string SanitizeReturnPath(string? returnUrl, string frontendBaseUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            return "/matches";
        }

        var trimmed = returnUrl.Trim();
        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//") && !trimmed.Contains('\\'))
        {
            return trimmed;
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var candidate)
            && Uri.TryCreate(frontendBaseUrl, UriKind.Absolute, out var allowedBase)
            && string.Equals(candidate.Scheme, allowedBase.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(candidate.Authority, allowedBase.Authority, StringComparison.OrdinalIgnoreCase))
        {
            return candidate.PathAndQuery;
        }

        return "/matches";
    }

    public async Task<string?> VerifyCallbackAsync(
        IReadOnlyDictionary<string, string> queryParams,
        CancellationToken cancellationToken = default)
    {
        if (!queryParams.TryGetValue("openid.mode", out var mode)
            || !string.Equals(mode, "id_res", StringComparison.Ordinal))
        {
            return null;
        }

        if (!queryParams.TryGetValue("openid.claimed_id", out var claimedId))
        {
            return null;
        }

        var match = ClaimedIdRegex().Match(claimedId.Trim());
        if (!match.Success)
        {
            return null;
        }

        var steamId64 = match.Groups[1].Value;

        // Odsyłamy wszystkie parametry openid.* z mode=check_authentication do Steam
        var verifyFields = new List<KeyValuePair<string, string>>();
        foreach (var (key, value) in queryParams)
        {
            if (!key.StartsWith("openid.", StringComparison.Ordinal))
            {
                continue;
            }

            verifyFields.Add(string.Equals(key, "openid.mode", StringComparison.Ordinal)
                ? new KeyValuePair<string, string>(key, "check_authentication")
                : new KeyValuePair<string, string>(key, value));
        }

        try
        {
            using var content = new FormUrlEncodedContent(verifyFields);
            using var response = await httpClient.PostAsync(OpenIdEndpoint, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Steam OpenID check_authentication zwrocilo HTTP {StatusCode}.", (int)response.StatusCode);
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var isValid = body
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(line => string.Equals(line, "is_valid:true", StringComparison.Ordinal));

            return isValid ? steamId64 : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Nie udalo sie zweryfikowac podpisu Steam OpenID.");
            return null;
        }
    }

    public static string? ExtractSteamIdFromClaimedId(string? claimedId)
    {
        if (string.IsNullOrWhiteSpace(claimedId))
        {
            return null;
        }

        var match = ClaimedIdRegex().Match(claimedId.Trim());
        return match.Success ? match.Groups[1].Value : null;
    }

    public static IReadOnlyDictionary<string, string> ToDictionary(IQueryCollection query)
    {
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kv in query)
        {
            dict[kv.Key] = kv.Value.ToString();
        }
        return dict;
    }

    [GeneratedRegex(@"^https?://steamcommunity\.com/openid/id/(7656119\d{10})$")]
    private static partial Regex ClaimedIdRegex();
}
