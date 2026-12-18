---
id: "clp-m0-measure-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T17:30:00.000Z"
modified: "2026-12-18T16:25:00.000Z"
completedAt: "2026-12-18T16:25:00.000Z"
labels: ["v1.0.0", "m0", "runtime", "performance"]
order: "c2"
---
# CLP M0: measure frame cost and check clips with ffprobe

Split off `clp-m0-capture-video-ring` (2026-12-18). Measure in the demo of `clp-m0-capture-ffmpeg`: game-side frame cost (with and without the recorder), ffmpeg CPU, clip size.

## Plan (approved 2026-12-18)
**Reuse:** `clip_demo.tscn` and its user args, the recorder stats, the nested-kwin runner; brief §10 method (median frame time with/without capture, 1500 meshes, 1080p). Nothing in the repo measures frame times yet.

- Demo args: `--load=N` (extra spinning meshes), `--no-recorder` (baseline), `--measure=W,S` (after W s warm-up, S s of frame times: median/p95/p99/max, process/render ms, GC counts and pause time, recorder stats in one line).
- `demo/godooclip/tools/measure.sh`: matrix in an isolated nested kwin at 1920×1080, load 1500 with/without recorder, 3 runs each; ffmpeg CPU and peak RSS from `/proc`; 40 s run saves a clip for ffprobe and its size. CLAUDE.md command line.
- Separate render thread: one run with `--render-thread separate`; disable cleanly or use `CallOnRenderThread` (own card if more than a few lines).
- GC: if pauses show in p99/max, recycle readback buffers through a small pool; else record the numbers.
- Not covered: openh264 (M3), Windows, other GPUs; nested kwin spikes, so medians are compared.

**Acceptance:**
- `ffprobe` reads a saved clip as H.264, 28–32 s, at the configured size.
- Game-side cost at most ~1 ms per frame at 960×540 in the demo (measured, numbers in the Result).

**Added 2026-12-18 (review of `clp-m0-capture-ffmpeg`):**
- Check the recorder with `rendering/driver/threads/thread_model` = Separate. The RD calls from the main thread (`TextureGetRdTexture`, `TextureGetFormat`, `TextureGetDataAsync`) may be refused there. If so, disable cleanly with one message or use `RenderingServer.CallOnRenderThread`.
- Measure the GC effect of one new `byte[]` per readback (~2 MB at 960×540).

## Result (2026-12-18)

**Setup:** Godot 4.7.2, Forward+ Vulkan, Radeon 780M, nested kwin at 1920×1080, vsync off, uncapped. 1500 extra cubes (`--load=1500`), clip 960×540 at 30 fps, libx264 ultrafast/zerolatency (system ffmpeg). Each run has 10 s of warm-up, then 20 s measured; 3 runs per mode (`demo/godooclip/tools/measure.sh 3`).

**Frame time (ms), 3 runs each:**
- Without recorder: median 0.80 / 0.78 / 0.80, p95 1.22 / 1.19 / 1.21, p99 1.53 / 1.49 / 1.52.
- With recorder: median 0.94 / 0.91 / 0.92, p95 1.62 / 1.61 / 1.61, p99 2.72 / 2.66 / 2.60.
- **Game-side cost: +0.13 ms median** (limit ~1 ms), +0.4 ms p95, +1.1 ms p99. Max ~100 ms in both modes (nested compositor spikes, as in the research).
- Readback request 0.05 ms on the main thread; render CPU 0.19 → 0.20 ms, GPU 0.47 → 0.49 ms; no readbacks dropped.
- GC: about 85 collections in 20 s with the recorder (1 without), each counted in gen0, gen1 and gen2. Pause total +35 ms per 20 s. This is the p99 cost. A buffer pool is not possible: Godot's marshaller allocates each `byte[]`. `System.GC.LOHThreshold` = 8 MB in the csproj changed nothing (85 gen2; csproj reverted). Follow-up: idea card `clp-idea-readback-gc`.
- ffmpeg: **0.20 cores**, peak RSS **91 MB**.
- Frames: 898 sent per 30 s window, ~13% repeats (105–124) even at ~1200 fps, 7–9 replaced. The cause is phase drift between the readback requests and the writer ticks; idea card `clp-idea-capture-phase`.

**Clip** (40 s run, saved): ffprobe **h264, 960×540, 30.87 s, 10.2 MB** (passes 28–32 s).

**Separate render thread** (`--render-thread separate`): the RD texture calls are refused off the render thread ("texture_get_format can only be called from the render thread"). The recorder then reported a misleading "format R8Unorm" error. Fixed in `ClipRecorder._Ready`: when `RenderingServer.IsOnRenderThread()` is false, it gives one warning and does not record. Rerun: one warning and no godooclip errors. The remaining `finalize ... render thread` error at exit also appears with `--no-recorder`, so it is the engine's. Safe mode still records (5 s run: Ok). Support for the mode: idea card `clp-idea-separate-render-thread`.

**Code:** `ClipDemo` args `--load=N`, `--no-recorder`, `--measure=W,S` (load cubes cached, so the demo itself does not allocate per frame). The `FfmpegPipe.ProcessorTime` / `PeakMemoryBytes` and `ClipRecorder.FfmpegCpuSeconds` / `FfmpegPeakMemoryBytes` replace the planned `/proc` sampling: same numbers, and they work on Windows too. `demo/godooclip/tools/measure.sh` and a CLAUDE.md command line. I dropped the `Performance.TimeProcess` column: its unit did not match the frame times (81 on 1.5 ms frames).

**Checks:** Core tests 687 passed, gdUnit4 `~Clip` 1 passed, build without warnings.

**Not verified:** openh264 (M3), Windows, other GPUs, a GPU-bound scene (here the GPU had 0.5 ms per frame; the research scene had 6.8 ms frames).
