<#
.SYNOPSIS
    Reads the MSI User Scenario (and related EC bytes) via the ACPI-WMI "WMI2"
    interface, without any driver. Use it to VERIFY the interface and the exact
    output byte layout on your unit before trusting the tray app ("Phase A / spike").

.DESCRIPTION
    Mirrors what src\UserScenarioTray\Ec\MsiWmiEcClient.cs does:
      * root\wmi -> MSI_ACPI -> Get_Data (WmiMethodId 27)
      * passes a 32-byte Package_32 whose Bytes[0] is the EC address
      * prints the FULL 32-byte response so you can confirm where the status
        flag and value actually land (expected: Bytes[0]=status, Bytes[1]=value).

    Then switch scenarios in MSI Center and re-run to build the definitive
    value -> scenario table for the Vector GP68 HX 12V.

.NOTES
    Must be run in an ELEVATED PowerShell (Run as administrator).
    Read-only: this script never calls Set_Data.
#>

#Requires -RunAsAdministrator

$ErrorActionPreference = 'Stop'

# EC addresses for CONF_G2_10 (firmware 15M1IMS1.11x).
$ShiftModeAddress    = 0xD2  # active User Scenario / shift mode
$SuperBatteryAddress = 0xEB  # super-battery state (mask 0x0F)
$FanModeAddress      = 0xD4  # fan mode

function Connect-MsiAcpi {
    $scope = New-Object System.Management.ManagementScope('\\.\root\wmi')
    $scope.Connect()

    $searcher = New-Object System.Management.ManagementObjectSearcher(
        $scope, (New-Object System.Management.ObjectQuery('SELECT * FROM MSI_ACPI')))
    $acpi = $searcher.Get() | Select-Object -First 1
    if ($null -eq $acpi) {
        throw "MSI_ACPI WMI instance not found. This machine may not expose the MSI WMI2 interface."
    }

    return [pscustomobject]@{ Scope = $scope; Acpi = $acpi }
}

function Read-EcByte {
    param(
        [Parameter(Mandatory)] $Context,
        [Parameter(Mandatory)] [byte] $Address
    )

    $inParams = $Context.Acpi.GetMethodParameters('Get_Data')

    $packageClass = New-Object System.Management.ManagementClass(
        $Context.Scope, (New-Object System.Management.ManagementPath('Package_32')), $null)
    $package = $packageClass.CreateInstance()

    $bytes = New-Object 'byte[]' 32
    $bytes[0] = $Address
    # Use SetPropertyValue (a direct .NET call) rather than the $obj['Name']
    # indexer: the indexer wraps the value in a PSObject that the WMI layer
    # cannot cast to System.Array, whereas method calls unwrap arguments.
    $package.SetPropertyValue('Bytes', $bytes)
    $inParams.SetPropertyValue('Data', $package)

    $out = $Context.Acpi.InvokeMethod('Get_Data', $inParams, $null)

    # PowerShell auto-wraps embedded WMI objects in PSObject. The `-is [PSObject]`
    # test is unreliable (it unwraps before testing), so unwrap unconditionally via
    # `.psobject.BaseObject`, which returns the raw object whether wrapped or not.
    $out = $out.psobject.BaseObject

    $propNames = @($out.Properties | ForEach-Object { $_.Name })
    if ($propNames -notcontains 'Data') {
        throw "Get_Data returned no 'Data' package. Output properties were: $($propNames -join ', ')"
    }

    $data = $out.Properties['Data'].Value.psobject.BaseObject
    $raw = $data.Properties['Bytes'].Value.psobject.BaseObject

    if ($raw -is [byte[]]) { return ,$raw }

    # Fallback: coerce an enumerable of (possibly wrapped) values into a byte[].
    $list = New-Object System.Collections.Generic.List[byte]
    foreach ($item in @($raw)) { $list.Add([byte] $item.psobject.BaseObject) }
    return ,$list.ToArray()
}

function Format-HexBytes($bytes, $count = 8) {
    ($bytes[0..($count - 1)] | ForEach-Object { '{0:X2}' -f $_ }) -join ' '
}

$ctx = Connect-MsiAcpi
Write-Host "Connected to MSI_ACPI (root\wmi).`n" -ForegroundColor Green

foreach ($entry in @(
        @{ Name = 'Shift mode (User Scenario)'; Addr = $ShiftModeAddress },
        @{ Name = 'Super battery';              Addr = $SuperBatteryAddress },
        @{ Name = 'Fan mode';                   Addr = $FanModeAddress })) {

    $resp   = Read-EcByte -Context $ctx -Address $entry.Addr
    $status = $resp[0]
    $value  = $resp[1]

    Write-Host ("{0,-28} EC 0x{1:X2}" -f $entry.Name, $entry.Addr)
    Write-Host ("    raw[0..7] : {0}" -f (Format-HexBytes $resp))
    Write-Host ("    status    : 0x{0:X2} ({1})" -f $status, ($(if ($status -ne 0) { 'OK' } else { 'FAILED' })))
    Write-Host ("    value     : 0x{0:X2}`n" -f $value)
}

# Interpret the raw bytes the same way the tray app does.
$shift        = (Read-EcByte -Context $ctx -Address $ShiftModeAddress)[1]
$superBattery = (Read-EcByte -Context $ctx -Address $SuperBatteryAddress)[1]
$fan          = (Read-EcByte -Context $ctx -Address $FanModeAddress)[1]

$scenario = switch ($shift) {
    0xC4 { 'Extreme Performance' }
    0xC0 { 'Extreme Performance' }
    0xC1 { 'Balanced' }
    0xC2 { 'Eco Silent' }
    default { "Unknown (0x{0:X2})" -f $shift }
}
$superOn = (($superBattery -band 0x0F) -eq 0x0F)
$fanName = switch ($fan) {
    0x0D { 'auto' }
    0x1D { 'silent' }
    0x4D { 'basic' }
    0x8D { 'advanced' }
    default { "unknown (0x{0:X2})" -f $fan }
}

Write-Host ""
Write-Host ("Active User Scenario : {0}" -f $scenario) -ForegroundColor Cyan
Write-Host ("Super battery        : {0}" -f ($(if ($superOn) { 'ON' } else { 'off' })))
Write-Host ("Fan mode             : {0}" -f $fanName)

# MSI Center's own persisted scenario state (registry) - this is what its UI reads.
$mcKey = 'HKLM:\SOFTWARE\WOW6432Node\MSI\MSI Center\Component\Base Module\User Scenario'
$mcMode = '?'; $mcModeCh = '?'
try {
    $mc = Get-ItemProperty -Path $mcKey -ErrorAction Stop
    $mcMode = $mc.Mode
    $mcModeCh = $mc.ModeCH
} catch { }
Write-Host ("MSI Center Mode      : {0}  (ModeCH={1})" -f $mcMode, $mcModeCh) -ForegroundColor Magenta

Write-Host ""
Write-Host ("Summary -> 0xD2={0:X2}  0xEB={1:X2}  0xD4={2:X2}  MC.Mode={3}  ({4})" -f $shift, $superBattery, $fan, $mcMode, $scenario) -ForegroundColor Yellow
