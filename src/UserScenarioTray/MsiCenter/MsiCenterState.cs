using Microsoft.Win32;

namespace UserScenarioTray.MsiCenter;

/// <summary>
/// Best-effort synchronization with MSI Center's own state.
///
/// MSI Center displays the active User Scenario from a registry value it owns
/// (the Embedded Controller is only an output it writes), so switching the EC
/// alone never updates its UI. Mirroring our selection into that value makes
/// MSI Center agree — live if its service watches the key, otherwise on relaunch.
///
/// The value lives in the 32-bit registry view:
///   HKLM\SOFTWARE\WOW6432Node\MSI\MSI Center\Component\Base Module\User Scenario
///     Mode   (DWORD) - selection used while on battery
///     ModeCH (DWORD) - selection used while on charger
///
/// Writing HKLM requires administrator rights (the app already elevates).
/// This is intentionally never fatal: EC switching is the primary function and
/// must succeed even if MSI Center is not installed.
/// </summary>
internal static class MsiCenterState
{
    private const string SubKeyPath =
        @"SOFTWARE\MSI\MSI Center\Component\Base Module\User Scenario";
    private const string ModeValueName = "Mode";
    private const string ModeOnChargerValueName = "ModeCH";

    /// <summary>
    /// Mirrors the selected scenario's <paramref name="mode"/> into MSI Center's
    /// registry for both power sources. Returns true if the value was written.
    /// Never throws.
    /// </summary>
    public static bool TrySetMode(int mode)
    {
        try
        {
            // MSI Center is a 32-bit app; its keys live under the WOW6432Node view.
            // Using RegistryView.Registry32 addresses it correctly from any process bitness.
            using RegistryKey baseKey =
                RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using RegistryKey? key = baseKey.OpenSubKey(SubKeyPath, writable: true);
            if (key is null)
            {
                return false; // MSI Center not installed / key missing.
            }

            key.SetValue(ModeValueName, mode, RegistryValueKind.DWord);
            key.SetValue(ModeOnChargerValueName, mode, RegistryValueKind.DWord);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
