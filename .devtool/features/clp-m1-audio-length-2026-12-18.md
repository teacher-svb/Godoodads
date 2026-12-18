---
id: "clp-m1-audio-length-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T20:20:00.000Z"
modified: "2026-12-18T20:20:00.000Z"
completedAt: null
labels: ["v1.0.0", "m1", "runtime"]
order: "c2d"
---
# CLP M1: separate audio length

Board request of 2026-12-18: the option to keep less audio than video, e.g. a 30 s video with only 5 s of audio.

- Setting `godooclip/audio_seconds` (default = clip length; clamped to 0..clip length; 0 = no audio, like `record_audio` off).
- The audio ring keeps only that long, so less memory too (5 s ≈ 1.9 MB against 11.5 MB at 48 kHz).
- **The audio sits at the end of the clip** (board choice): the `.mp4` audio track covers the whole clip, silent until the last N s. The save already pads silence where the ring holds nothing, so the save step needs no change.
- Brief §4.3 and §5.

**Acceptance:**
- With `audio_seconds` = 5 and a 30 s clip: the `.mp4` has h264 + aac, both ~30 s long; `silencedetect` finds the demo's ticks only in the last ~5 s.
- Core tests for the setting's checks; the ring capacity follows the setting.
