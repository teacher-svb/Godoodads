---
id: "clp-m1-sync-check-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T17:10:00.000Z"
modified: "2026-12-18T17:10:00.000Z"
completedAt: null
labels: ["v1.0.0", "m1", "demo", "acceptance"]
order: "c2c"
---
# CLP M1: audio/video sync check

Split off `clp-m1-audio-mux` (2026-12-18). Spec: brief §4.3, §8.

- Demo `--sync-test`: every 1.5 s a 100 ms white flash and a 1 kHz beep start in the same frame.
- `demo/godooclip/tools/sync_check.sh`: saves an `.mp4`, finds flash onsets (`signalstats` YAVG) and beep onsets (`astats`/`silencedetect`), and prints each offset, the mean and the max. Runs in the nested kwin.
- Check first whether the Dummy audio driver mixes and runs bus effects; else PulseAudio with a null sink (nothing on the speakers).

**Acceptance:**
- |offset| ≤ one video frame (50 ms at 20 fps) for every pair, at uncapped fps and at MaxFps 20. A constant offset that remains is calibrated once, with the reason in the card.
