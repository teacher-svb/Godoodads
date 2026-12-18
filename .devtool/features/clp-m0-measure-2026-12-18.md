---
id: "clp-m0-measure-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T17:30:00.000Z"
modified: "2026-12-18T16:00:00.000Z"
completedAt: null
labels: ["v1.0.0", "m0", "runtime", "performance"]
order: "c2"
---
# CLP M0: measure frame cost and check clips with ffprobe

Split off `clp-m0-capture-video-ring` (2026-12-18). Measure in the demo of `clp-m0-capture-ffmpeg`: game-side frame cost (with and without the recorder), ffmpeg CPU, clip size.

**Acceptance:**
- `ffprobe` reads a saved clip as H.264, 28–32 s, at the configured size.
- Game-side cost at most ~1 ms per frame at 960×540 in the demo (measured, numbers in the Result).

**Added 2026-12-18 (review of `clp-m0-capture-ffmpeg`):**
- Check the recorder with `rendering/driver/threads/thread_model` = Separate. The RD calls from the main thread (`TextureGetRdTexture`, `TextureGetFormat`, `TextureGetDataAsync`) may be refused there. If so, disable cleanly with one message or use `RenderingServer.CallOnRenderThread`.
- Measure the GC effect of one new `byte[]` per readback (~2 MB at 960×540).
