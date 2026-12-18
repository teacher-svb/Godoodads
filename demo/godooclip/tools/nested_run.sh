# Shared by measure.sh and sync_check.sh: runs the godooclip demo in an isolated nested KWin (its own config
# and session bus, DISPLAY unset) at 1920x1080, so nothing opens on the desktop. Source it, then call
#   run_demo <log> [user args...]
# Uses: GODOT (binary), project (repo root), work (temp dir), extra (array of Godot args),
#       AUDIO_DRIVER (default Dummy: mixed and recorded, never on the speakers).

run_demo() { # log, user args...
    local log=$1; shift
    local wrapper="$work/wrapper.sh"
    {
        echo '#!/bin/sh'
        printf 'exec env -u DISPLAY %q --path %q --resolution 1920x1080 --audio-driver %q' \
            "$GODOT" "$project" "${AUDIO_DRIVER:-Dummy}"
        for a in "${extra[@]}"; do printf ' %q' "$a"; done
        printf ' res://demo/godooclip/clip_demo.tscn --'
        for a in "$@"; do printf ' %q' "$a"; done
        printf ' > %q 2>&1\n' "$log"
    } > "$wrapper"
    chmod +x "$wrapper"
    XDG_CONFIG_HOME="$(mktemp -d -p "$work")" timeout 180 dbus-run-session -- \
        kwin_wayland --virtual --width 1920 --height 1080 --exit-with-session "$wrapper" >/dev/null 2>&1 || true
}
