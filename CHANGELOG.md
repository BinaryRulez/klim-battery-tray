# Changelog

All notable changes are listed here. The release workflow copies the section of each version
into its GitHub release notes. Versions follow [Semantic Versioning](https://semver.org/).

## [1.1.0] - 2026-12-27

### Changed
- Updates work the same way as in the other BinaryRulez apps. When one is found, click the notification to install it.
- Too late to click? *Install update x.y.z* stays in the right-click menu, next to *Check for updates*.
- If the update has been withdrawn in the meantime, a message says so and the menu entry goes away.

## [1.0.0] - 2026-12-06

First release as a standalone Windows application (it replaces the former `.bat` + PowerShell script, v1.0 – v1.6).

### Added
- Single self-installing `KlimBatteryTray.exe`: per-user install without admin rights, starts with Windows,
  listed in *Installed apps* and the Start menu, clean uninstall.
- One-line install and update: `irm https://github.com/BinaryRulez/klim-battery-tray/releases/latest/download/install.ps1 | iex`
  (SHA-256 verified).
- Updates from the tray menu, with an optional daily check.
- English and French interface, following the Windows language by default, switchable from the menu.
- Advanced settings in `config.ini` (device, Compx timeout and multiplier, vendor protocol, last-known delay).
- Automatic takeover from the PowerShell version: closes it, removes its autostart entry, keeps its refresh interval.

### Kept from the script version
- Battery level of the KLIM Blaze Pro through its Compx receiver (command `08 04 … 49`, level × 10),
  with fallbacks: configurable vendor protocol, standard HID battery, Bluetooth.
- Colors: ≥ 70 % black on green, ≥ 60 % black on yellow, ≥ 50 % black on orange,
  < 50 % white on blinking red/yellow, `?` on gray when unknown.
- Free-text refresh interval in seconds (2 – 86400), remembered.
- Last known level kept while the mouse sleeps; charging state in the tooltip.
- Diagnostic report of all HID devices; demo and fixed-level test modes.
- *Quit* also disables the start with Windows; starting again replaces a running copy.
- No console window or taskbar button.
