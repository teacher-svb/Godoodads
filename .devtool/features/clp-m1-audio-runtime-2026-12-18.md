---
id: "clp-m1-audio-runtime-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T17:10:00.000Z"
modified: "2026-12-18T17:10:00.000Z"
completedAt: null
labels: ["v1.0.0", "m1", "runtime"]
order: "c2b"
---
# CLP M1: audio capture and async save

Split off `clp-m1-audio-mux` (2026-12-18). Spec: brief §4.3.

- `ClipRecorder` adds an `AudioEffectCapture` (buffer 0.5 s) to the Master bus at runtime, pulls it every frame (also while paused) into `PcmRing`, and removes it on exit.
- Setting `godooclip/record_audio` (default on).
- `SaveClip(path)` returns at once and works in a Task: `.mp4` muxes video and audio, `.ts` stays video-only. `ClipSaved(path, error)` signal on the main thread. Busy and nothing buffered return an error at once.

**Acceptance:**
- The demo saves an `.mp4` that ffprobe reads as h264 + aac, 28–32 s, and that plays with sound.
- Engine test without an audio device: no capture, no errors.
