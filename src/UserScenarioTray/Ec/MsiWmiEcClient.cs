using System.Management;

namespace UserScenarioTray.Ec;

/// <summary>
/// Clean-room reader/writer for the MSI Embedded Controller RAM via the MSI ACPI-WMI
/// ("WMI2") interface. No third-party binary or kernel driver is used.
///
/// Interface details (verified against the Linux kernel driver
/// drivers/platform/x86/msi-wmi-platform.c and the decompiled MSI_ACPI MOF):
///
///   * Namespace : root\wmi
///   * Class     : MSI_ACPI   (GUID {ABBC0F6E-8EA1-11D1-00A0-C90629100000})
///   * Methods   : Get_Data (WmiMethodId 27) / Set_Data (WmiMethodId 28)
///   * Parameter : a Package_32 embedded object exposing "uint8 Bytes[32]".
///                 The firmware always requires a 32-byte input buffer.
///
/// Convention (matches the MsiEcRamEditor reference): for Get_Data, the input's
/// first byte is the EC address to read; the returned buffer's first byte is a
/// status flag (non-zero == success) and the second byte is the value at that
/// address. For Set_Data, Bytes[0] = address and Bytes[1] = value to write.
///
/// The exact output byte layout should be confirmed on your unit with the
/// scripts\Read-MsiUserScenario.ps1 spike (it dumps the whole 32-byte buffer).
///
/// The underlying ACPI control method is NOT thread-safe, so every call is
/// serialized through <see cref="_gate"/>.
/// </summary>
internal sealed class MsiWmiEcClient : IEcClient
{
    private const string ScopePath = @"\\.\root\wmi";
    private const string AcpiClassName = "MSI_ACPI";
    private const string PackageClassName = "Package_32";
    private const string BytesProperty = "Bytes";
    private const string DataParameter = "Data";
    private const string GetDataMethod = "Get_Data";
    private const string SetDataMethod = "Set_Data";
    private const int PackageLength = 32;

    private readonly object _gate = new();
    private readonly ManagementScope? _scope;
    private readonly ManagementObject? _acpi;

    public bool IsSupported { get; }

    public string? StatusMessage { get; }

    public MsiWmiEcClient()
    {
        try
        {
            _scope = new ManagementScope(ScopePath);
            _scope.Connect();

            _acpi = FindSingleInstance(_scope, AcpiClassName);
            if (_acpi is null)
            {
                IsSupported = false;
                StatusMessage = $"'{AcpiClassName}' WMI instance not found — this may not be a supported MSI laptop.";
            }
            else
            {
                IsSupported = true;
            }
        }
        catch (UnauthorizedAccessException)
        {
            IsSupported = false;
            StatusMessage = "Access denied — run the app as administrator.";
        }
        catch (ManagementException ex)
        {
            IsSupported = false;
            StatusMessage = $"WMI error while connecting: {ex.Message}";
        }
        catch (Exception ex)
        {
            IsSupported = false;
            StatusMessage = ex.Message;
        }
    }

    public byte ReadByte(byte address)
    {
        EnsureSupported();

        lock (_gate)
        {
            using ManagementBaseObject inParams = _acpi!.GetMethodParameters(GetDataMethod);
            using ManagementObject package = CreatePackage(address, value: null);
            inParams[DataParameter] = package;

            using ManagementBaseObject outParams = _acpi.InvokeMethod(GetDataMethod, inParams, null);
            byte[] result = ExtractBytes(outParams);

            if (result[0] == 0)
            {
                throw new EcAccessException($"EC read of 0x{address:X2} reported failure (status byte 0).");
            }

            return result[1];
        }
    }

    public void WriteByte(byte address, byte value)
    {
        EnsureSupported();

        lock (_gate)
        {
            using ManagementBaseObject inParams = _acpi!.GetMethodParameters(SetDataMethod);
            using ManagementObject package = CreatePackage(address, value);
            inParams[DataParameter] = package;

            using ManagementBaseObject outParams = _acpi.InvokeMethod(SetDataMethod, inParams, null);
            byte[] result = ExtractBytes(outParams);

            if (result[0] == 0)
            {
                throw new EcAccessException($"EC write of 0x{value:X2} to 0x{address:X2} reported failure (status byte 0).");
            }
        }
    }

    private static ManagementObject? FindSingleInstance(ManagementScope scope, string className)
    {
        using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery($"SELECT * FROM {className}"));
        foreach (ManagementBaseObject instance in searcher.Get())
        {
            return (ManagementObject)instance;
        }

        return null;
    }

    private ManagementObject CreatePackage(byte address, byte? value)
    {
        var packageClass = new ManagementClass(_scope, new ManagementPath(PackageClassName), null);
        ManagementObject package = packageClass.CreateInstance()
            ?? throw new EcAccessException($"Unable to create a '{PackageClassName}' WMI instance.");

        var bytes = new byte[PackageLength];
        bytes[0] = address;
        if (value.HasValue)
        {
            bytes[1] = value.Value;
        }

        package[BytesProperty] = bytes;
        return package;
    }

    private static byte[] ExtractBytes(ManagementBaseObject outParams)
    {
        if (outParams[DataParameter] is not ManagementBaseObject data)
        {
            throw new EcAccessException("WMI method returned no output package.");
        }

        try
        {
            if (data[BytesProperty] is not byte[] bytes)
            {
                throw new EcAccessException("Output package contained no byte buffer.");
            }

            if (bytes.Length < 2)
            {
                throw new EcAccessException($"Output package too short ({bytes.Length} bytes).");
            }

            return bytes;
        }
        finally
        {
            data.Dispose();
        }
    }

    private void EnsureSupported()
    {
        if (!IsSupported || _acpi is null)
        {
            throw new EcAccessException(StatusMessage ?? "MSI ACPI-WMI interface is unavailable.");
        }
    }

    public void Dispose()
    {
        _acpi?.Dispose();
    }
}
