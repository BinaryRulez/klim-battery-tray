<#
.SYNOPSIS
    Installs or updates KLIM Battery Tray for the current user (no administrator rights).

.DESCRIPTION
    irm https://github.com/BinaryRulez/klim-battery-tray/releases/latest/download/install.ps1 | iex

    Downloads the latest KlimBatteryTray.exe from GitHub Releases, checks its SHA-256 against
    SHA256SUMS.txt and runs it with --install: it copies itself to
    %LOCALAPPDATA%\Programs\KlimBatteryTray, registers in "Installed apps", starts with Windows,
    closes any running copy (update) and starts in the notification area.
    Running the same command again updates to the latest version.
#>
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # much faster Invoke-WebRequest on Windows PowerShell 5.1

$repo = 'BinaryRulez/klim-battery-tray'
$exeName = 'KlimBatteryTray.exe'
$base = "https://github.com/$repo/releases/latest/download"

[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$work = Join-Path ([IO.Path]::GetTempPath()) ('KlimBatteryTray-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    $exe = Join-Path $work $exeName
    $sumsFile = Join-Path $work 'SHA256SUMS.txt'

    Write-Host "Downloading KLIM Battery Tray from github.com/$repo ..."
    Invoke-WebRequest -UseBasicParsing -Uri "$base/$exeName" -OutFile $exe
    Invoke-WebRequest -UseBasicParsing -Uri "$base/SHA256SUMS.txt" -OutFile $sumsFile

    $expected = $null
    foreach ($line in Get-Content -LiteralPath $sumsFile) {
        $parts = $line.Trim() -split '\s+\*?'
        if ($parts.Count -ge 2 -and $parts[-1] -eq $exeName) { $expected = $parts[0] }
    }
    $actual = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
    if (-not $expected -or $actual -ne $expected.ToUpperInvariant()) {
        throw "Checksum mismatch for $exeName (expected $expected, got $actual). Installation cancelled."
    }

    Unblock-File -LiteralPath $exe
    Write-Host 'Installing ...'
    # WaitForExit() waits for the installer only, not for the tray app it starts.
    $process = Start-Process -FilePath $exe -ArgumentList '--install' -PassThru
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) {
        throw "The installer failed (exit code $($process.ExitCode)). See $env:LOCALAPPDATA\KlimBatteryTray\log.txt"
    }

    $installed = Join-Path $env:LOCALAPPDATA "Programs\KlimBatteryTray\$exeName"
    $version = (Get-Item -LiteralPath $installed).VersionInfo.ProductVersion
    Write-Host "KLIM Battery Tray $version is installed and running in the notification area." -ForegroundColor Green
    Write-Host 'Tip (Windows 11): drag the icon from the "^" overflow menu to the taskbar to keep it visible.'
}
finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
