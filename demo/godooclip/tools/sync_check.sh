#!/usr/bin/env bash
# godooclip audio/video sync check (brief godooclip §4.3, §8): runs the demo's --sync-test in an isolated
# nested KWin, saves an .avi after 40 s and prints the offset of every flash/beep pair (sync_analyze.py).
#
# Usage: GODOT=/path/to/godot demo/godooclip/tools/sync_check.sh [driver] [demo args...]
#   driver  Dummy (default) or PulseAudio. PulseAudio runs with --quiet-output (Master at -80 dB: recorded at
#           full level, silent on the speakers).
#   demo args  e.g. --max-fps=20, --bus-churn=20
# Needs: kwin_wayland, dbus-run-session, ffmpeg, python3 with numpy.
set -euo pipefail

: "${GODOT:?set GODOT to the Godot .NET binary}"
tools=$(cd "$(dirname "$0")" && pwd)
project=$(cd "$tools/../../.." && pwd)
AUDIO_DRIVER=${1:-Dummy}
shift $(( $# > 0 ? 1 : 0 ))
extra=()
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# shellcheck source=nested_run.sh
source "$tools/nested_run.sh"

log="$work/sync.log"
run_demo "$log" --sync-test --quiet-output --save-after=40 --quit "$@"
grep -h 'godooclip demo: bus churn' "$log" || true
grep -h 'saved at' "$log" || { echo "no save"; grep -E 'ERROR|godooclip' "$log" | head -5; exit 1; }
clip=$(grep -ho -- 'saved at .* -> [^:]*\.avi' "$log" | tail -1 | sed 's/.*-> //')
python3 "$tools/sync_analyze.py" "$clip"
