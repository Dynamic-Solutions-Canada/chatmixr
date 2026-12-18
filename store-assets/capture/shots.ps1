<#
ChatMixr Store captures, one listing locale per run (ASCII only; the guest's Windows PowerShell 5.1 reads
a file without a byte order mark as ANSI).

Run in the guest's desktop session with the windows-build-tools app-test helpers, after
screenshot-desktop.ps1 -Mode Prepare, with Windows already in the locale's display language and ChatMixr
reset for it (reset-app.ps1 -Locale, which needs the capture demo's fixture in the data folder).
app_test_ui passes no arguments, so run it through app_test_run, which does:
app_test_run '& C:\apptest\shots.ps1 -Locale de-DE'. capture-locale.sh runs both once per language
(store-assets/README.md, "Screenshots", has every step). Saves the six raw captures to
C:\apptest\out\<Locale>\, named as in store-assets/manifest.json, each with the .json sidecar the kit's
renderer crops by, and ends with "capture finished: <Locale>"; a run that stops early never prints it.

The hardware is the capture demo's (capture-demo.json): the Arctis Nova 7X headset with its wheel and
64% battery, Speakers (Creative Pebble V3) and LG TV, with Discord and Edge playing. Device and program
names are product names, the same in every language, so there is no per-locale fixture. What the demo
doesn't hold is ChatMixr's own state, which this script writes into settings.json before starting the
app: the two sliders, the mix shortcuts (on, for the Settings scene and the mix popup) and the language.

Every element is found by its automation ID, WinUI's own ID for the built-in Settings item, the popup's
fixed window title or the tray tooltip's product name, never by translated text, so one script captures
every language. Lengths are written in logical pixels (the 1920 x 1080 desktop) and multiplied by the
display scale, because UI Automation, the cursor and the window helpers all work in physical pixels.

Written December 11, 2026; ran end to end in the VM on December 18, 2026 (the Game Bar scene added).
#>
param(
    # The listing locale to capture, such as de-DE: the output folder, and the app's language.
    [Parameter(Mandatory)] [string]$Locale,

    # How the app gets its language. System (the default) leaves it on "Use system setting", which the
    # Settings scene's alt text describes, and stops unless Windows is already in $Locale. Locale sets the
    # app's own language to $Locale instead, so the Settings page names that language.
    [ValidateSet('System', 'Locale')] [string]$AppLanguage = 'System',

    # The display scale the guest runs at, in percent. Store captures use 200 (3840 x 2160).
    [ValidateSet(100, 200)] [int]$DisplayScale = 200
)
$ErrorActionPreference = 'Stop'
. C:\apptest\ui-lib.ps1

# ---- The scenes' state ---------------------------------------------------------------------------------

# The slider positions the committed set shows, keyed by the fixture's device ids: Speakers toward game,
# LG TV toward chat. The headset has no entry: its wheel sets its mix (game 80, chat 100 in the fixture).
$SliderPositions = [ordered]@{ 'demo-speakers' = -38; 'demo-tv' = 28 }
$HeadsetId = 'demo-headphones'

# The main window's frame for the page scenes, as in the committed set's sidecars.
$WindowWidth = 1240
$WindowHeight = 700

# The mix shortcut toward chat (Ctrl+Shift and the main-row Plus key, VK_OEM_PLUS): with the headset in
# use, a press only shows the popup at the wheel's position. A virtual key, not a character, so it is
# the same key on every keyboard layout.
$TowardChatKey = 0xBB

# The Game Bar scene's frame, in logical pixels: Game Bar's toolbar and the ChatMixr widget under it, as
# gamebar-setup.ps1 arranges them. Game Bar has no UI Automation tree to read it from, so the sidecar
# takes it from here, and the renderer centres its crop on it.
$GameBarFrame = @{ X = 713; Y = 29; Width = 494; Height = 479 }

# ---- Output and log ------------------------------------------------------------------------------------

$outDir = Join-Path $UiOut $Locale
New-Item $outDir -ItemType Directory -Force | Out-Null
# Nothing from an earlier run may be copied back as this run's capture.
Get-ChildItem $outDir -File | Where-Object Extension -in '.png', '.json', '.txt' | Remove-Item
$log = Join-Path $outDir 'shots.txt'
Set-Content $log "shots $Locale $(Get-Date -Format o)"

<#
Append a timestamped line to this locale's log, and show it in the run's transcript. Write-Host, not
Write-Output, so a function that notes something still returns only its own result.
#>
function Note([string]$Message) {
    $line = "$(Get-Date -Format HH:mm:ss) $Message"
    Add-Content $log $line
    Write-Host $line
}

# Physical pixels per logical pixel.
$px = $DisplayScale / 100

<# A logical length or coordinate in physical pixels. #>
function P([double]$Logical) {
    [int]($Logical * $px)
}

<#
Run $Probe every half second until it returns something, for up to $Seconds, and return that. Throws,
naming $What, when it never does.
#>
function Wait-For([scriptblock]$Probe, [int]$Seconds, [string]$What) {
    for ($i = 0; $i -lt $Seconds * 2; $i++) {
        $result = & $Probe
        if ($result) { return $result }
        Start-Sleep -Milliseconds 500
    }
    throw "timed out after $Seconds s waiting for $What"
}

# ---- Checks on the guest -------------------------------------------------------------------------------

<#
Check that this process sees physical pixels at the expected scale. A process that is not DPI aware
sees a virtualized 1920 x 1080 screen, and every click and window size here would be off by the scale.
#>
function Assert-Scale {
    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    if ($bounds.Width -ne (P 1920)) {
        throw "The screen reads $($bounds.Width) wide, expected $(P 1920) at $DisplayScale%: set the scale first, or the process is not DPI aware"
    }
}

<#
Check that Windows' display language is $Locale, when the app follows it. Windows reports zh-CN as
zh-CN or zh-Hans-CN and ja-JP as ja or ja-JP, as capture-locales.sh's language_matches allows.
#>
function Assert-DisplayLanguage {
    $shown = Get-DisplayLanguage
    $parts = $Locale.Split('-')
    $language = $parts[0]
    $region = $parts[$parts.Count - 1]
    $isLocale = @($Locale, $language, "$language-Hans-$region") -contains $shown
    if (-not $isLocale) {
        throw "Windows is in $shown, not ${Locale}: the app follows Windows' language, so switch it first (capture-locales.sh does)"
    }
    Note "Windows display language: $shown"
}

# ---- The app and its settings --------------------------------------------------------------------------

# The dev and Store packages have different identity names; both contain ChatMixr.
$pkg = Get-AppxPackage '*ChatMixr*' | Select-Object -First 1
if (-not $pkg) { throw 'ChatMixr is not installed' }
$app = "shell:AppsFolder\$($pkg.PackageFamilyName)!App"
$dataDir = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalCache\Roaming\ChatMixr"
$utf8 = New-Object Text.UTF8Encoding $false

<# Stop ChatMixr if it runs and wait until it is gone. #>
function Stop-ChatMixr {
    Get-Process ChatMixr -ErrorAction SilentlyContinue | Stop-Process -Force
    Wait-For { -not (Get-Process ChatMixr -ErrorAction SilentlyContinue) } 10 'ChatMixr to stop' | Out-Null
}

<#
Write the scenes' own state into settings.json, keeping everything reset-app.ps1 restored: the slider
positions, the mix shortcuts on and the language. ChatMixr reads the file only as it starts, so it must
not be running. A missing file or fixture means reset-app.ps1 has not run, and the captures would show
the guest's own devices or a stale state: stop instead.
#>
function Write-SceneSettings {
    if (-not (Test-Path (Join-Path $dataDir 'capture-demo.json'))) {
        throw "No capture-demo.json in $dataDir; run reset-app.ps1 -Snapshot first (session-setup.sh)"
    }
    $file = Join-Path $dataDir 'settings.json'
    if (-not (Test-Path $file)) { throw "No $file; run reset-app.ps1 -Locale $Locale first" }

    $settings = [IO.File]::ReadAllText($file, $utf8) | ConvertFrom-Json
    $language = $null
    if ($AppLanguage -eq 'Locale') { $language = $Locale }
    $settings | Add-Member -NotePropertyName Language -NotePropertyValue $language -Force
    $settings | Add-Member -NotePropertyName SliderPositions -NotePropertyValue ([pscustomobject]$SliderPositions) -Force
    $settings | Add-Member -NotePropertyName MixShortcuts -NotePropertyValue $true -Force
    [IO.File]::WriteAllText($file, ($settings | ConvertTo-Json -Depth 10), $utf8)

    $shownLanguage = if ($language) { $language } else { 'system' }
    Note "settings: language $shownLanguage, sliders $(($SliderPositions.Keys | ForEach-Object { "$_ $($SliderPositions[$_])" }) -join ', '), shortcuts on"
}

<#
Show ChatMixr's tray icon in the notification area rather than the overflow, so the popup scene shows
it beside the clock. Windows keeps a NotifyIconSettings entry per icon from its first appearance (the
setup's first start) and applies a change when the icon is next added, so call this before a start.
#>
function Show-OwnTrayIcon {
    Get-ChildItem 'HKCU:\Control Panel\NotifyIconSettings' -ErrorAction SilentlyContinue | ForEach-Object {
        if ((Get-ItemProperty $_.PSPath).ExecutablePath -like '*ChatMixr*') {
            Set-ItemProperty $_.PSPath -Name IsPromoted -Value 1 -Type DWord
            Note "promoted tray icon $($_.PSChildName)"
        }
    }
}

# ---- Windows -------------------------------------------------------------------------------------------

<# True when an element's rectangle is on the screen (the flyout and popup park off-screen between uses). #>
function Test-OnScreen($Element) {
    $r = $Element.Current.BoundingRectangle
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    -not $r.IsEmpty -and $r.Width -gt 0 -and $r.X -ge 0 -and $r.Y -ge 0 -and $r.X -lt $screen.Width -and $r.Y -lt $screen.Height
}

<# The tray flyout while it is on the screen: the app window that holds the flyout header, or $null. #>
function Get-Flyout {
    Get-AppWindows ChatMixr |
        Where-Object { (Test-OnScreen $_) -and (Find-ById $_ 'FlyoutHeader') } |
        Select-Object -First 1
}

<# The main window while it is on the screen: the only app window wider than 600 logical pixels. #>
function Get-MixerWindow {
    Get-AppWindows ChatMixr |
        Where-Object { (Test-OnScreen $_) -and $_.Current.BoundingRectangle.Width -gt (P 600) } |
        Select-Object -First 1
}

<# The mix popup while it is on the screen, by its window title, which is not translated. #>
function Get-ShownPopup {
    Get-AppWindows ChatMixr |
        Where-Object { $_.Current.Name -eq 'ChatMixr Popup' -and (Test-OnScreen $_) } |
        Select-Object -First 1
}

<# Close a window through its window pattern, as its close button would. #>
function Close-AppWindow($Window) {
    $Window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
}

# ---- Input ---------------------------------------------------------------------------------------------

Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Threading;

// The mix shortcut, pressed as real keyboard input, which RegisterHotKey hears like a keypress.
public static class MixShortcutKeys {
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    const byte Control = 0x11, Shift = 0x10;
    const uint KeyUp = 0x2;
    static volatile bool _stop;

    // Ctrl+Shift+key, down and up.
    public static void Press(byte key) {
        keybd_event(Control, 0, 0, UIntPtr.Zero);
        keybd_event(Shift, 0, 0, UIntPtr.Zero);
        keybd_event(key, 0, 0, UIntPtr.Zero);
        keybd_event(key, 0, KeyUp, UIntPtr.Zero);
        keybd_event(Shift, 0, KeyUp, UIntPtr.Zero);
        keybd_event(Control, 0, KeyUp, UIntPtr.Zero);
    }

    // Press the shortcut every intervalMs on a background thread until Stop: each press restarts the
    // popup's hold, so it stays up while a capture (and its sidecar) is written.
    public static void StartRepeating(byte key, int intervalMs) {
        _stop = false;
        var thread = new Thread(() => {
            while (!_stop) {
                Press(key);
                Thread.Sleep(intervalMs);
            }
        });
        thread.IsBackground = true;
        thread.Start();
    }

    public static void Stop() { _stop = true; }
}
"@

<# Click a point on the screen (physical pixels) with the real mouse. #>
function Invoke-ClickAt([int]$X, [int]$Y) {
    [UiNative]::SetCursorPos($X, $Y) | Out-Null
    Start-Sleep -Milliseconds 200
    [UiNative]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    [UiNative]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 500
}

<#
Clear the keyboard focus rectangle automation leaves, with a click on blank space in $Window: near its
right edge, level with the element $AnchorId (a page title or the flyout's header), where nothing reacts
to a click. A title stretches across the page, so its own right edge can be the window's.
#>
function Clear-Focus($Window, [string]$AnchorId) {
    $anchor = Find-ById $Window $AnchorId
    if (-not $anchor) { throw "no $AnchorId to clear the focus beside" }
    $a = $anchor.Current.BoundingRectangle
    $w = $Window.Current.BoundingRectangle
    Invoke-ClickAt ([int]($w.Right - (P 60))) ([int]($a.Y + $a.Height / 2))
}

<# Move the pointer to the top centre, away from anything with a hover state. #>
function Park-Pointer {
    [UiNative]::SetCursorPos((P 960), (P 20)) | Out-Null
    Start-Sleep -Milliseconds 500
}

# ---- Navigation and checks -----------------------------------------------------------------------------

<#
Select a main window navigation item by its automation ID (its selection pattern, or a click), then
wait for the page, known by its title's automation ID.
#>
function Select-Page($Window, [string]$NavId, [string]$TitleId) {
    $item = Find-ById $Window $NavId
    if (-not $item) { throw "no navigation item ${NavId}: the installed build may predate the automation IDs (build a new one with npm run package:desktop:dev)" }
    try {
        $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    }
    catch {
        Invoke-Click $item
    }
    Wait-For { Find-ById $Window $TitleId } 10 "the page titled $TitleId" | Out-Null
    Start-Sleep -Seconds 2
}

<#
Check the device sliders in $Container show the scenes' state: the headset's slider exists (only the
capture demo has the fixture's ids, so this proves the demo is on) and every other slider sits where
settings.json put it. Logs each value.
#>
function Assert-Sliders($Container, [string]$Scene) {
    $headset = Find-ById $Container "MixSlider_$HeadsetId"
    if (-not $headset) { throw "${Scene}: no MixSlider_$HeadsetId; is the capture demo on (capture-demo.json in the data folder, a dev-signed package)?" }
    $rangePattern = [System.Windows.Automation.RangeValuePattern]::Pattern
    Note "${Scene}: $HeadsetId slider $($headset.GetCurrentPattern($rangePattern).Current.Value) (the wheel's)"
    foreach ($id in $SliderPositions.Keys) {
        $slider = Find-ById $Container "MixSlider_$id"
        if (-not $slider) { throw "${Scene}: no MixSlider_$id" }
        $value = [int]$slider.GetCurrentPattern($rangePattern).Current.Value
        Note "${Scene}: $id slider $value"
        if ($value -ne $SliderPositions[$id]) { throw "${Scene}: $id slider is $value, not $($SliderPositions[$id]); settings.json was not read" }
    }
}

<# The on or off state of a toggle found by its automation ID, as text for the log. #>
function Get-ToggleText($Window, [string]$Id) {
    $toggle = Find-ById $Window $Id
    if (-not $toggle) { return 'missing' }
    "$($toggle.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState)"
}

<# Save a capture under this locale's folder, and log the window's frame. #>
function Save-LocaleCapture([string]$Name, $Window) {
    Save-DesktopCapture "$Locale\$Name" $Window | Out-Null
    $f = Get-WindowFrame $Window
    Note "$Name frame $($f.X),$($f.Y) $($f.Width)x$($f.Height)"
}

# ---- Scenes --------------------------------------------------------------------------------------------

<#
Start ChatMixr in the scenes' state. A launch from Start opens the main window (only a sign-in start is
quiet), which the page scenes use; returns it, centred at the committed set's size.
#>
function Start-ForScenes {
    Stop-ChatMixr
    Write-SceneSettings
    Show-OwnTrayIcon
    Start-Process $app
    $window = Wait-For { Get-MixerWindow } 30 'the main window'
    Start-Sleep -Seconds 3
    Set-WindowCentered $window (P $WindowWidth) (P $WindowHeight) | Out-Null
    Set-WindowActive $window | Out-Null
    $window
}

<# 02: the Devices page, scrolled to the top: the three cards above How it works. #>
function Save-DevicesScene($Window) {
    Select-Page $Window 'NavDevices' 'DevicesPageTitle'
    Assert-Sliders $Window 'devices'
    Clear-Focus $Window 'DevicesPageTitle'
    Park-Pointer
    Save-LocaleCapture '02-devices-dark' $Window
}

<#
03: the Chat apps page: the VB-Cable steps (the demo has no cable), the search box and the start of the
chat app list. The installed apps load in the background; the wait lets the search note settle.
#>
function Save-ChatAppsScene($Window) {
    Select-Page $Window 'NavChatApps' 'ChatAppsPageTitle'
    Start-Sleep -Seconds 3
    if (-not (Find-ById $Window 'OpenCablePage')) { Note 'WARNING: 03 shows no VB-Cable steps; is a virtual cable installed in the guest?' }
    if (-not (Find-ById $Window 'RemoveChatApp_Discord')) { throw '03: Discord is not in the chat app list' }
    Clear-Focus $Window 'ChatAppsPageTitle'
    Park-Pointer
    Save-LocaleCapture '03-chat-apps-dark' $Window
}

<#
04: the Settings page from its top. Logs the switches the alt text names, and warns when the language
row (under the Appearance heading) is below the window's frame, since the alt text describes it.
#>
function Save-SettingsScene($Window) {
    Select-Page $Window 'SettingsItem' 'SettingsPageTitle'
    Note "04 switches: auto-switch $(Get-ToggleText $Window 'AutoSwitchSwitch'), shortcuts $(Get-ToggleText $Window 'ShortcutsSwitch')"
    # The heading, the "Language" label and its box take about 110 logical pixels.
    $appearance = Find-ById $Window 'AppearanceHeader'
    $frame = Get-WindowFrame $Window
    $bottom = $frame.Y + $frame.Height
    if (-not $appearance -or $appearance.Current.IsOffscreen -or $appearance.Current.BoundingRectangle.Bottom -gt $bottom - (P 110)) {
        Note '04 WARNING: the language row is below the frame, so the shot does not show what its alt text says'
    }
    Clear-Focus $Window 'SettingsPageTitle'
    Park-Pointer
    Save-LocaleCapture '04-settings-dark' $Window
}

<# 00: the tray popup, opened from the tray icon, found by the tooltip's product name. #>
function Save-PopupScene {
    $icon = Wait-For { Find-TrayIcon 'ChatMixr' } 30 'the tray icon'
    Invoke-Click $icon
    $flyout = Wait-For { Get-Flyout } 10 'the tray popup'
    Start-Sleep -Seconds 2
    Assert-Sliders $flyout 'popup'
    Clear-Focus $flyout 'FlyoutHeader'
    Park-Pointer
    Save-LocaleCapture '00-popup-dark' $flyout

    # A click on empty wallpaper closes it, as when the user clicks away.
    Invoke-ClickAt (P 120) (P 120)
    Wait-For { -not (Get-Flyout) } 10 'the tray popup to close' | Out-Null
}

<#
01: the mix popup at the bottom centre, shown by the mix shortcut with the headset in use, at the wheel's
position. It never activates and fades 1.5 s after the last press, while a capture and its sidecar take
longer, so the shortcut keeps being pressed until the capture is written. It never shows while the tray
popup is open.
#>
function Save-MixPopupScene {
    Park-Pointer
    [MixShortcutKeys]::StartRepeating($TowardChatKey, 600)
    try {
        $popup = Wait-For { Get-ShownPopup } 10 'the mix popup (are the shortcuts on and the headset in use?)'
        Start-Sleep -Milliseconds 500

        # The popup never takes focus by design (WS_EX_NOACTIVATE), so skip the helper's activation.
        function Set-WindowActive($Window, [int]$Attempts = 5) { }
        Save-LocaleCapture '01-osd-dark' $popup
    }
    finally {
        [MixShortcutKeys]::Stop()
    }
}

<#
05: Xbox Game Bar with the ChatMixr widget, opened with Win+G. Game Bar reopens the widget where
gamebar-setup.ps1 left it, and ChatMixr's log says when the widget has connected and shows the devices.
Game Bar has no UI Automation tree, so the capture is told its frame ($GameBarFrame) and dumps no
elements, and nothing may be activated, which would close Game Bar. Win+G closes it again afterwards.
#>
function Save-GameBarScene {
    . C:\apptest\gamebar.ps1

    # The widget's connections so far, counted across all of ChatMixr's logs. Not gamebar.ps1's
    # Wait-LogLine: the session's pinned clock keeps going back to the same minute, so its clock-based
    # timeout never ends and its newest log file is a guess; Wait-For counts its tries instead.
    $countConnections = {
        $logs = @(Get-ChildItem (Join-Path $dataDir 'logs.*.txt') -ErrorAction SilentlyContinue)
        if (-not $logs) { return 0 }
        @($logs | Select-String -Pattern 'Game Bar widget connected' -SimpleMatch).Count
    }
    $before = & $countConnections

    # Away from the toolbar and the widget, so nothing shows a hover state.
    [UiNative]::SetCursorPos((P 1800), (P 900)) | Out-Null
    Switch-GameBar '' 6 | Out-Null
    Wait-For { (& $countConnections) -gt $before } 20 'the Game Bar widget to connect to ChatMixr (did gamebar-setup.ps1 open it?)' | Out-Null
    # The widget draws the devices a moment after it connects.
    Start-Sleep -Seconds 3

    # Win+G leaves Game Bar's keyboard focus on its Widget menu button, drawn with a focus ring and its
    # tooltip. A click on blank space in the widget, right of its status line, clears both; then the
    # pointer goes back out of the way.
    Invoke-ClickAt (P 1062) (P 166)
    [UiNative]::SetCursorPos((P 1800), (P 900)) | Out-Null
    Start-Sleep -Seconds 2

    # The taskbar stands in for the window the capture helper expects: it gives the display scale, and is
    # neither activated nor dumped here; the frame comes from $GameBarFrame.
    $taskbar = $UiRoot.FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($UiA::ClassNameProperty, 'Shell_TrayWnd')))
    if (-not $taskbar) { throw 'no taskbar to read the display scale from' }
    function Set-WindowActive($Window, [int]$Attempts = 5) { }
    function Save-ElementDump([string]$Name, $Window) { }
    function Get-WindowFrame($Window) {
        [pscustomobject]@{ X = (P $GameBarFrame.X); Y = (P $GameBarFrame.Y); Width = (P $GameBarFrame.Width); Height = (P $GameBarFrame.Height) }
    }
    Save-LocaleCapture '05-gamebar-dark' $taskbar

    Switch-GameBar '' 4 | Out-Null
}

# ---- Run -----------------------------------------------------------------------------------------------

Assert-Scale
if ($AppLanguage -eq 'System') { Assert-DisplayLanguage }

$window = Start-ForScenes
Save-DevicesScene $window
Save-ChatAppsScene $window
Save-SettingsScene $window
Close-AppWindow $window
Wait-For { -not (Get-MixerWindow) } 10 'the main window to close' | Out-Null
Start-Sleep -Seconds 1

Save-PopupScene
Save-MixPopupScene
Save-GameBarScene

Note 'done'
Write-Output "capture finished: $Locale"
