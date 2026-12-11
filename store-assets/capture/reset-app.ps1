<#
Put ChatMixr back to the session's starting state in one listing language, then start it (ASCII only;
the guest's Windows PowerShell 5.1 reads a file without a byte order mark as ANSI).

Every language is captured in the same throwaway session, so whatever one language's capture changed
(a slider moved, a device reordered or hidden) would otherwise show in the next. Run in the desktop
session through app_test_run, which passes arguments:
app_test_run '& C:\apptest\reset-app.ps1 -Locale de-DE'.

- -Snapshot (session-setup.sh, once): copies the capture demo's fixture (C:\apptest\capture-demo.json)
  into ChatMixr's data folder, starts ChatMixr so it finds the demo's devices and writes its settings,
  stops it, and keeps that settings.json as C:\apptest\settings.snapshot.json.
- -Locale (capture-locale.sh, per language): stops ChatMixr, restores settings.json from the snapshot
  with Language set to the locale, so the app's language never depends on Windows' language list, and
  starts it again.

The snapshot is ChatMixr's first-run settings for the demo's devices, so each restore also undoes any
of ChatMixr's own settings (sliders, device order, hidden devices) made before it; shots.ps1 sets the
scenes' own after the reset. The fixture stays in the data folder, and ChatMixr reads it at every start,
so every language shows the same fake devices; the real ones in the guest are never listed or changed.

ChatMixr is stopped with Stop-Process. With the demo on it never writes volume-baselines.json, so there
is nothing to put back at the next start.
#>
param(
    # The listing locale, such as de-DE: the app's language for this capture.
    [string]$Locale,

    # Take the starting state instead of restoring it.
    [switch]$Snapshot
)
$ErrorActionPreference = 'Stop'

if (-not $Snapshot -and -not $Locale) { throw 'Pass -Locale <locale> or -Snapshot' }

# The dev and Store packages have different identity names; both contain ChatMixr.
$pkg = Get-AppxPackage '*ChatMixr*' | Select-Object -First 1
if (-not $pkg) { throw 'ChatMixr is not installed' }
$aumid = "$($pkg.PackageFamilyName)!App"
$dataDir = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalCache\Roaming\ChatMixr"
$settingsFile = Join-Path $dataDir 'settings.json'
$snapshotFile = 'C:\apptest\settings.snapshot.json'
$fixtureFile = 'C:\apptest\capture-demo.json'
$utf8 = New-Object Text.UTF8Encoding $false

<# Stop ChatMixr if it runs (Start with Windows starts it at every sign-in) and wait until it is gone. #>
function Stop-App {
    Get-Process ChatMixr -ErrorAction SilentlyContinue | Stop-Process -Force
    for ($i = 0; $i -lt 20 -and (Get-Process ChatMixr -ErrorAction SilentlyContinue); $i++) {
        Start-Sleep -Milliseconds 500
    }
    if (Get-Process ChatMixr -ErrorAction SilentlyContinue) { throw 'ChatMixr did not stop' }
}

<# Start ChatMixr through its package and give it time to find the devices and draw its tray icon. #>
function Start-App {
    Start-Process "shell:AppsFolder\$aumid"
    Start-Sleep -Seconds 8
    if (-not (Get-Process ChatMixr -ErrorAction SilentlyContinue)) { throw 'ChatMixr did not start' }
}

<#
Write settings.json from the snapshot with Language set to $Locale. A missing snapshot means the setup
hook did not run, so the capture would show whatever state the guest happens to be in: stop instead.
#>
function Restore-Settings {
    if (-not (Test-Path $snapshotFile)) { throw "No $snapshotFile; run reset-app.ps1 -Snapshot first" }
    $settings = [IO.File]::ReadAllText($snapshotFile, $utf8) | ConvertFrom-Json
    $settings | Add-Member -NotePropertyName Language -NotePropertyValue $Locale -Force
    New-Item $dataDir -ItemType Directory -Force | Out-Null
    [IO.File]::WriteAllText($settingsFile, ($settings | ConvertTo-Json -Depth 10), $utf8)
}

<#
Put the capture demo's fixture in the data folder, which does not exist before ChatMixr's first start.
ChatMixr reads it only as it starts, so this must come before Start-App; without it the screenshots would
show the guest's own sound devices, so stop instead.
#>
function Install-Fixture {
    if (-not (Test-Path $fixtureFile)) { throw "No $fixtureFile; session-setup.sh copies it in" }
    New-Item $dataDir -ItemType Directory -Force | Out-Null
    Copy-Item $fixtureFile (Join-Path $dataDir 'capture-demo.json') -Force
    "fixture: $(Join-Path $dataDir 'capture-demo.json')"
}

if ($Snapshot) {
    Stop-App
    Install-Fixture
    Start-App
    Stop-App
    if (Test-Path $settingsFile) {
        Copy-Item $settingsFile $snapshotFile -Force
    }
    else {
        # The current schema version is the count of SettingsMigrations.Steps (1), so the app does not
        # treat this file as an old one to upgrade.
        [IO.File]::WriteAllText($snapshotFile, '{ "SchemaVersion": 1 }', $utf8)
    }
    "snapshot: $snapshotFile"
}
else {
    Stop-App
    Restore-Settings
    Start-App
    "ChatMixr started in $Locale"
}
