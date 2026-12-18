---
id: "clp-m0-capture-ffmpeg-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T17:30:00.000Z"
modified: "2026-12-18T17:30:00.000Z"
completedAt: null
labels: ["v1.0.0", "m0", "adapters", "runtime"]
order: "c1"
---
# CLP M0: capture node, ffmpeg process and SaveClip

Split off `clp-m0-capture-video-ring` (2026-12-18). Spec: `docs/briefs/godooclip.md`.

- `ClipRecorder` node (Runtime): SubViewport copy of the root viewport (default 960×540) through a TextureRect; capture paced by time at the fps setting (30).
- `RenderingDevice.TextureGetDataAsync` through `RenderingServer.TextureGetRdTexture`; ffmpeg pix_fmt from the RD format (rgba/bgra 8-bit, rgba16f); an unknown format gives one error and stops.
- No RenderingDevice (Compatibility): one warning, the node disables itself.
- ffmpeg `Process`: ArgumentList, CreateNoWindow, writer thread that sends one frame per 1/fps clock tick (newest frame, or the last one repeated; brief §4.2 timestamps), stdout reader into `TsClipRing`, stderr tail for errors; stop on exit/quit (close stdin, wait 2 s, kill).
- Encoder probed from `ffmpeg -encoders`: `libopenh264` first, else `libx264 -preset ultrafast -sc_threshold 0` (dev only; without it x264 adds keyframes at scene cuts); `-g fps`, `-f mpegts pipe:1`.
- Project settings `godooclip/*`: size, fps, seconds, ffmpeg path (empty = next to the executable, then PATH).
- `SaveClip(path)` writes the ring snapshot as `.ts`; demo `demo/godooclip/clip_demo.tscn`.

**Build tasks:**
- [ ] Capture node with async readback and format detection
- [ ] ffmpeg process wrapper
- [ ] `SaveClip` and project settings
- [ ] Demo scene

**Acceptance:**
- The demo saves a `.ts` that plays.
- Compatibility renderer: one message, no errors, no capture.
- Below the fps setting (`Engine.MaxFps = 20`, fps 30) a clip covers the same real time as its duration, within 1 s (on-screen timer).
