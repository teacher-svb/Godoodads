#!/usr/bin/env bash
# godooclip M0 measurements (brief godooclip §8): frame cost with and without the recorder, ffmpeg CPU and
# memory, and an ffprobe check of a saved clip. Runs the demo in an isolated nested KWin (its own config
# and session bus, DISPLAY unset) at 1920x1080, so nothing opens on the desktop.
#
# Usage: GODOT=/path/to/godot demo/godooclip/tools/measure.sh [runs] [load] [extra godot args...]
#   runs  runs per mode (default 3)    load  extra cubes (default 1500)
# Needs: kwin_wayland, dbus-run-session, ffprobe. Prints one "godooclip measure:" line per run.
set -euo pipefail

: "${GODOT:?set GODOT to the Godot .NET binary}"
runs=${1:-3}
load=${2:-1500}
shift $(( $# > 2 ? 2 : $# ))
extra=("$@")
project=$(cd "$(dirname "$0")/../../.." && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

run_demo() { # log, user args...
    local log=$1; shift
    local wrapper="$work/wrapper.sh"
    {
        echo '#!/bin/sh'
        # Dummy audio: the demo's tick is mixed and recorded but never reaches the speakers.
        printf 'exec env -u DISPLAY %q --path %q --resolution 1920x1080 --audio-driver Dummy' "$GODOT" "$project"
        for a in "${extra[@]}"; do printf ' %q' "$a"; done
        printf ' res://demo/godooclip/clip_demo.tscn --'
        for a in "$@"; do printf ' %q' "$a"; done
        printf ' > %q 2>&1\n' "$log"
    } > "$wrapper"
    chmod +x "$wrapper"
    XDG_CONFIG_HOME="$(mktemp -d -p "$work")" timeout 180 dbus-run-session -- \
        kwin_wayland --virtual --width 1920 --height 1080 --exit-with-session "$wrapper" >/dev/null 2>&1 || true
}

for i in $(seq "$runs"); do
    for mode in off on; do
        log="$work/$mode-$i.log"
        args=(--load="$load" --measure=10,20)
        [[ $mode == off ]] && args+=(--no-recorder)
        run_demo "$log" "${args[@]}"
        grep -h 'godooclip measure:' "$log" || { echo "run $mode $i: no result"; grep -E 'ERROR|godooclip' "$log" | head -5; }
    done
done

# Clip check: 40 s with the recorder, then save.
log="$work/clip.log"
run_demo "$log" --load="$load" --save-after=40 --quit
grep -h 'godooclip demo: save' "$log" || { echo "clip: no save"; exit 1; }
clip=$(grep -ho -- 'saved at .* -> [^:]*\.mp4' "$log" | tail -1 | sed 's/.*-> //')
ffprobe -v error -show_entries stream=codec_type,codec_name,width,height,duration:format=duration,size -of default=nw=1 "$clip"
