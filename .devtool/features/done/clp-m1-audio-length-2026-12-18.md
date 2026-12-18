---
id: "clp-m1-audio-length-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T20:20:00.000Z"
modified: "2026-12-18T22:20:00.000Z"
completedAt: "2026-12-18T22:20:00.000Z"
labels: ["v1.0.0", "m1", "runtime"]
order: "c2d"
---
# CLP M1: separate audio length

Board request of 2026-12-18: the option to keep less audio than video, e.g. a 30 s video with only 5 s of audio.

- Setting `godooclip/audio_seconds` (default = clip length *(implemented as −1 = whole clip, since the clip length is a separate setting)*; clamped to 0..clip length; 0 = no audio, like `record_audio` off).
- The audio ring keeps only that long, so less memory too (5 s ≈ 1.9 MB against 11.5 MB at 48 kHz).
- **The audio sits at the end of the clip** (board choice): the `.mp4` audio track covers the whole clip, silent until the last N s. The save already pads silence where the ring holds nothing, so the save step needs no change.
- Brief §4.3 and §5.

**Acceptance:**
- With `audio_seconds` = 5 and a 30 s clip: the `.mp4` has h264 + aac, both ~30 s long; `silencedetect` finds the demo's ticks only in the last ~5 s.
- Core tests for the setting's checks; the ring capacity follows the setting.

## Result
Trivial card: every choice was fixed in the description.
- **`ClipSettings`:**
  - `AudioSecondsKey`, `DefaultAudioSeconds = -1`.
  - `SanitizeAudioSeconds(audio, clip)`: negative or NaN → whole clip, 0 → none, else capped at the clip.
  - `AudioRingSeconds`: clip + 2 s for whole-clip audio, else exactly N.
- **Plugin:** registers `godooclip/audio_seconds` (range −1..300 s).
- **`ClipRecorder`:** gains `AudioSeconds`, skips audio at 0 and sizes the `PcmRing` by it. The save is unchanged: it already pads silence before the ring's oldest frame.
- **Brief:** §5 updated.

**Checks:**
- Core 717 passed (6 new); build without warnings.
- Demo with `audio_seconds=5` (temporary `override.cfg`, removed) and a 30 s clip, Dummy driver:
  - h264 30.90 s + aac 30.88 s.
  - `silencedetect` finds silence from 0 to 26.06 s, then the ticks at 26.06, 27.07, 28.00, 29.02, 30.04 s: only the last ~5 s are audible.
