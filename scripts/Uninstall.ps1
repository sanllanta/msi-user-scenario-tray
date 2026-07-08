<#
.SYNOPSIS
    Uninstalls the MSI User Scenario tray app.

.DESCRIPTION
    Performs a full cleanup of everything this project installs at runtime:
      1. Stops the tray app if it is running.
      2. Removes the "start at logon" scheduled task.
      3. (Optional) Deletes the published executable folder.

    It intentionally does NOT:
      - change MSI Center's current User Scenario (your last selection stays),
      - touch your MSI Center installation, or
      - uninstall the .NET SDK.

.PARAMETER RemoveFiles
    Also delete the published output folder produced by publish.ps1.

.PARAMETER PublishDir
    Folder to delete when -RemoveFiles is set. Default: <repo>\publish.

.NOTES
    Run in an ELEVATED PowerShell (Run as administrator) so it can stop the
    elevated process and remove the highest-privilege scheduled task.
#>
#Requires -RunAsAdministrator
[CmdletBinding()]
param(
    [switch]$RemoveFiles,
    [string]$PublishDir
)

$ErrorActionPreference = 'Stop'
$taskName = 'MSI User Scenario Tray'
$processName = 'UserScenarioTray'
$repo = Split-Path $PSScriptRoot -Parent

# 1) Stop the running app, if any.
$procs = @(Get-Process -Name $processName -ErrorAction SilentlyContinue)
if ($procs.Count -gt 0) {
    $procs | Stop-Process -Force
    Write-Host ("Stopped {0} running instance(s) of {1}." -f $procs.Count, $processName) -ForegroundColor Green
}
else {
    Write-Host "No running instance found." -ForegroundColor Yellow
}

# 2) Remove the autostart scheduled task.
if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
    Write-Host "Removed scheduled task '$taskName'." -ForegroundColor Green
}
else {
    Write-Host "Scheduled task '$taskName' was not found." -ForegroundColor Yellow
}

# 3) Optionally delete the published executable.
if ($RemoveFiles) {
    if (-not $PublishDir) { $PublishDir = Join-Path $repo 'publish' }
    if (Test-Path $PublishDir) {
        Remove-Item -Path $PublishDir -Recurse -Force
        Write-Host "Deleted published output: $PublishDir" -ForegroundColor Green
    }
    else {
        Write-Host "Publish folder not found: $PublishDir" -ForegroundColor Yellow
    }
}

Write-Host ""
Write-Host "Uninstall complete." -ForegroundColor Cyan
Write-Host "Your current MSI User Scenario was left unchanged (MSI Center's setting is untouched)."
if (-not $RemoveFiles) {
    Write-Host "To also delete the published exe, re-run with:  -RemoveFiles"
}
