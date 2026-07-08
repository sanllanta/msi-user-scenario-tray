namespace UserScenarioTray.Ec;

/// <summary>Raised when an EC read/write via the MSI ACPI-WMI interface fails.</summary>
internal sealed class EcAccessException : Exception
{
    public EcAccessException(string message)
        : base(message)
    {
    }

    public EcAccessException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
