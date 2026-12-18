# Store assets

| Folder | Holds |
| --- | --- |
| `microsoft/listings.json`, `listings.md` | The Store listing text in every locale, and the claims it makes (see `listings.md`) |
| `manifest.json` | Every Store screenshot in listing order: its raw source, theme, crop, en-US caption and alt text (LIST-8) |
| `capture/` | The capture hooks for windows-build-tools' one-session driver (`session-setup.sh`, `capture-locale.sh`), the guest scripts that reset ChatMixr for each language (`reset-app.ps1`) and capture its six scenes (`shots.ps1`), the one that arranges Xbox Game Bar for its scene (`gamebar-setup.ps1`), and the capture demo's fake hardware (`capture-demo.json`) |
| `raw/microsoft/` | The raw captures: the test VM's whole desktop at 1:1, each with the `.json` sidecar the capture helper writes |
| `microsoft/screenshots/` | The listing screenshots, rendered from the raw captures; the generated first screenshot is in a folder per locale (`<locale>/00-hero-dark.png`) |

## Screenshots

Captured from the real installed app, never from a personal machine (LIST-8). Every shot is in dark mode on the Windows 11 dark wallpaper (`img19.jpg`). The captions in `manifest.json` are the en-US `screenshotCaptions` in `listings.json`, in the same order and count; each other locale has its own translation there. A new or changed screenshot is approved by the maintainer before it is committed.

Status: captured in every listing language (en-US, es-ES, fr-FR, de-DE, zh-CN, pt-BR and ja-JP; en-CA and fr-CA reuse en-US's and fr-FR's) at 200% on a 3840 x 2160 desktop (LIST-8, D-125), with the capture demo's fake headset, on December 11, 2026, replacing the hand-captured en-US set at 100% from November 22, 2026. The Xbox Game Bar shot (`06-gamebar-dark`) was added on December 18, 2026, captured from the 1.4.0 widget by these scripts in the VM; the other shots are still the December 11 set. A new set goes to the maintainer for approval as en-US and one other language; the rest must pass the checks.

The test VM has no headset or speakers, so the hardware comes from ChatMixr's capture demo, and the app does the rest for real:

| Element | Source |
| --- | --- |
| The headset ("Arctis Nova 7X", its wheel, power and battery) | The capture demo's fake receiver and headset endpoints (`capture/capture-demo.json`). The committed November 22, 2026 set was taken with a real Nova 7X receiver, lent to the guest through QEMU's `usb-host` |
| The other playback devices ("Speakers (Creative Pebble V3)", "LG TV") and the apps playing | The capture demo's fake endpoints and app sessions. The committed set used QEMU's `usb-audio` devices, renamed in the guest |
| The sliders, the mix shortcuts and the app's language | ChatMixr's own `settings.json`, written by `capture/shots.ps1` before it starts the app |
| In-game voice chat | Not set up: the demo has no virtual cable, so the Chat apps page shows the VB-Cable steps, as in the committed set |

### Capture demo

A development build can show fake sound devices and a fake receiver instead of the PC's own, so the screenshots need no hardware in the VM. It only exists in packages signed with the shared development certificate (`npm run package:desktop:dev`, `install:desktop`): Store packages and unpackaged runs never read the fixture (WinUIAppKit's `CaptureDemo`, SEC-14). It is on when `capture-demo.json` is in the installed dev package's data folder when ChatMixr starts: `%LOCALAPPDATA%\Packages\<package family name>\LocalCache\Roaming\ChatMixr\capture-demo.json` (the folder `reset-app.ps1` uses). ChatMixr reads it only as it starts, and the folder doesn't exist before ChatMixr's first start, so `reset-app.ps1 -Snapshot` creates the folder and copies the fixture there before it starts ChatMixr for the first time; `reset-app.ps1 -Locale` leaves the file alone, so every language's restart reads it again. Delete it and restart ChatMixr to go back to the real devices. The log says "Capture demo is on" at start, and a fixture with a mistake is refused with an error per mistake.

Only the hardware is fake: the mixing, Switch to, the popup, the pages, the Game Bar widget and Home Assistant all run for real on the fake devices. While it is on, ChatMixr changes nothing in Windows (defaults, names, device and app volumes stay in memory), never writes `volume-baselines.json`, never looks for real receivers, and never plays the test sounds or relays voice chat (Test shows as running but plays nothing; each refusal is logged as an error). The fixture is one file for every language, since device and program names are product names. Its fields, documented in `ChatMixr/Models/DemoFixture.cs`:

| Field | What it drives |
| --- | --- |
| `playback[]` | The playback devices, in Windows' order: `id` (any fixed text; settings such as slider positions and device order are keyed by it), `endpointName` (the card's title), `adapterName` (its caption), `kind` (`Headphones`, `Speakers` or `Display`: the icon, and whether Switch to brings its microphone), `containerId` (the physical device; a headset's playback and microphone share one), `adapterDevice` (a bus id such as `USB\VID_1038&PID_22A5&MI_00\...` keeps it listed; `ROOT\...` or `SWD\...` makes it a hidden virtual device, as VB-Cable is), `volume` (0 to 100, the popup's volume row while in use) and `muted` |
| `recording[]` | The microphones, same fields; one sharing a headset's `containerId` is that headset's own |
| `defaults` | Windows' defaults at start, by id: `output` (games and media, the device in use), `calls` (else with `output`) and `microphone`; each missing one takes the first device |
| `headset` | The receiver: `endpoint` (the headset's playback id, whose container pairs it, the only link a real receiver has too), `on`, `battery` (shown as 64%), and the wheel's `game` and `chat` levels (game 80, chat 100 is a little toward chat). It answers every status request with these and the wheel never turns; for the mix popup scene, `shots.ps1` presses a mix shortcut with the headset in use, which shows the popup at the wheel's position |
| `sessions[]` | The apps playing: `program` (without `.exe`, matched against the chat app list), `endpoint`, `volume` (0 to 100, the app's own, which the mix then scales) and `playing` |

What the fixture doesn't hold is ChatMixr's own state, kept in `settings.json` and keyed by the fixture's ids. `shots.ps1` writes it after each language's reset, before it starts ChatMixr: `SliderPositions` (`"demo-speakers": -38` and `"demo-tv": 28`, as in the committed set), `MixShortcuts` (on, for the Settings scene and the mix popup) and `Language`. `DeviceOrder` and `ChatApps` keep the first run's values: the fixture's order already matches the screenshots, and the chat apps are the defaults.

### Capturing

1. **Capture** with windows-build-tools' `vm/app-test/capture-locales.sh` (its README, "Localized captures") and this repo's two hooks: one throwaway session on the `win11` test VM for every language, with the driver's default hardware (the guest's own sound card is never listed while the demo is on). Status: the scripts ran end to end in the VM on December 18, 2026, for the Game Bar shot. Build the newest dev package (`npm run package:desktop:dev`), then from the repo root:

   ```bash
   source /development/windows-build-tools/vm/app-test/app-test.sh && app_test_use win11
   APP_TEST_LOCK_MINUTES=90 app_test_lock
   /development/windows-build-tools/vm/app-test/capture-locales.sh \
       --setup store-assets/capture/session-setup.sh --capture store-assets/capture/capture-locale.sh \
       --date 2026-12-10 --out .artifacts/captures en-US de-DE es-ES fr-FR zh-CN pt-BR ja-JP
   app_test_unlock
   ```

   - **Setup, once (`capture/session-setup.sh`):** installs the Windows App Runtime and the newest dev package (or `CAPTURE_MSIX`), copies `reset-app.ps1`, `shots.ps1` and `capture-demo.json` into the guest, then `reset-app.ps1 -Snapshot` puts the fixture in the data folder, starts ChatMixr once so it finds the demo's devices, stops it and keeps its first-run `settings.json` as the state every language starts from. Last, `gamebar-setup.ps1` arranges Xbox Game Bar while Windows is still in en-US: it closes Game Bar's default widgets (its Audio widget would list the guest's own sound card), opens the ChatMixr widget from the Widget menu, moves it under the toolbar and sizes it to its cards. Game Bar keeps that layout through every language's restart. The driver runs `app_test_clean` first, which removes the package, its data and `C:\apptest`, so each run installs and snapshots afresh.
   - **Capture, per language (`capture/capture-locale.sh`):** the languages share one session, so `reset-app.ps1 -Locale <locale>` first stops ChatMixr, restores the snapshot and starts it again, undoing anything the previous language changed. Then `shots.ps1 -Locale <locale>` stops ChatMixr, writes the scenes' settings, shows its tray icon beside the clock, starts it and captures the six scenes to `C:\apptest\out\<locale>\`, each with its `.json` sidecar (and a `.uia.json` element dump), logging to `shots.txt` and ending with "capture finished: <locale>". The hook copies every raw capture the manifest names, with its sidecar, to `.artifacts/captures/<locale>/`; a language that did not finish keeps only its `shots.txt` and fails, and the driver goes on to the next one.
   - **The scenes:** the Devices, Chat apps and Settings pages in the main window (opened by the launch, centred at 1240 x 700), then the tray popup from the tray icon, then the mix popup from Ctrl+Shift+= (pressed every 0.6 s while it is captured, since it fades 1.5 s after the last press and never takes focus). Last, Xbox Game Bar from Win+G, which reopens the ChatMixr widget where `gamebar-setup.ps1` left it; the capture waits for ChatMixr's log to say the widget connected. Game Bar has no UI Automation tree, so its frame (the toolbar and the widget) is fixed in `shots.ps1` (`$GameBarFrame`), read from the setup's shots, and the capture dumps no elements. Every control is found by its automation ID (`.agents/guides/ui-conventions.md`, "Automation IDs"), WinUI's `SettingsItem`, the popup's window title or the tray tooltip's product name, never by translated text. The script stops when the demo's devices are missing or a slider is not where `settings.json` put it, and logs a warning when the Settings page's language row is below the window's frame (the page has grown since the committed set: the second auto-switch and the Home Assistant card).
   - **The app's language:** by default ChatMixr follows Windows (`Language` empty), so the Settings page shows "Use system setting" as its alt text says, and the script stops unless Windows is already in the locale (the driver switches it). `shots.ps1 -AppLanguage Locale` sets the app's own language to the locale instead.
   - **Into the repo:** copy the files from `.artifacts/captures/<locale>/` into `raw/microsoft/` under the manifest's names (today en-US only, see above), then render and check.
2. **Render** with `npm run shots:render` (winui-app-kit's renderer; its README has the rules): each capture is cropped to 1366 x 768 (a 200% capture in logical pixels, then halved), with nothing composited or shaved, and written without an alpha channel to `microsoft/screenshots/` (ASSET-9).
3. **Check** with `npm run check:screenshots`: sidecars, dark theme, 100% or 200% scale, effects and wallpaper, exact size, captions matching the en-US `screenshotCaptions`, and no stray files.
4. **Sync** with the next Store release: the Store workflow's `screenshots` input uploads every locale's set, its hero first, with that locale's captions from `listings.json`, and keeps the listing's logos. Check the draft in Partner Center before submitting it.

A UI change that shows in a screenshot means recapturing that shot.

## The first screenshot: a generated hero

Store search shows only the first screenshot, at about 320 x 180, so it is a generated hero (D-123): an indigo panel with the icon, name, headline and subline, beside the real tray popup from that locale's `raw/microsoft/<locale>/00-popup-dark.png`, enlarged whole. Each listing locale has its own, drawn from its `heroHeadline` and `heroSubline` in `listings.json`; en-CA and fr-CA use en-US's and fr-FR's. Its caption is the subline. `npm run hero` draws them (devkit, through winui-app-kit's `scripts/devkit`), and `npm run check:hero` in `validate` fails when one no longer matches its inputs. New or changed headlines are approved by the maintainer, like any screenshot.
