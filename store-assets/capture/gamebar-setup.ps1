<#
Arrange Xbox Game Bar once per capture session for the Game Bar scene (ASCII only, like shots.ps1).

Run in the guest's desktop session after reset-app.ps1 -Snapshot, with ChatMixr installed and Windows
still in en-US (session-setup.sh runs it before the first language switch). Game Bar keeps its layout
for the user, so later languages, and their guest restarts, reopen the widget where this leaves it:
- closes the widgets Game Bar opens by default (Capture, Audio, Performance): Audio lists the guest's
  own sound card, which the capture demo never shows, and the others are clutter;
- opens the ChatMixr widget from the Widget menu;
- moves it centred under Game Bar's toolbar and sizes it to its three device cards;
- closes Game Bar again, which keeps the ChatMixr widget open for its next showing.
Ends with "game bar ready", and saves a shot after each step to C:\apptest\out\gamebar-setup\ for a
failure.

Game Bar has no UI Automation tree (windows-build-tools' gamebar.ps1 explains), so every position below
was read from shots of Game Bar's default layout on the win11 test VM at 200% (December 18, 2026), in
logical pixels of the 1920 x 1080 desktop. Shots.ps1's $GameBarFrame is the frame this layout gives.
On a new guest or Game Bar version, read them again from the shots.
#>
$ErrorActionPreference = 'Stop'
. C:\apptest\ui-lib.ps1
. C:\apptest\gamebar.ps1

# Game Bar's default layout: the close buttons of its three default widgets (bottom one first, so the
# others never move under the pointer), the toolbar's Widget menu button and ChatMixr's item in that
# menu (after the three favourites, then by name, in English).
$DefaultWidgetCloses = @(@(359, 786), @(362, 330), @(347, 74))
$WidgetMenuButton = @(830, 54)
$ChatMixrMenuItem = @(893, 300)

# Where a newly opened widget lands, its title bar and bottom-right corner, and where they go: the
# widget 466 wide, centred, just under the toolbar, and as tall as the en-US widget's three cards.
$TitleFrom = @(540, 137); $TitleTo = @(864, 124)
$CornerFrom = @(1190, 722); $CornerTo = @(1190, 505)

$scale = 2
$outDir = Join-Path $UiOut 'gamebar-setup'
New-Item $outDir -ItemType Directory -Force | Out-Null

<# A logical point as physical pixels. #>
function Physical([int[]]$Point) {
    , @(($Point[0] * $scale), ($Point[1] * $scale))
}

<# Click a logical point and save a shot named $Shot. #>
function Click([int[]]$Point, [string]$Shot, [int]$WaitSeconds = 2) {
    $p = Physical $Point
    Invoke-GameBarClick $p[0] $p[1] "gamebar-setup\$Shot" $WaitSeconds | Out-Null
}

<# Drag with the left button from one logical point to another, in small steps, as a hand would. #>
function Drag([int[]]$From, [int[]]$To, [string]$Shot) {
    $a = Physical $From
    $b = Physical $To
    [UiNative]::SetCursorPos($a[0], $a[1]) | Out-Null
    Start-Sleep -Milliseconds 300
    [UiNative]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 300
    for ($i = 1; $i -le 20; $i++) {
        [UiNative]::SetCursorPos(($a[0] + ($b[0] - $a[0]) * $i / 20), ($a[1] + ($b[1] - $a[1]) * $i / 20)) | Out-Null
        Start-Sleep -Milliseconds 30
    }
    Start-Sleep -Milliseconds 300
    [UiNative]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Seconds 2
    Save-Shot "gamebar-setup\$Shot" | Out-Null
}

$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
if ($bounds.Width -ne 1920 * $scale) { throw "The screen reads $($bounds.Width) wide; prepare the 200% desktop first" }

$pkg = Get-AppxPackage '*ChatMixr*' | Select-Object -First 1
if (-not $pkg) { throw 'ChatMixr is not installed' }
$widgetLog = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalState\widget.log"

# A fresh Game Bar lists the newly installed widget.
Restart-GameBar
Switch-GameBar 'gamebar-setup\01-open' 10 | Out-Null

foreach ($close in $DefaultWidgetCloses) { Click $close "02-closed-$($close[1])" }

# Times the widget has opened so far. Not gamebar.ps1's Wait-LogLine: the session's pinned clock keeps
# going back to the same minute, so a clock-based timeout never ends; this counts its tries instead.
# The log doesn't exist until the widget first runs.
$countOpened = {
    if (-not (Test-Path $widgetLog)) { return 0 }
    @(Select-String -Path $widgetLog -Pattern 'widget opened' -SimpleMatch).Count
}
$before = & $countOpened
Click $WidgetMenuButton '03-menu' 3
Click $ChatMixrMenuItem '04-widget' 10
$opened = $false
for ($try = 0; $try -lt 30 -and -not $opened; $try++) {
    $opened = (& $countOpened) -gt $before
    if (-not $opened) { Start-Sleep -Milliseconds 500 }
}
if (-not $opened) {
    throw 'The ChatMixr widget did not open from the Widget menu; read its position from 03-menu.png'
}

Drag $TitleFrom $TitleTo '05-moved'
Drag $CornerFrom $CornerTo '06-sized'

# Win+G again closes Game Bar; it reopens the widget at this place and size next time.
Switch-GameBar 'gamebar-setup\07-closed' 4 | Out-Null
Write-Output 'game bar ready'
