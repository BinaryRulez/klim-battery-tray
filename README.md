# KLIM Battery Tray

[![Build & Release](https://github.com/BinaryRulez/klim-battery-tray/actions/workflows/build.yml/badge.svg)](https://github.com/BinaryRulez/klim-battery-tray/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/BinaryRulez/klim-battery-tray)](https://github.com/BinaryRulez/klim-battery-tray/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Shows the battery level of the **KLIM Blaze Pro** wireless mouse in the Windows notification area,
as a colored icon with the percentage — no need to open the KLIM software.

| Level | Icon |
|---|---|
| 70 % and above | black on green |
| 60 % | black on yellow |
| 50 % | black on orange |
| below 50 % | white on **blinking** red / yellow |
| unknown | white `?` on gray |

The Blaze Pro reports its level in steps of 10 %, like the official KLIM app.

## Install

**One command** (PowerShell, no administrator rights):

```powershell
irm https://github.com/BinaryRulez/klim-battery-tray/releases/latest/download/install.ps1 | iex
```

**Or** download `KlimBatteryTray.exe` from the [latest release](https://github.com/BinaryRulez/klim-battery-tray/releases/latest)
and double-click it. It installs itself, then runs in the notification area.

Either way, the app:

- installs for the current user in `%LOCALAPPDATA%\Programs\KlimBatteryTray` (no admin rights),
- starts with Windows,
- appears in **Settings › Apps › Installed apps** and in the Start menu,
- replaces any running copy (including the former PowerShell script version, whose refresh interval it keeps).

> **Windows 11:** new icons go to the `^` overflow menu. Drag the icon to the taskbar,
> or turn it on in *Settings › Personalization › Taskbar › Other system tray icons*.
>
> **SmartScreen:** the exe is not code-signed, so a browser download may show
> *“Windows protected your PC”* → *More info* → *Run anyway*. The PowerShell command
> verifies the SHA-256 checksum and does not trigger this warning.

Requirements: Windows 10 (1903 or later) or Windows 11. The app uses .NET Framework 4.8, which is part of Windows.

## Use

Right-click the icon:

| Menu item | What it does |
|---|---|
| Refresh now | Reads the battery immediately (double-click does the same). |
| Refresh interval: N s… | Free-text number of seconds between readings (2 – 86400). Remembered. |
| Language | System default, English or Français. Remembered. |
| Check for updates | Checks GitHub Releases. Click the notification to install the update. |
| Install update X.Y.Z | The same, later. Only there when an update has been found. |
| Check for updates automatically | Daily check, with a notification when a new version is out. On by default. |
| Diagnostic… | Lists all HID devices and what each battery reader sees (opens in Notepad). |
| Open configuration file | Advanced settings (`config.ini`), see below. |
| Project page (GitHub) | Opens this page. |
| Quit | Closes the app **and** stops it from starting with Windows. Start it again from the Start menu to re-enable. |

Hover the icon for the level and the time of the last reading. When the mouse sleeps, it does not answer:
the last known level stays displayed (marked *last known*) for up to 3 hours.

## Update

- From the tray menu: **Install update X.Y.Z**, or
- run the install command again, or
- download the new exe and double-click it.

The running version is closed and replaced; settings are kept.

## Uninstall

*Settings › Apps › Installed apps › KLIM Battery Tray › Uninstall* — or:

```powershell
& "$env:LOCALAPPDATA\Programs\KlimBatteryTray\KlimBatteryTray.exe" --uninstall
```

This removes the program, its Start menu shortcut, its autostart entry, its settings
(`HKCU\Software\KlimBatteryTray`) and its data folder (`%LOCALAPPDATA%\KlimBatteryTray`).

## Advanced configuration

`%LOCALAPPDATA%\KlimBatteryTray\config.ini` (menu › *Open configuration file*) is created with comments
on first run and re-read automatically. It lets you:

- target another receiver (`VendorId`, `ProductId`, `NameFilter`),
- tune the Compx protocol (`TimeoutMs`, `Multiplier` — use `1` for a mouse that reports percent),
- describe another receiver's protocol (`[Vendor]` section: request bytes, report, battery byte index),
- change how long the last known level is kept (`StaleMinutes`).

Delete the file to restore the defaults.

### Command line

```
KlimBatteryTray.exe                 install (if needed) and run
KlimBatteryTray.exe --install       install / repair silently, then run   (--no-launch: don't run)
KlimBatteryTray.exe --uninstall     uninstall                              (--quiet: no message)
KlimBatteryTray.exe --run           run from the current folder without installing
KlimBatteryTray.exe --demo          cycle through levels to preview the colors (no autostart)
KlimBatteryTray.exe --simulate 35   show a fixed level (no autostart)
KlimBatteryTray.exe --diag          write the diagnostic report and open it
KlimBatteryTray.exe --self-test     internal checks (used by CI)
```

## How it works

The Blaze Pro's 2.4 GHz receiver (*Compx 2.4G Wireless Receiver*, VID `260D`, PID `1026`) only reports the
battery when asked. The app sends the Compx command `08 04 … 49` and reads the answer; see
[docs/PROTOCOL.md](docs/PROTOCOL.md). If that fails it falls back to a configurable vendor protocol,
standard HID battery usages, then the Bluetooth battery level reported by Windows.

In wired mode the mouse is not seen through the receiver, so the icon may show `?`.

Logs: `%LOCALAPPDATA%\KlimBatteryTray\log.txt`.

## Build

The release exe is built by GitHub Actions ([workflow](.github/workflows/build.yml)) — nothing to build on your PC.
To build locally (Windows, macOS or Linux) with the [.NET SDK](https://dotnet.microsoft.com/download) 8 or later:

```
dotnet build src/KlimBatteryTray/KlimBatteryTray.csproj -c Release
src/KlimBatteryTray/bin/Release/net48/KlimBatteryTray.exe --self-test
```

### Project layout

```
src/KlimBatteryTray/
  Program.cs              command line: install, uninstall, run, demo, diagnostic, self-test
  AppInfo.cs, Log.cs      names, version, paths; log file
  Hid/                    Win32 HID access (enumeration, reports, overlapped reads)
  Battery/                battery readers: Compx, Vendor (config), standard HID, Bluetooth
  Config/                 config.ini (advanced) and registry settings (menu choices)
  Install/                per-user installer, autostart, Start menu shortcut, single instance, migration
  Update/                 GitHub Releases update check, download and SHA-256 verification
  UI/                     tray icon, colors, icon drawing, refresh-interval dialog
  Localization/           English and French texts
  Diagnostics/            diagnostic report
install.ps1               one-line installer (irm | iex)
```

### Releasing

1. Bump `<Version>` in [`Directory.Build.props`](Directory.Build.props) and add a section to [`CHANGELOG.md`](CHANGELOG.md).
2. Push to `main`. The workflow builds, self-tests, tags `vX.Y.Z` and publishes the release
   with `KlimBatteryTray.exe`, `install.ps1` and `SHA256SUMS.txt`.

### Adding a language

Add a dictionary in [`Localization/Strings.cs`](src/KlimBatteryTray/Localization/Strings.cs) and an entry in
`Supported`. The self-test fails if a text is missing in any language.

## Credits

The Compx battery command was documented by the [HaloBattery](https://github.com/HeyOkay/HaloBattery/pull/212)
and [vgn-batt](https://github.com/SurfRid3r/vgn-batt) projects.

This project is not affiliated with or endorsed by KLIM.

## License

[MIT](LICENSE) © 2026 BinaryRulez
