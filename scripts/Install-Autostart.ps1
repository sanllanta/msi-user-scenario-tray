<#
.SYNOPSIS
    Registers (or removes) a scheduled task that starts the MSI User Scenario tray
    app automatically at logon, elevated, WITHOUT a UAC prompt.

.DESCRIPTION
    The app needs administrator rights (to reach the EC via ACPI-WMI), so a normal
    Startup shortcut would prompt for UAC at every logon. A scheduled task with
    "Run with highest privileges" starts it elevated and silently instead.

.PARAMETER ExePath
    Full path to UserScenarioTray.exe. If omitted, the published exe is used,
    then the Release publish output, then the Debug build.

.PARAMETER Uninstall
    Remove the scheduled task instead of creating it.

.NOTES
    Run this in an ELEVATED PowerShell (Run as administrator).
#>
#Requires -RunAsAdministrator
[CmdletBinding()]
param(
    [string]$ExePath,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$taskName = 'MSI User Scenario Tray'

if ($Uninstall) {
    if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
        Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
        Write-Host "Removed scheduled task '$taskName'." -ForegroundColor Green
    }
    else {
        Write-Host "Scheduled task '$taskName' was not found." -ForegroundColor Yellow
    }
    return
}

$repo = Split-Path $PSScriptRoot -Parent
if (-not $ExePath) {
    $candidates = @(
        (Join-Path $repo 'publish\UserScenarioTray.exe'),
        (Join-Path $repo 'src\UserScenarioTray\bin\Release\net8.0-windows\win-x64\publish\UserScenarioTray.exe'),
        (Join-Path $repo 'src\UserScenarioTray\bin\Debug\net8.0-windows\UserScenarioTray.exe')
    )
    $ExePath = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $ExePath -or -not (Test-Path $ExePath)) {
    throw "Could not locate UserScenarioTray.exe. Build or publish first, or pass -ExePath 'C:\path\to\UserScenarioTray.exe'."
}
$ExePath = (Resolve-Path $ExePath).Path
$user = "{0}\{1}" -f $env:USERDOMAIN, $env:USERNAME

$action    = New-ScheduledTaskAction -Execute $ExePath
$trigger   = New-ScheduledTaskTrigger -AtLogOn -User $user
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
$settings  = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
    -StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero)

Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger `
    -Principal $principal -Settings $settings -Force | Out-Null

Write-Host "Registered scheduled task '$taskName'." -ForegroundColor Green
Write-Host "  Runs : $ExePath"
Write-Host "  When : at each logon, elevated (highest privileges), no UAC prompt."
Write-Host ""
Write-Host "Start it now with:  Start-ScheduledTask -TaskName '$taskName'"
Write-Host "Remove it with   :  .\Install-Autostart.ps1 -Uninstall"
