#!/usr/bin/env bash
# godooclip M0 measurements (brief godooclip §8): frame cost with and without the recorder, encoder CPU and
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

# shellcheck source=nested_run.sh
source "$(dirname "$0")/nested_run.sh"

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
clip=$(grep -ho -- 'saved at .* -> [^:]*\.avi' "$log" | tail -1 | sed 's/.*-> //')
ffprobe -v error -show_entries stream=codec_type,codec_name,width,height,duration:format=duration,size -of default=nw=1 "$clip"
