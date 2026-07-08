namespace UserScenarioTray.Scenarios;

/// <summary>
/// The MSI Center "User Scenario" presets, as shown to the user.
/// </summary>
public enum UserScenario
{
    /// <summary>The current EC value did not match any known scenario.</summary>
    Unknown = 0,

    /// <summary>Extreme Performance (turbo shift mode).</summary>
    ExtremePerformance,

    /// <summary>Balanced (comfort shift mode).</summary>
    Balanced,

    /// <summary>Eco Silent (eco shift mode).</summary>
    EcoSilent,

    /// <summary>Super Battery (eco shift mode with super-battery enabled).</summary>
    SuperBattery,
}
