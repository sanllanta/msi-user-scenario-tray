namespace UserScenarioTray.Scenarios;

/// <summary>
/// EC register addresses / values for the MSI Vector GP68 HX 12V
/// (EC firmware 15M1IMS1.11x, which matches msi-ec config CONF_G2_10 / "WMI2").
///
/// The shift-mode byte at 0xD2 is the primary indicator of the active User Scenario.
///
/// IMPORTANT: These values are taken from the msi-ec Linux driver and should be
/// confirmed on your own unit ("Phase A"): open RWEverything as admin, watch the EC
/// table, and switch scenarios in MSI Center to observe which addresses/values change.
/// </summary>
internal static class ScenarioMap
{
    // ---- EC register addresses ----------------------------------------------------

    /// <summary>Shift mode / User Scenario indicator.</summary>
    public const byte ShiftModeAddress = 0xD2;

    /// <summary>Super-battery state (mask 0x0F). Read for diagnostics / future refinement.</summary>
    public const byte SuperBatteryAddress = 0xEB;

    /// <summary>Low nibble at 0xEB that turns super battery on (0x0F) or off (0x00).</summary>
    public const byte SuperBatteryOnMask = 0x0F;

    /// <summary>Fan mode (auto/silent/advanced). Read for diagnostics / future refinement.</summary>
    public const byte FanModeAddress = 0xD4;

    // ---- Shift-mode values at 0xD2 ------------------------------------------------

    public const byte ShiftEco = 0xC2;
    public const byte ShiftComfort = 0xC1;
    public const byte ShiftSport = 0xC0;
    public const byte ShiftTurbo = 0xC4;

    // MSI Center's registry "Mode" value per scenario (captured via Phase A).
    // MSI Center reads these to display the active User Scenario.
    public const int McModeExtreme = 1;
    public const int McModeBalanced = 2;
    public const int McModeEcoSilent = 4;

    /// <summary>
    /// Maps the raw shift-mode byte (EC 0xD2) to a <see cref="UserScenario"/>.
    /// </summary>
    /// <remarks>
    /// This intentionally decides purely from the shift-mode byte, which is the
    /// definitive indicator for Milestone 1. To distinguish Eco Silent from Super
    /// Battery (both may report 0xC2), extend this using the super-battery byte
    /// (EC 0xEB, mask 0x0F) once the exact values are verified in Phase A.
    /// </remarks>
    public static UserScenario FromEc(byte shiftMode) => shiftMode switch
    {
        ShiftTurbo or ShiftSport => UserScenario.ExtremePerformance,
        ShiftComfort => UserScenario.Balanced,
        ShiftEco => UserScenario.EcoSilent,
        _ => UserScenario.Unknown,
    };

    /// <summary>Human-readable label for a scenario (matches MSI Center wording).</summary>
    public static string DisplayName(UserScenario scenario) => scenario switch
    {
        UserScenario.ExtremePerformance => "Extreme Performance",
        UserScenario.Balanced => "Balanced",
        UserScenario.EcoSilent => "Eco Silent",
        UserScenario.SuperBattery => "Super Battery",
        _ => "Unknown",
    };

    /// <summary>The EC register writes MSI Center performs for a switchable scenario.</summary>
    public readonly record struct ScenarioPreset(byte ShiftMode, bool SuperBattery, int McMode);

    /// <summary>
    /// Register presets captured from MSI Center on this unit (Phase A spike):
    ///   Extreme Performance : 0xD2=0xC4, super battery off, MSI Center Mode 1
    ///   Balanced            : 0xD2=0xC1, super battery off, MSI Center Mode 2
    ///   Eco Silent          : 0xD2=0xC2, super battery on,  MSI Center Mode 4
    /// Fan mode (0xD4) stays 0x0D (auto) for all three, so it is left untouched.
    /// </summary>
    public static bool TryGetPreset(UserScenario scenario, out ScenarioPreset preset)
    {
        switch (scenario)
        {
            case UserScenario.ExtremePerformance:
                preset = new ScenarioPreset(ShiftTurbo, SuperBattery: false, McModeExtreme);
                return true;
            case UserScenario.Balanced:
                preset = new ScenarioPreset(ShiftComfort, SuperBattery: false, McModeBalanced);
                return true;
            case UserScenario.EcoSilent:
                preset = new ScenarioPreset(ShiftEco, SuperBattery: true, McModeEcoSilent);
                return true;
            default:
                preset = default;
                return false;
        }
    }
}
