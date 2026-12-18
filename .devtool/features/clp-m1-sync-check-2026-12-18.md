---
id: "clp-m1-sync-check-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T17:10:00.000Z"
modified: "2026-12-18T19:15:00.000Z"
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

**Added 2026-12-18 (from `clp-m1-audio-runtime`):** under `--audio-driver Dummy` the demo's 1 s ticks land 0.93–1.02 s apart in the clip (sd 41 ms). Compare with PulseAudio on a null sink first: if the Dummy driver mixes in irregular bursts, it cannot measure sync to 50 ms.

**Added 2026-12-18 (review of `clp-m1-audio-runtime`):** check whether Godot re-creates the capture effect (clearing its buffer without counting discards) when the game adds or removes another effect on the Master bus. If so, older audio shifts by up to one pull. `AudioPull` already takes a counter that goes back as a new start.
