---
id: "clp-idea-audio-gap-fill-2026-12-18"
status: "backlog"
priority: "low"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T21:40:00.000Z"
modified: "2026-12-18T23:00:00.000Z"
completedAt: null
labels: ["v2.0.0", "core", "runtime", "idea"]
order: "cE"
---
# CLP Idea: fill uncounted audio gaps from the clock fit

From `clp-m1-sync-check` (2026-12-18). When the game adds or removes an effect on the Master bus, Godot re-creates the effect instances and the capture loses frames that `GetDiscardedFrames` does not count. The audio after that point then plays early in the clip (demo `--bus-churn=20`):
- PulseAudio: −27 ms mean.
- Dummy: −67 ms mean.

The board chose to document this for 1.0.0 (brief §4.3).

**Idea:**
- On each pull, compare the frame count with the index the `AudioClock` fit predicts for the anchor's time.
- If it lags by more than ~1.5 mix chunks, append the difference as silence (in `AudioPull`).
- Test with jittered anchors, so that normal jitter never adds silence.
- Check with `sync_check.sh PulseAudio --max-fps=20 --bus-churn=20`.

**Review note (2026-12-18):** the `AudioClock` line fit turns such a step into a slope across the window, so audio *before* the change is off too (a 200 ms stall at 15 s of 30 s gave −40 to +101 ms errors before it and −97 to +43 ms after). The fix should also fit only the buckets after a detected step (or fit segments).
