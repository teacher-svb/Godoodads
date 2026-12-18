---
id: "clp-m0-capture-ffmpeg-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T17:30:00.000Z"
modified: "2026-12-18T17:00:00.000Z"
completedAt: "2026-12-18T17:00:00.000Z"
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

## Plan (approved 2026-12-18)
**Reuse:** godooflip's runtime layout (Core/ Runtime/ Editor/, empty `[Tool]` plugin, plugin.cfg) and `TsClipRing`. Nothing in the repo runs processes or registers project settings; editor_tools_common has no runtime helpers for this, so those pieces are new.

- Core (unit tested): `FramePacer` (frames due per tick, newest or repeat, counts repeats/replaced, catches up after a blocked write), `FfmpegArgs` (argument list, encoder choice from `-encoders`), `PixelFormats` (format to pix_fmt and bytes per pixel), `ClipSettings` defaults.
- `Runtime/ClipRecorder.cs` (global class, ProcessMode Always): Compatibility check, SubViewport + TextureRect of the root texture (one frame behind, accepted), async readback into a latest-frame slot, writer thread on a Stopwatch clock, stdout reader into the ring, stderr tail, ffmpeg lookup (setting, next to executable, PATH), stop on exit/quit, `SaveClip(path)` through FileAccess, stats for the measure card.
- Editor plugin registers `godooclip/clip_size`, `fps`, `clip_seconds`, `ffmpeg_path`; the recorder reads them with defaults.
- Demo `demo/godooclip/clip_demo.tscn`: moving shapes, on-screen timer, F9 saves, F2 toggles MaxFps 20, stats label.
- Verification: build, Core tests, gdUnit4 disable test under the dummy renderer, headless editor load, nested-kwin demo run with ffprobe, MaxFps 20 timing run, Compatibility run. Only libx264 here.

**Build tasks:**
- [x] Capture node with async readback and format detection
- [x] ffmpeg process wrapper
- [x] `SaveClip` and project settings
- [x] Demo scene

**Acceptance:**
- The demo saves a `.ts` that plays.
- Compatibility renderer: one message, no errors, no capture.
- Below the fps setting (`Engine.MaxFps = 20`, fps 30) a clip covers the same real time as its duration, within 1 s (on-screen timer).

## Result (2026-12-18)

- **Core** (`Godoodads.Clip.Core`): `FramePacer` (frame n due at n/fps, catch-up capped at the clip length, skips counted), `FrameSlot<T>` (newest frame only, counts replaced), `FfmpegArgs` (encoder choice, argument list, lookup: setting, next to the executable, PATH), `PixelFormats` (R8G8B8A8/B8G8R8A8 UNORM+sRGB, A2B10G10R10 → x2bgr10le, R16G16B16A16 float → rgbaf16le), `ClipSettings` (keys, defaults, even sizes). 13 new tests in `tests/Core.Tests/ClipRecorderCoreTests.cs`.
- **Runtime** `ClipRecorder` (global class, ProcessMode Always), as planned. x264 runs with `-tune zerolatency` as well, so frames leave the encoder at once and a save holds the last moments: the clip ended 0.14 s before the save call.
- **Editor**: `plugin.cfg` (1.0.0) and `GodooclipPlugin` register `godooclip/clip_size`, `fps`, `clip_seconds`, `ffmpeg_path`; the plugin is enabled in `project.godot`.
- **Demo** `demo/godooclip/clip_demo.tscn`: shapes, a large timer, stats, F9 save, F2 MaxFps 20/unlimited; user args `--max-fps=N --save-after=S --quit` for unattended runs.
- **Engine test** `tests/godooclip/ClipRecorderTests.cs`: under the headless dummy renderer (no RenderingDevice) the recorder does not record, does not process, adds no viewport and `SaveClip` returns Unavailable.

**Checks** (Godot 4.7.2, Forward+ Vulkan, Radeon 780M, nested kwin 1280×720, libx264 from the system ffmpeg):
- `dotnet test tests/Core.Tests`: 678 passed. gdUnit4 `~Clip`: 1 passed. Build: no warnings. Headless editor load: no godooclip errors.
- 60 fps run, save after 36 s: ffprobe h264 960×540, 30 fps, **30.60 s**, 918 frames, 4.3 MB; `ffmpeg -f null` decodes without warnings. Timer in the first frame 5.23, in the last 35.87: **30.64 s** of real time (difference 0.04 s). Sent 1069, repeated 99, replaced 13, readback dropped 0, mean request 0.022 ms.
- **MaxFps 20** (fps 30): 30.97 s, 929 frames; timer 4.87 → 35.77 = **30.90 s** (difference 0.07 s, limit 1 s). Repeated 363 of 1081.
- **Compatibility** (`--rendering-method gl_compatibility`): one warning, no errors, `SaveClip` Unavailable.
- The 2 leaked ObjectDB instances at exit are DisplayServer and NativeMenu (seen with `--verbose`, in every run, also without capture): engine, not the recorder.

**Not verified:** openh264 (none on this machine; M3). HDR formats (rgbaf16le, x2bgr10le) not seen in a real run; the texture here was rgba. Windows (`CreateNoWindow`). ffmpeg exiting by itself mid-run (error path written, not triggered). Frame-cost numbers are for `clp-m0-measure`.

**Notes:**
- The ClipRecorder starts in `_Ready` only; a recorder removed and added again stays stopped (M2's autoload makes this moot).
- Each readback allocates a new `byte[]` (2 MB at 960×540, ~60 MB/s of garbage); check the GC effect in `clp-m0-measure`.
- The 4.7.2 editor rewrites `Godoodads.csproj` to `Godot.NET.Sdk/4.7.2` on every run (backlog `repo-sdk-version-rewrite`); reverted each time. CLAUDE.md's Godot path still names 4.7 (only 4.7.2 and 4.8 are installed). `.runsettings.example` has `--settings` inside an XML comment, which `dotnet test` rejects ("An XML comment cannot contain '--'"); copied the main checkout's `.runsettings` instead.

### Review (stern-reviewer, 2026-12-18)
Verdict: changes requested, one major finding and six nits. The reviewer found no defect in the threading, shutdown order, pipe draining, timing or pixel mapping. Fixed, as the board chose:
1. **Process code untested (major):** the process, the writer and reader threads, `Stop()` and the early-exit path moved into `Core/FfmpegPipe.cs` (no engine objects). `ClipRecorder` is now a thin wrapper. 8 tests in `tests/Core.Tests/ClipFfmpegPipeTests.cs` use stub shell scripts. They check that the frame count follows the clock (one frame per 1/50 s of measured time, all repeats after one put), that new frames go out in order, a clean stop in < 1.5 s, a kill of a process that never reads stdin (< 4 s with a 300 ms grace), an early exit reported with its stderr lines, a missing executable, stdout reaching the ring, and the probe timing out. Mutation check: without `Kill` the stop test fails. The tests repeated 5 times without a failure; they are skipped off Unix.
2. **stderr tail order:** `Fail` stops ffmpeg first. `Stop` waits for the async stderr reader (a parameterless `WaitForExit` after the exit), then the message gets the tail.
3. **ffmpeg_path fallback:** a set path that is missing gives a warning and falls back to next to the executable, then PATH (`Locate(..., out settingMissing)`, 1 new test). Brief §4.2 updated.
4. **HDR mappings dropped:** rgbaf16le and x2bgr10le removed. The recorder's SubViewport is never HDR, and float data would be linear light. Brief §4.1 updated.
5. **Probe off the main thread:** the encoder probe and the ffmpeg start run in a `Task`; `_Process` picks up the result. `Stop` waits for a pending start.

Not fixed here: the Separate render thread model (unverified, needs a window) goes to `clp-m0-measure`. README and CHANGELOG are M3 (brief §7).

After the fixes: Core tests **687 passed**, gdUnit4 `~Clip` 1 passed, build without warnings. Demo rerun (12 s): h264 960×540, 11.9 s, decodes cleanly, no ffmpeg left running.
