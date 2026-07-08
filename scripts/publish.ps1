<#
.SYNOPSIS
    Publishes UserScenarioTray as a single, self-contained .exe that runs on any
    Windows 10/11 x64 machine without the .NET runtime installed.

.PARAMETER Runtime
    RID to build for. Default: win-x64.

.PARAMETER OutDir
    Output folder. Default: <repo>\publish.

.NOTES
    No admin required to publish. The produced exe still elevates when run
    (its manifest requests administrator).
#>
[CmdletBinding()]
param(
    [string]$Runtime = 'win-x64',
    [string]$OutDir
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path $PSScriptRoot -Parent
$proj = Join-Path $repo 'src\UserScenarioTray\UserScenarioTray.csproj'
if (-not $OutDir) { $OutDir = Join-Path $repo 'publish' }

$publishArgs = @(
    'publish', $proj,
    '-c', 'Release',
    '-r', $Runtime,
    '--self-contained', 'true',
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:DebugType=none',
    '-o', $OutDir
)

Write-Host "Publishing single-file self-contained build ($Runtime)..." -ForegroundColor Cyan
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

$exe = Join-Path $OutDir 'UserScenarioTray.exe'
if (-not (Test-Path $exe)) { throw "Publish did not produce $exe" }

$sizeMb = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host ""
Write-Host ("Published: {0} ({1} MB)" -f $exe, $sizeMb) -ForegroundColor Green
Write-Host "Run it: right-click -> Run as administrator."
Write-Host "Start at logon (elevated, no UAC): run scripts\Install-Autostart.ps1 as administrator."
