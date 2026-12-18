---
id: "clp-m1-audio-mux-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-18T16:30:00.000Z"
completedAt: null
labels: ["v1.0.0", "m1", "adapters"]
order: "c2"
---
# CLP M1: audio ring and mux

`AudioEffectCapture` added to the Master bus at runtime, 30 s PCM ring (about 11 MB). At save, a second ffmpeg run copies the video and adds the audio into an `.mp4`.

**Acceptance:** audio and picture in sync within one video frame, measured with a beep-and-flash demo.
