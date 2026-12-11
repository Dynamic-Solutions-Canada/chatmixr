# Once-per-session setup hook for windows-build-tools' vm/app-test/capture-locales.sh (sourced there,
# with the app_test_* helpers loaded, the shared guest scripts already in C:\apptest and the 200%
# screenshot desktop prepared). The session uses the driver's default hardware: ChatMixr runs as a
# capture demo, so its headset, speakers, TV and the apps playing come from capture-demo.json, and the
# guest's own sound card is never listed. This installs the Windows App Runtime and the newest dev
# package built from this repo (.artifacts/windows-build, or CAPTURE_MSIX; only a package signed with the
# shared development certificate reads the fixture), copies the guest scripts and the fixture in, then
# reset-app.ps1 -Snapshot puts the fixture in ChatMixr's data folder before its first start, starts it
# once and keeps the settings it writes as the state every language starts from.
here="$(dirname "${BASH_SOURCE[0]}")"

msix="${CAPTURE_MSIX:-$(ls -t .artifacts/windows-build/*/artifacts/*-x64.msix 2>/dev/null | head -1 || true)}"
if [[ ! -f "$msix" ]]; then
    log "no dev package; build one with npm run package:desktop:dev, or set CAPTURE_MSIX"
    return 1
fi
log "package $(basename "$msix")"

app_test_put_runtime
app_test_put "$msix" app.msix
app_test_run '& C:\apptest\install-package.ps1 -Msix C:\apptest\app.msix' | tr -d '\r' | tail -2
app_test_put "$here/reset-app.ps1"
app_test_put "$here/shots.ps1"
app_test_put "$here/capture-demo.json"

snapshot_out="$(app_test_run '& C:\apptest\reset-app.ps1 -Snapshot' | tr -d '\r')"
echo "$snapshot_out"
if ! grep -q '^fixture: ' <<<"$snapshot_out" || ! grep -q '^snapshot: ' <<<"$snapshot_out"; then
    log "reset-app.ps1 -Snapshot did not put the capture demo in place and keep ChatMixr's settings"
    return 1
fi
