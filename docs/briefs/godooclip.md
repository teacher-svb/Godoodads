# Project Godoodads: Godot Editor Tools

## Sub-project 6: godooclip

**Decisions by:** the board (Syndias)
**Status:** plan approved on 2026-12-18 (Edugame card `addon-playtest-clip-2026-12-18`); this brief written in M0. Milestones M0–M3 in §7, tracked in the epic `godooclip` with the labels `v1.0.0` and `m0` to `m3`.
**Reference material:** the research of 2026-12-18 on the Edugame card (measurements in §10). No third-party code is used.

---

### 1. Context

Playtesters find bugs and confusing moments that are hard to describe afterwards. A recording of the last half minute before they press a button shows what happened. Recording all the time costs too much disk and CPU; a rolling buffer in memory costs neither, as long as the game side of the work stays small.

Existing addons that were considered and don't fit: `Sanmopre/godot_streaming` (no audio, no rolling buffer) and *Playtest Reporter Pro* on itch.io (needs ffmpeg on the tester's PATH, Godot 4.5).

---

### 2. Goal

Deliver a C# runtime addon for playtest builds. It keeps the last ~30 seconds of gameplay video and audio in memory. When the game asks for it, the clip is written to disk, and a default popup asks the playtester for a message. It works on desktop platforms, and only in builds with a `playtest` feature tag; a release build carries the recorder's classes but starts nothing. (Until 2026-12-19 it bundled ffmpeg for Windows and Linux; §4.6.)

---

### 3. Technical baseline

| Item | Decision |
|---|---|
| Engine | Godot 4.7 or later, .NET build, Forward+ or Mobile (needs a `RenderingDevice`) |
| Language | C# |
| Addon | `addons/godooclip/`, namespace `Godoodads.Clip`, release tag `godooclip-v<version>` |
| Usage | **Runtime**, like godooflip. The editor plugin registers the project settings and the autoload |
| Capture | Downscaled `SubViewport` copy of the root viewport (default 854×480 at 20 fps), async GPU readback |
| Encoder | Godot's own JPEG encoder (`Image.SaveJpgToBuffer`) on a background thread; MJPEG `.avi` with 16-bit PCM (§4.6). Until 2026-12-19: a bundled LGPL ffmpeg with openh264 |
| Buffer | JPEG frames in a ring keyed by frame number (`JpegRing`). Until 2026-12-19: MPEG-TS cut at keyframes |
| Testing | Core unit tests without the engine (rings, AVI writer, pacing), demo scene with measurements, `ffprobe` on saved clips |

#### Layout

```
addons/godooclip/
  plugin.cfg, README.md, CHANGELOG.md
  Core/        JpegRing, PacedEncoder, AviWriter, audio PCM ring and clock, report flow
  Runtime/     ClipRecorder (capture, encoder thread, save), autoload and popup (M2)
  Editor/      Plugin: project settings and the autoload
demo/godooclip/
```

---

### 4. Functional requirements

#### 4.1 Capture (M0)

- A `SubViewport` at the clip size holds a `TextureRect` that shows the root viewport's texture, so the GPU downscales and the HUD is included. The readback cost does not depend on the window size (a 4K monitor with `canvas_items` stretch gives a 4K root texture).
- Frames are read with `RenderingDevice.TextureGetDataAsync` (through `RenderingServer.TextureGetRdTexture`), paced by time at the fps setting (default 20, so every third frame at 60 fps; was 30 until `clp-m0-clip-size`). The synchronous `Texture2D.GetImage()` blocks 11–13 ms and is not used.
- The pixel format is read at runtime from the RD texture (RGBA or BGRA, 8-bit); BGRA is swapped to RGBA before the JPEG encoder (§4.6; until M3 it was passed to ffmpeg as its `pix_fmt`). An unknown format gives one error and stops the recorder. The recorder's SubViewport is never HDR, so the copy is 8-bit even when the game renders in HDR; float formats would hold linear light and need a conversion first, so they are not mapped (review of `clp-m0-capture-ffmpeg`).
- Under the Compatibility renderer there is no `RenderingDevice`: the recorder disables itself with one clear warning and no errors.

#### 4.2 Encoder and ring (M0)

**Replaced by §4.6 (2026-12-19):** the ffmpeg process and the TS ring below are gone; the pacing (one frame per tick, repeats, skips) lives on in `PacedEncoder`. Kept as history.

- ffmpeg runs as a child process: arguments as a list (paths with spaces), `CreateNoWindow` on Windows, raw frames on stdin, `-g <fps>` (one keyframe per second), MPEG-TS on stdout. stderr is drained into a short tail for error messages. On quit, stdin is closed, then ffmpeg gets 2 s before it is killed.
- **Timestamps follow the clock, not the capture.** ffmpeg's rawvideo input stamps each frame from its count at `-framerate`, so a missing frame would shorten video time against real time, the ring (which trims by PTS) would hold more than the clip length, and audio (M1, wall time) would drift. So the writer thread sends exactly one frame per 1/fps tick of a monotonic clock: the newest captured frame, or the previous one again when the game delivered none in time (slow frames, readback late). Frames that arrive faster are replaced by newer ones, never queued. When stdin blocks because ffmpeg falls behind, the writer catches up with repeats of the last frame so the count stays tied to time; repeats and replaced frames are counted for the measurements.
- The encoder is probed from `ffmpeg -encoders`: `libopenh264` first (1 Mbit/s, so about 3.75 MB per 30 s), else `libx264 -preset superfast -crf 28` (developer machines only; GPL).
- C# keeps stdout in a ring of whole GOPs. A GOP starts at a video packet with `payload_unit_start` and `random_access_indicator`. The oldest GOPs are dropped while the rest still covers the clip length, so a clip is between the length and the length plus one second. The latest PAT and PMT are kept so every snapshot is a valid stream.
- `SaveClip(path)` writes the snapshot as a video-only `.ts` (M0); from M1 the save produces an `.mp4` with audio.
- ffmpeg path is a project setting; empty means next to the executable, then PATH. A set path that does not exist (a developer's absolute path on a tester's machine) gives a warning and falls back to the same search.
- The encoder probe and the ffmpeg start run on a background task, so the game's first frames never wait for them.

#### 4.3 Audio (M1)

An `AudioEffectCapture` added to the Master bus at runtime keeps 30 s of PCM (about 11 MB). At save, a second ffmpeg run copies the video stream and adds the audio into an `.mp4`, in sync within one video frame.

- **One clock** (`ClipClock`, Stopwatch seconds) for both streams. Both streams are timed by when the player sees or hears them.
  - **Audio:** each pull of the capture buffer anchors the first frame of the last mix chunk to the time of that mix plus the driver's output latency. `AudioClock` fits a line through quarter-second medians of the anchors over the clip (offset and the mixer's real rate; the Dummy driver mixes about 0.3 % slow) and maps any audio frame to the clock.
  - **Video:** stream frame k was sent at tick k (plus the ticks skipped after a long stall) of the writer's clock. The picture it carries is the previous frame's (the copy SubViewport renders before the root viewport), stamped with that frame's process time, on average `MeanContentDelay` before it was sent. So the clip's first frame showed at writer start + tick / fps − mean delay (`ClipClock.ShownAt`).
- `SaveClip(path)` returns at once (Busy while a save runs, Unavailable while nothing is buffered); a background task writes the file and `ClipSaved(path, error)` follows on the main thread. `.mp4` gets the audio, `.ts` stays video-only, `.mp4` without audio (setting off, or nothing recorded yet) copies the video only. Frames the capture effect discards during a long freeze are kept as silence, so older audio keeps its time.
- **Output latency is part of the timing (by design):** with Bluetooth headphones the driver reports 150–200 ms, and the clip's sound is that much later than the picture, as the player heard it (measured in `clp-m3-mjpeg-review`: +165 to +190 ms, the same before and after the MJPEG switch; on the wired output +4.5 to +12.9 ms).
- **Known limit:** when the game adds or removes an effect on the Master bus while recording, Godot re-creates the effect instances and the capture loses frames without counting them. The `AudioClock` line fit spreads that step over the whole clip: a loss of s ms skews audio by up to ±s/2 around the change, early after it and late before it (measured 27–67 ms mean in `clp-m1-sync-check`; backlog `clp-idea-audio-gap-fill`).
- The mux reads the `.ts` snapshot from a temp file and the audio from stdin (f32le stereo), copies the video, encodes AAC 96 kbit/s and stops at the shorter stream. ffmpeg starts each input at 0, so the audio handed over starts at the clip's first frame, with silence where none was recorded.

#### 4.4 Save flow and popup (M2)

One autoload with `SaveClip()`, a `ClipSaved` signal and a hook for extra files and text. The default popup on its own `CanvasLayer` asks for a message and shows the report folder `user://playtest/<timestamp>/` (clip, `message.txt`, extra files). It works with keyboard and controller. The game decides the trigger (Edugame: F9 / controller Select) and the pause.

As built (`clp-m2-save-popup`):
- **Autoload `Godooclip`** (class `ClipReporter`, added and removed with the plugin) owns the `ClipRecorder`. It records by itself only when `godooclip/enabled` is on (default **off**, board decision 2026-12-19), so enabling the addon costs nothing; otherwise the game calls `StartRecording()` / `StopRecording()` (for example from a debug menu), and `Report()` returns Unavailable while nothing records. The demo starts it itself. It is not a GlobalClass, so GDScript sees the autoload name; C# uses `ClipReporter.Instance`.
- **`Report()`** cuts the clip at the call, so it ends at the trigger and not after the typing. It writes `clip.avi` (`clip.mp4` until §4.6) into `<report_folder>/<yyyyMMdd_HHmmss>/` (with `_2`… if the folder is taken) and opens the popup. **`SendReport(message)`** does the same without the popup. Both return Busy or Unavailable like `SaveClip`, and then leave no folder.
- **Hooks:**
  - `ReportCollecting(folder)` fires before `message.txt` is written; handlers write their own files there.
  - `SetReportText(key, value)` adds a line to every `message.txt` (an empty value removes it).
  - `ReportSaved(folder, error)` fires when both are written; `PopupOpened` / `PopupClosed` tell the game about the popup, and `PauseTree` (default off) lets the popup pause the tree.
- **A failed recorder** (`clp-m3-recorder-failure`):
  - When the encoder stops (an encode that throws; until §4.6: ffmpeg missing or ended), or the texture can't be used, the recorder stops by itself.
  - Its rings stay, so a report still saves the clip recorded before the failure, and `message.txt` adds `recorder: stopped (<first line of the error>)`.
  - The autoload's `IsRecording` turns false and it emits `RecordingFailed(message)`. `StartRecording()` replaces the failed recorder, but not while a report is pending.
  - Checked in nested kwin: ffmpeg killed at 12 s, a report at 15 s gave an 11 s clip with sound and the `recorder:` line.
- **Quitting mid-report:** a message already sent is still written when the game quits before the clip's save reports back (the `clip` line says whether the file got finished). The decisions live in Core `ReportFlow`.
- **`message.txt`:** the message (or "(no message)"), `---`, then `key: value` lines: time, project, version, os, godot, clip, and the game's texts.
- **Popup:**
  - A dim backdrop and a panel with the save state, a text box and the buttons No message and Send. It is processed while paused.
  - Tab and Shift+Tab move focus. Ctrl+Enter sends. Escape or B sends without a message and keeps the clip; there is no discard. After sending, Escape closes.
  - Controller: down leaves the text box (the keyboard's Down only from the last line), and up goes back. Text needs a keyboard, or the virtual keyboard where the platform has one.
  - After sending, it shows the folder and closes after 2 s.

#### 4.5 Export and ffmpeg (M3)

**Replaced by §4.6 (2026-12-19):** nothing is copied into exports any more, and the export plugin, the fetch script, the build scripts and their workflow are deleted. What stays is the feature-tag gate: an exported build records only with `godooclip/feature_tag`. Kept as history.

An `EditorExportPlugin` copies ffmpeg next to the executable only for presets with the `playtest` feature. `tools/fetch_ffmpeg.py` downloads pinned LGPL builds with openh264 (Windows and Linux x64) into a git-ignored folder; ffmpeg is never committed. The licence text and the source link go into the export.

**As built (M3, `clp-m3-export-ffmpeg`):**
- **Feature gate:**
  - The setting `godooclip/feature_tag` (default `playtest`) decides both halves.
  - At export, `GodooclipExportPlugin` copies `ffmpeg(.exe)`, `ffmpeg-LICENSE.txt` and `ffmpeg-NOTICE.txt` next to the executable, for tagged Windows or Linux x86_64 presets only.
  - At run time, an exported build (no `editor` feature) starts a recorder only with the tag.
  - Godot's C# export compiles every script into one assembly, so a release export keeps the classes, which start nothing (board decision 2026-12-18). Editor runs always may record.
- **Messages:**
  - A tagged preset without fetched ffmpeg gets an error in the export log that names the fetch command.
  - A tagged preset on another platform gets a warning.
- **Our own minimal build** (`clp-m3-minimal-ffmpeg`): BtbN's LGPL builds, used at first, link about 60 libraries in statically and ship only FFmpeg's licence, so their notices could not be met (stern-reviewer). The board chose our own build.
  - `addons/godooclip/tools/ffmpeg-build/`: `build.sh` and `run.sh` run in Docker images pinned by digest.
    - Linux: `Dockerfile.linux64`, manylinux_2_28, so it needs glibc 2.28 like Godot 4.7. libstdc++ and libgcc are linked in.
    - Windows: `Dockerfile.win64`, Debian 13 with mingw-w64, the win32 thread model; it imports system DLLs only.
  - Sources: FFmpeg 9.1 (tarball signature checked against FFmpeg's release key) and openh264 2.7.0, pinned by sha256.
  - Configure: `--disable-everything --disable-autodetect --enable-version3` plus only what `FfmpegArgs` uses:
    - pipe and file; rawvideo and pcm_f32le; the mpegts demuxer;
    - libopenh264 and aac; the mpegts and mp4 muxers;
    - the h264 and aac parsers and bsfs; scale, format, aformat, aresample, null and anull.
  - Size: `ffmpeg` 6.2 MB, `ffmpeg.exe` 6.4 MB (BtbN: 146 and 138 MB); archives of about 2 MB.
  - **Reproducible:**
    - Base images are pinned by digest; Windows packages by version from a fixed snapshot.debian.org date; Linux nasm by version.
    - Images rebuilt without cache gave byte-identical binaries.
    - The workflow publishes only archives whose sha256 matches `fetch_ffmpeg.py`'s pins.
  - **`LICENSE.txt`:**
    - FFmpeg's LGPL v3 and GPL v3, and openh264's BSD-2.
    - The licence header of every compiled FFmpeg file under other terms (libjpeg DCTs with the IJG credit, x86inc.asm under ISC, and others), collected from the build's object files.
    - The GCC runtime exception; on Windows also the mingw-w64 runtime notices.
  - **`NOTICE.txt`:** the versions, the source URLs with their sha256, the build-script tag, the configure line, and the patent note.
  - Published by `.github/workflows/build-ffmpeg.yml` on the tag `godooclip-ffmpeg-<BUILD_ID>` as a GitHub Release, which `release-addon.yml` ignores.
- **The fetch script:** `addons/godooclip/tools/fetch_ffmpeg.py`, standard library only.
  - It pins that release's archives by sha256, and installs the binary, `LICENSE.txt` and `NOTICE.txt` from them in one swap.
  - `--build` builds locally with Docker instead; `--update <tag>` prints new pins.
- **openh264 checked (2026-12-18):** a demo report with BtbN's Linux build encoded with openh264: Constrained Baseline, 742 kbit/s at 854×480, 20 fps, about 2.8 MB per 30 s. It was the first openh264 run.

---

#### 4.6 MJPEG without ffmpeg (M3)

**Board decision 2026-12-19:** godooclip drops ffmpeg and writes its own MJPEG `.avi` with 16-bit PCM sound. The clips only need to play in VLC on the developer's Linux machine. This removes bundling, hosting, licences and patents (§4.5 and §6.6 are replaced). Cards `clp-m3-mjpeg-core`, `-runtime`, `clp-m3-remove-ffmpeg` and `clp-m3-mjpeg-review`.

**Spike results** (`clp-m3-mjpeg-spike`, Godot 4.7.2, demo at 1920×1080 with 1500 cubes, clip 854×480 at 20 fps, nested KWin):
- **Thread safety:** `Image.SaveJpgToBuffer` is safe on several threads at once. Godot 4.7 uses libjpeg-turbo 3.1.3 with a TurboJPEG handle per call and no shared state (`modules/jpg/image_loader_libjpeg_turbo.cpp`). It converts to RGB8 and uses 4:2:0 subsampling. Measured: 4 threads × 600 encodes while the main thread ran gave byte-identical output.
- **Cost:** 4.0–4.3 ms per encode on the writer thread, for about 18 fresh frames a second, so about 0.08 cores. ffmpeg with x264 used 0.13 cores. The game's frame time is the same as with ffmpeg: median 0.93–0.96 ms against 0.89–1.00 ms (0.77–0.90 ms without a recorder). Each encode allocates only its output array.
- **Size per frame:** at quality 0.6 about 19 KB, at 0.75 about 22.5 KB, at 0.9 about 31 KB (sync scene at 0.75: 16 KB). At 0.75 that is about 13.5 MB per 30 s, both in memory and on disk. ffmpeg's process peaked at 90 MB. **Default quality: 0.75.** The demo's small HUD text stays readable at that quality.

**Core classes** (`clp-m3-mjpeg-core`):
- **`JpegRing`:** keeps JPEG frames by the pacer's frame number.
  - A repeat shares the previous array and costs no memory.
  - It trims to `ceil(length × fps)` frames, with a 256 MB cap that counts each array once.
  - `Snapshot(out firstFrame)` fills gaps with the frame before them.
- **`AviWriter.Write(Stream, AviClip)`:** writes the layout below.
  - Float audio is converted to 16-bit with clamping, and cut at the video's end.
  - Sizes are computed first, so the stream need not seek. A clip with no frames, or a file over 1 GiB, is refused before anything is written.

**As built** (`clp-m3-mjpeg-runtime`):
- **`PacedEncoder`** (Core) holds `FfmpegPipe`'s pacing and timing, moved over: one frame per tick, `StartSeconds`, `TickOfFrame` and `MeanContentDelay`, so the save's audio alignment is unchanged.
  - Fresh frames are encoded on its thread and appended to the `JpegRing`; ticks with nothing new are repeats.
  - An encode that throws ends the thread. The recorder then fails with "the JPEG encoder stopped (…)".
- **The encode:** RGBA frames go straight to `Image.CreateFromData(Rgba8)` and `SaveJpgToBuffer(quality)`; BGRA is swapped to RGBA first (`PixelFormats.BgraToRgba`).
  - A C# RGBA→RGB loop cost about 2.5 ms per frame more than Godot's own conversion: 0.12 against 0.07 cores.
- **`SaveClip`** takes `.avi` only. It writes `<path>.partial`, then renames it. The report file is `clip.avi`.
- **Setting:** `godooclip/jpeg_quality` (0.75, clamped to 0.1–1).
- **Measured** in nested KWin (demo at 1920×1080, 1500 cubes, `measure.sh`, 2 runs):
  - Median frame time 0.91 and 0.94 ms with the recorder, against 0.79 and 0.80 ms without.
  - The encoder uses 0.072–0.074 cores, and the ring holds 11.7 MB.
  - A 30 s report is `clip.avi`: 600 frames, 30.0 s, 18.1 MB (5.3 MB of it 44.1 kHz audio). ffmpeg decodes it without errors.
- **Sync check** (Dummy driver, uncapped, 4 runs): mean −1.4, −8.1, −9.3 and +1.3 ms; largest offset per run 70, 137, 75 and 131 ms. These are within M1's acceptance for means (±20 ms). Dummy uncapped already went up to 123 ms there, because of its 93 ms mix chunks.
- **Encoder failure** (scratch copy whose encoder throws after 12 s): the report at 15 s holds 12.05 s of video and sound, and its `recorder:` line names the error.

**AVI layout** (AVI 1.0, enough below 1 GB; tried out in the spike with `write_avi.py`):
- `RIFF 'AVI '`, then `LIST 'hdrl'`:
  - `avih`: µs per frame, flags `AVIF_HASINDEX | AVIF_ISINTERLEAVED` (0x110), total frames, 2 streams, width and height.
  - Video: a `LIST 'strl'` with `strh` (`vids`, `MJPG`, scale 1, rate = fps, length = frames) and `strf` (BITMAPINFOHEADER, 24 bit, `MJPG`).
  - Audio: a `LIST 'strl'` with `strh` (`auds`, scale 4, rate = 4 × sample rate, sample size 4, length = sample frames) and `strf` (WAVEFORMATEX PCM, 2 channels, 16 bit, cbSize 0).
- `LIST 'movi'`, one second at a time: a `01wb` chunk with the second's audio, then that second's `00dc` JPEG chunks. Odd sizes are padded to even.
- `idx1`: one 16-byte entry per chunk (id, flags 0x10, offset from the `movi` fourcc, size).
- A repeated frame is written again (about 10% of frames). An index entry pointing back to the earlier chunk could save that, but it is not standard.
- The sample rate comes from the audio ring (44.1 kHz with the Dummy driver, 48 kHz otherwise).
- **Checked:**
  - ffprobe and a full ffmpeg decode report no errors. Their one note, "Guessed Channel Layout: stereo", can be avoided with WAVE_FORMAT_EXTENSIBLE if wanted.
  - The flash/beep sync is identical to the H.264 clip of the same run (mean +7.9 ms).
  - VLC 3.0.24 (flatpak) played it from a seek to 20 s: the first frame matches the AVI's frame at 20 s, and it decoded 4 s of sound.

### 5. Settings

Project settings under `godooclip/`: enabled (default off: record from the start), clip size (default 854×480), fps (default 20), clip length in seconds (default 30), report folder (default `user://playtest`), JPEG quality (default 0.75, 0.1–1; §4.6), record audio (default on), audio length in seconds (default −1: the whole clip; N keeps only the clip's last N s of sound, with silence before, and an audio ring of N s; 0 records none; board decision 2026-12-18, `clp-m1-audio-length`), feature tag (default `playtest`: exported builds record only with it; M3). The ffmpeg path setting went with ffmpeg (§4.6). The clip size and fps defaults kept the H.264 clips small (board decision 2026-12-18, `clp-m0-clip-size`) and keep the MJPEG ring at about 12 MB. The recorder reads them with defaults, so it works with the plugin disabled.

---

### 6. Known pitfalls

Pitfalls 4–7 concern the ffmpeg encoder, replaced in M3 (§4.6); they are kept as history.

1. Sync readback (`GetImage`) stalls the GPU pipeline for 11–13 ms at any resolution (§10).
2. The root viewport's size follows the window, not the project's base size, under `canvas_items` stretch.
3. The RD texture format differs per machine and per HDR setting; never assume RGBA8.
4. Windows: a console process opens a window unless `CreateNoWindow` is set; a pipe that is not drained (stdout or stderr) blocks ffmpeg.
5. x264 is GPL. Shipping it as a separate executable would be possible with the licence and source, but the board chose an LGPL build with openh264.
6. **H.264 patents are not settled by the licence choice.** openh264's BSD licence covers copyright only. Cisco pays the H.264 patent royalties only for the openh264 binaries Cisco distributes itself; an ffmpeg build that compiles openh264 from source (as the usual LGPL builds do) is not covered. The options were: accept the risk for playtest-only builds sent to a few testers; have ffmpeg load Cisco's binary (`libopenh264` as a shared library downloaded from Cisco); or use a patent-free codec (VP8/VP9/AV1 cost far more CPU, §10). **Board decision 2026-12-18 (M3):** accept the risk for playtest builds, and say so in the README and in `ffmpeg-NOTICE.txt`.
7. SmartScreen and antivirus may react to a bundled `ffmpeg.exe` (checked on the Edugame card `addon-playtest-clip-windows-test`).

---

### 7. Milestones

Each milestone ends with a board review card.

| # | Milestone | Content |
|---|---|---|
| M0 | Video ring | This brief, the TS ring in Core, capture node, ffmpeg process, `SaveClip` to `.ts`, demo, measurements |
| M1 | Audio | PCM ring, mux into `.mp4`, sync check with a beep-and-flash demo |
| M2 | Save flow | Autoload, `ClipSaved`, extra-file hook, default popup, report folder |
| M3 | Export and release | Feature-tag gate, recorder failure, MJPEG `.avi` without ffmpeg (§4.6), README, CHANGELOG, 1.0.0 |

---

### 8. Acceptance criteria

- `ffprobe` reads a saved clip as H.264, 28–32 s, at the configured size. (M0; since M3 MJPEG in `.avi`)
- A clip saved while the demo runs below the fps setting (for example `Engine.MaxFps = 20` with fps 30) covers the same real time as its duration, within 1 s: a timer shown in the frame reads the same span as ffprobe's duration. (M0)
- The game side costs at most ~1 ms per frame at 960×540 in the demo, measured. (M0)
- Compatibility renderer: one message, no errors, no capture. (M0)
- Audio and picture in sync: mean offset within ±20 ms, and every beep/flash pair within ±100 ms on a real audio driver (board decision 2026-12-18, `clp-m1-sync-check`; was "within one video frame"). Measured with `tools/sync_check.sh`. (M1)
- One call gives a report folder with the clip (`.avi` since M3) and the message; the popup works with keyboard and controller. (M2)
- A playtest export records and reports; a release export records nothing. (M3; was: holds ffmpeg / holds neither, before §4.6)

---

### 9. Out of scope for v1

- Surviving a crash (writing the clip to disk as it records instead of the memory ring): idea card `clp-idea-crash-survival`.
- The Compatibility renderer, GDScript-only projects, web and mobile exports.
- Uploading reports.

---

### 10. Measurements (research, 2026-12-18)

Throwaway GDScript project, Godot 4.8, Forward+ (Vulkan), Radeon 780M, 1920×1080, 1500 meshes, capture every second frame. Median frame times (every mode had occasional ~90 ms spikes from the nested test compositor):

| Readback | Median frame time | Cost |
|---|---|---|
| none | 6.8 ms | n/a |
| sync `get_image()`, 1080p | 15.4 ms | +8.6 ms |
| sync `get_image()`, 960×540 copy | 14.7 ms | +7.9 ms |
| async, 1080p | 8.8 ms | +2.0 ms |
| async, 960×540 copy | 7.4 ms | +0.5 ms |

The async texture was 4 bytes per pixel (`rd_format=36`) on this machine.

ffmpeg 9.1, 30 s at 30 fps of a hard test pattern, raw RGBA through a pipe:

| Encoder | CPU | Size per 30 s |
|---|---|---|
| x264 ultrafast, 960×540 | 0.19 core | 17 MB |
| x264 ultrafast, 1280×720 | 0.37 core | 28 MB |
| x264 veryfast, 1280×720 | 0.5–0.7 core | 10–13 MB |
| x264 ultrafast, 1920×1080 | 0.67 core | 58 MB |
| VP8 realtime, 1280×720 | 3.5 cores | 15 MB |

ffmpeg peaked at about 230 MB of RAM at 720p. openh264 was not measured; it is checked in M0 only if a build with it is at hand, otherwise in M3 with the fetched build. The research used Godot 4.8; the suite targets 4.7, where `TextureGetDataAsync` exists (since 4.4).
