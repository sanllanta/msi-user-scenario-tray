namespace UserScenarioTray.Ec;

/// <summary>
/// Abstraction over reading/writing single Embedded Controller (EC) bytes,
/// so the tray logic can be unit-tested and the transport (WMI) swapped out.
/// </summary>
internal interface IEcClient : IDisposable
{
    /// <summary>True when the MSI ACPI-WMI interface was found and is usable.</summary>
    bool IsSupported { get; }

    /// <summary>When <see cref="IsSupported"/> is false, a short reason for display.</summary>
    string? StatusMessage { get; }

    /// <summary>Reads a single byte from the given EC address.</summary>
    byte ReadByte(byte address);

    /// <summary>Writes a single byte to the given EC address. (Used by Milestone 2.)</summary>
    void WriteByte(byte address, byte value);
}
