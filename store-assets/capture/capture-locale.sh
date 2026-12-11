# Per-language capture hook for windows-build-tools' vm/app-test/capture-locales.sh (run in a fresh
# bash with set -Eeuo pipefail and the app_test_* helpers, with LOCALE and CAPTURE_OUT set,
# after the language switch, restart and 200% prepare).
# Languages share one session, so reset-app.ps1 first puts ChatMixr back to the setup hook's snapshot in
# this language (stop, restore settings.json, start). Then shots.ps1 sets the scenes' own state, captures
# the five screenshots and ends with "capture finished: $LOCALE"; this copies every raw capture the
# manifest names, with its .json sidecar, to "$CAPTURE_OUT/$LOCALE". A language whose capture did not
# finish, or whose files did not all arrive, keeps nothing and fails.
here="$(dirname "${BASH_SOURCE[0]}")"

# The raw captures the manifest names, as base names without .png, once each (the hero and its
# screenshot share a capture). Every source counts, with or without a {locale} folder, so this works for
# the committed en-US set's paths and for per-locale ones alike.
capture_names() {
    python3 -I - "$here/../manifest.json" <<'PY'
import json, os, sys
names = []
for entry in json.load(open(sys.argv[1], encoding="utf-8"))["microsoft"]:
    name = os.path.splitext(os.path.basename(entry["source"]))[0]
    if name not in names:
        names.append(name)
print("\n".join(names))
PY
}

# Remove this language's staged captures and log, so a failed run never leaves an earlier run's files
# for the copy into raw/microsoft to pick up.
clear_staged() {
    rm -f "$CAPTURE_OUT/$LOCALE"/*-dark.png "$CAPTURE_OUT/$LOCALE"/*-dark.json "$CAPTURE_OUT/$LOCALE/shots.txt"
}
clear_staged

reset_out="$(app_test_run "& C:\\apptest\\reset-app.ps1 -Locale $LOCALE" | tr -d '\r' || true)"
echo "$reset_out"
if ! grep -q "^ChatMixr started in $LOCALE\$" <<<"$reset_out"; then
    log "$LOCALE: reset-app.ps1 did not start ChatMixr in this language"
    return 1
fi

out="$(app_test_run "& C:\\apptest\\shots.ps1 -Locale $LOCALE" | tr -d '\r' || true)"
echo "$out"
# The log helps with a failure; it is not a capture, so a missing one is not an error.
app_test_get "out/$LOCALE/shots.txt" "$CAPTURE_OUT/$LOCALE/shots.txt" || true
if ! grep -q "^capture finished: $LOCALE\$" <<<"$out"; then
    log "$LOCALE: shots.ps1 did not finish; nothing copied"
    return 1
fi

names="$(capture_names)" || return 1
for name in $names; do
    if ! app_test_get "out/$LOCALE/$name.png" "$CAPTURE_OUT/$LOCALE/$name.png" ||
        ! app_test_get "out/$LOCALE/$name.json" "$CAPTURE_OUT/$LOCALE/$name.json"; then
        log "$LOCALE: could not copy $name; nothing kept"
        clear_staged
        return 1
    fi
done
log "$LOCALE: $(wc -w <<<"$names") captures in $CAPTURE_OUT/$LOCALE"
