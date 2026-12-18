---
id: "clp-m3-mjpeg-runtime-2026-12-19"
status: "todo"
priority: "high"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T23:25:27.000Z"
modified: "2026-12-18T23:25:27.000Z"
completedAt: null
labels: ["v1.0.0", "m3", "runtime", "feature"]
order: "c68"
---
# CLP M3: recorder on the JPEG encoder thread

The recorder uses its own encoder thread instead of the ffmpeg pipe:
- The readback hands RGBA frames to a background thread, which encodes them with `Image.SaveJpgToBuffer` into the `JpegRing`.
- The pacer (one frame per tick, repeats when the game is slow), the audio ring, the audio clock, the report flow and the popup stay.
- The save writes the `.avi` (video plus Master bus audio) on a background task. `ClipReporter.ClipFileName` becomes `clip.avi`.
- An encoder error ends in `Fail`, as in `clp-m3-recorder-failure`.
- A new setting for JPEG quality (default to be settled in the spike).

**Acceptance:** engine tests pass. The nested-KWin demo report gives a `clip.avi` that VLC and ffprobe open, with about 30 s of video and sound, and the sync check passes.
