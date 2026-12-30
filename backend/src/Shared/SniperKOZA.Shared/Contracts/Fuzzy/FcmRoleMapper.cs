namespace SniperKOZA.Shared.Contracts.Fuzzy;

/// <summary>
/// Mapuje 8 etykiet ról z modelu FCM (FastAPI fcm_bundle_k8.npz) na 5 ról kanonicznych używanych przez moduł LFG.
/// </summary>
public static class FcmRoleMapper
{
    public const string StarCarryHardEntry = "Star Carry / Hard Entry";
    public const string OpeningSpaceCreator = "Opening / Space-Creator";
    public const string FlashSupport = "Flash Support";
    public const string UtilitySpecialist = "Utility Specialist";
    public const string PassiveAnchorTrader = "Passive Anchor / Trader";
    public const string ClutchCloser = "Clutch Closer";
    public const string AimOnlyEcoPistol = "Aim-only / Eco-Pistol";
    public const string LowImpactStruggling = "Low-Impact / Struggling";

    private static readonly HashSet<string> CanonicalKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Entry", "Support", "Anchor", "AWPer", "IGL", "Flex"
    };

    /// <summary>
    /// Przekształca surowy rozkład przynależności FCM (8 ról z Pythona) na słownik ról kanonicznych dla LFG.
    /// Jeśli wejściowy słownik zawiera już klucze kanoniczne, zwraca go z zachowaniem ograniczenia [0, 1].
    /// </summary>
    public static Dictionary<string, double> ToCanonicalMemberships(
        IReadOnlyDictionary<string, double> rawMemberships,
        string? dominantWeaponRole = null)
    {
        var canonical = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (rawMemberships.Count == 0)
        {
            ApplyWeaponBonus(canonical, dominantWeaponRole);
            return canonical;
        }

        // Zachowanie kompatybilności wstecznej dla danych zapisanych już w kanonicznym formacie
        var hasModelRoleKeys = rawMemberships.Keys.Any(k => !CanonicalKeys.Contains(k));
        if (!hasModelRoleKeys)
        {
            foreach (var (key, value) in rawMemberships)
            {
                canonical[key] = Clamp01(value);
            }

            ApplyWeaponBonus(canonical, dominantWeaponRole);
            return canonical;
        }

        double Get(string key) =>
            rawMemberships.TryGetValue(key, out var val) ? Clamp01(val) : 0.0;

        var entryScore = Clamp01(
            Get(StarCarryHardEntry) +
            Get(OpeningSpaceCreator) +
            (Get(AimOnlyEcoPistol) * 0.5));

        var supportScore = Clamp01(
            Get(FlashSupport) +
            Get(UtilitySpecialist));

        var anchorScore = Clamp01(
            Get(PassiveAnchorTrader) +
            Get(ClutchCloser) +
            (Get(LowImpactStruggling) * 0.25));

        canonical["Entry"] = Math.Round(entryScore, 4);
        canonical["Support"] = Math.Round(supportScore, 4);
        canonical["Anchor"] = Math.Round(anchorScore, 4);

        var maxRaw = rawMemberships.Values.Max();
        canonical["Flex"] = Math.Round(Clamp01(maxRaw < 0.60 ? 1.0 - maxRaw * 0.5 : 1.0 - maxRaw), 4);

        ApplyWeaponBonus(canonical, dominantWeaponRole);
        return canonical;
    }

    private static void ApplyWeaponBonus(Dictionary<string, double> canonical, string? dominantWeaponRole)
    {
        if (string.Equals(dominantWeaponRole?.Trim(), "AWP", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(dominantWeaponRole?.Trim(), "AWPer", StringComparison.OrdinalIgnoreCase))
        {
            canonical["AWPer"] = Math.Max(canonical.GetValueOrDefault("AWPer"), 0.85);
        }
    }

    private static double Clamp01(double value) => Math.Clamp(value, 0.0, 1.0);
}
