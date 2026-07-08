# MSI User Scenario Tray

A lightweight Windows system‑tray app that shows the **active MSI "User Scenario"** (performance profile) and lets you **switch it from the tray** — without opening MSI Center.

Built and tested on an **MSI Vector GP68 HX 12V**. It talks to the same MSI **ACPI‑WMI** interface MSI Center uses, so it needs **no kernel driver** and bundles no third‑party binaries.

> Switching scenarios in MSI Center works, but the app takes a while to open. This tray app makes the same switch instant.

## Features

- Tray icon + tooltip showing the current scenario (**Extreme Performance / Balanced / Eco Silent**).
- One‑click switching from the right‑click menu (writes the Embedded Controller directly).
- **MSI Center stays in sync** — the app mirrors your selection into MSI Center's own state, so its UI shows the right scenario on next launch.
- **Instant updates** — subscribes to MSI's firmware event (`MSI_Event`) so hardware‑hotkey changes reflect immediately, with a short poll as a fallback.
- Single, self‑contained `.exe` and an elevated “start at logon” installer.

## Supported hardware

Developed for the **MSI Vector GP68 HX 12V** (EC firmware `15M1IMS1.11x`, which matches the [`msi-ec`](https://github.com/BeardOverflow/msi-ec) `CONF_G2_10` / “WMI2” profile — Intel 12th gen).

Other MSI laptops may use **different EC registers and values**. See [Adapting to other models](#adapting-to-other-models).

## How it works

MSI exposes an ACPI‑WMI interface in the `root\wmi` namespace via the `MSI_ACPI` class
(GUID `{ABBC0F6E-8EA1-11D1-00A0-C90629100000}`). The app calls its `Get_Data` / `Set_Data`
methods (each takes a 32‑byte `Package_32`) to read and write single Embedded Controller (EC)
bytes. This requires **administrator** rights.

On the GP68 HX 12V, the User Scenario is stored in these EC registers:

| Register | Meaning | Extreme | Balanced | Eco Silent |
|---|---|:---:|:---:|:---:|
| `0xD2` | Shift mode | `0xC4` | `0xC1` | `0xC2` |
| `0xEB` | Super battery (low nibble) | `0x00` | `0x00` | `0x0F` |
| `0xD4` | Fan mode | `0x0D` (auto) | `0x0D` | `0x0D` |

MSI Center itself reads the *displayed* scenario from the registry, not the EC, so the app also
writes MSI Center's value at
`HKLM\SOFTWARE\WOW6432Node\MSI\MSI Center\Component\Base Module\User Scenario` →
`Mode` / `ModeCH` (DWORD): **Extreme = 1, Balanced = 2, Eco Silent = 4**. MSI Center then shows
the correct scenario the next time it is opened.

## Requirements

- Windows 10 / 11 (x64).
- **Administrator** rights (the app is manifested to elevate; needed for EC access).
- MSI Center installed is optional — the switch works without it, but the registry sync only
  matters if you also use MSI Center.

> The `.exe` is unsigned, so Windows SmartScreen may warn on first run (More info → Run anyway).

## Install & run

**Option A — build a single self‑contained exe**

```powershell
# from the repo root
powershell -ExecutionPolicy Bypass -File .\scripts\publish.ps1
```

This produces `publish\UserScenarioTray.exe` (self‑contained; no .NET install required).
Right‑click it → **Run as administrator**.

**Option B — run from a Debug build**

```powershell
dotnet build UserScenarioTray.sln -c Debug
# then run src\UserScenarioTray\bin\Debug\net8.0-windows\UserScenarioTray.exe as administrator
```

### Start at logon (elevated, no UAC prompt)

Because the app needs admin rights, a normal Startup shortcut would prompt for UAC every login.
Instead, register a scheduled task (run in an **elevated** PowerShell):

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Install-Autostart.ps1
```

- Start it now: `Start-ScheduledTask -TaskName 'MSI User Scenario Tray'`
- Point it at a specific exe: `-ExePath "C:\Tools\UserScenarioTray\UserScenarioTray.exe"`

### Uninstall

```powershell
# elevated PowerShell
powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall.ps1            # stop app + remove task
powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall.ps1 -RemoveFiles   # also delete publish\
```

Uninstalling leaves your current scenario and MSI Center untouched.

## Scripts

| Script | Purpose |
|---|---|
| [`scripts/publish.ps1`](scripts/publish.ps1) | Build the single self‑contained `.exe`. |
| [`scripts/Install-Autostart.ps1`](scripts/Install-Autostart.ps1) | Start at logon, elevated, no UAC prompt. |
| [`scripts/Uninstall.ps1`](scripts/Uninstall.ps1) | Stop the app, remove the task, optional file cleanup. |
| [`scripts/Read-MsiUserScenario.ps1`](scripts/Read-MsiUserScenario.ps1) | Diagnostic reader for the EC bytes + MSI Center `Mode` (run elevated). |

## Building from source

```powershell
dotnet build UserScenarioTray.sln       # compile
dotnet test  UserScenarioTray.sln       # run unit tests (scenario mapping / presets)
```

Requires the .NET 8 SDK. The solution has two projects: the WinForms app
(`src/UserScenarioTray`) and its tests (`tests/UserScenarioTray.Tests`).

## Adapting to other models

The register addresses/values above were captured on a GP68 HX 12V. On another MSI laptop:

1. Run [`scripts/Read-MsiUserScenario.ps1`](scripts/Read-MsiUserScenario.ps1) in an **elevated**
   PowerShell while switching scenarios in MSI Center, and note how `0xD2` / `0xEB` / `0xD4` and
   `MC.Mode` change per scenario.
2. Update the values in
   [`src/UserScenarioTray/Scenarios/ScenarioMap.cs`](src/UserScenarioTray/Scenarios/ScenarioMap.cs)
   accordingly.

The [`msi-ec`](https://github.com/BeardOverflow/msi-ec) project lists the EC layout for many MSI models.

## Safety & disclaimer

This tool writes directly to your laptop's Embedded Controller. The values it writes were captured
from **your own MSI Center** on a supported model, and are reversible (switch back at any time).
Still, **use at your own risk** — writing unexpected values to the EC on unsupported hardware can be
harmful. The authors are not responsible for any damage.

## Credits

Reverse‑engineering of the MSI EC layout and ACPI‑WMI interface builds on the excellent work of:

- [**msi-ec**](https://github.com/BeardOverflow/msi-ec) — MSI EC register maps and the WMI1/WMI2
  interface documentation (see discussions [#98](https://github.com/BeardOverflow/msi-ec/discussions/98)
  and [#108](https://github.com/BeardOverflow/msi-ec/issues/108)).
- [**MControlCenter**](https://github.com/dmitry-s93/MControlCenter) — Linux MSI settings app.
- [**MsiEcRamEditor**](https://github.com/timschneeb/MsiEcRamEditor) — reference for reading MSI EC
  RAM via ACPI‑WMI on Windows.
- The Linux kernel's `msi-wmi-platform.c` (Armin Wolf) — authoritative WMI method definitions.

## Built with AI

This project was created with the help of **AI (GitHub Copilot)**.

## License

[MIT](LICENSE) © 2026 sanllanta
