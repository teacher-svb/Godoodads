---
id: "clp-m3-mjpeg-runtime-2026-12-19"
status: "done"
priority: "high"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T23:25:27.000Z"
modified: "2026-12-19T00:16:45.000Z"
completedAt: "2026-12-19T00:13:45.000Z"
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

## Plan (approved 2026-12-19)
**Reuse:** `FfmpegPipe`'s pacing and timing move into a new Core `PacedEncoder`. The slot, readback, audio, the save's alignment, `JpegRing`, `AviWriter` and `Fail` stay. `FfmpegPipe` stays unused until `clp-m3-remove-ffmpeg`.
- **`PacedEncoder`** (Core):
  - An injected `encode` function.
  - Each tick, a fresh frame is encoded and appended, or the previous one is repeated.
  - The same timing API as before, plus `EncodeSeconds`, `HasEnded` and `Error`.
- **`PixelFormats.ToRgb8`:** drops alpha and swaps BGRA.
- **`ClipRecorder`:**
  - No ffmpeg lookup or start task; it encodes with `Image.SaveJpgToBuffer`.
  - `SaveClip` takes `.avi` only and writes it via `.partial`.
  - `ClipFileName` becomes `clip.avi`.
- **Setting:** `godooclip/jpeg_quality` (0.75).
- **Demo and tools:** `.avi`, and `encoder_cores` in the measure line.
- **Tests:**
  - Core: `ClipPacedEncoderTests`, `ToRgb8` and the quality clamp.
  - gdUnit4 `~Clip`.
  - Nested KWin: a report, the sync check and `measure.sh`.
- **Docs:** README, brief §4.6 and CHANGELOG.

## Result
**Built:**
- **`Core/PacedEncoder.cs`:** `FfmpegPipe`'s pacing and timing, moved over. It takes an injected encode function and has `HasEnded` and `Error`.
- **`ClipRecorder`:**
  - No ffmpeg lookup, probe or start task; the encoder starts once the texture format is known.
  - `SaveClip` writes `.avi` via `.partial`.
  - `JpegQuality`, `EncodeSeconds` and `BufferedBytes` come in; `Encoder`, `FfmpegCpuSeconds` and `FfmpegPeakMemoryBytes` go.
  - The report file is `clip.avi`.
- **Setting:** `godooclip/jpeg_quality`. Its range hint is a literal, since a formatted double could read "0,1" in some cultures.
- **Demo and tools:** `.avi`; the measure line has `encoder_cores` and `buffered_mb`.
- **Docs:** README (clip, quality, cost, size), CHANGELOG, brief §4.6 "As built".

**Changed during the work:** the planned `ToRgb8` (a C# RGBA→RGB loop) cost 0.12 cores in the measurement, against 0.07 when RGBA goes to Godot as it is. It is now `BgraToRgba`, used only for BGRA textures.

**Checks:**
- Core **784**, of which 8 are `ClipPacedEncoderTests`, run 3× with no flakes, plus `BgraToRgba` and the quality clamp.
- gdUnit4 `~Clip` **12**.
- Build: 0 warnings. The headless editor load is clean.
- **Nested KWin:**
  - **Report at 35 s:** `clip.avi`, 600 frames, 30.0 s, 18.1 MB; ffmpeg decodes it without errors. VLC (headless, seek to 25 s) gave 3 frames and 3.0 s of sound.
  - **`measure.sh`:**
    - Median frame time 0.91 and 0.94 ms with the recorder, 0.79 and 0.80 ms without.
    - The encoder uses 0.072–0.074 cores, the ring holds 11.7 MB, and a save takes about 60 ms.
    - One run had a single 287 ms frame, as nested-KWin runs have had before.
  - **`sync_check.sh`** (Dummy driver, uncapped, 4 runs):
    - Means: −1.4, −8.1, −9.3 and +1.3 ms.
    - Largest offsets: 70, 137, 75 and 131 ms.
    - The means are within M1's acceptance. The largest offsets are a little above M1's highest Dummy-uncapped values (119–123 ms), which come from that driver's 93 ms mix chunks.
  - **Encoder failure** (scratch copy that throws after 12 s):
    - The log shows "the JPEG encoder stopped (IOException: …)".
    - The report at 15 s holds `clip.avi` with 12.05 s of video and sound, plus the `recorder: stopped (…)` line.

**Not verified:** BGRA textures in a real run (this machine gives RGBA8); `BgraToRgba` is covered by a unit test.
**Left for `clp-m3-remove-ffmpeg`:** `FfmpegPipe`, `FfmpegArgs`, `TsClipRing`, the ffmpeg setting and export copying, and the README's ffmpeg sections (install, export, licences). They are unused by the recorder now.

## Review (stern-reviewer, 2026-12-19): approved
**What the reviewer checked:**
- The pacing and timing are the same as `FfmpegPipe.WriteLoop`, and the save's audio alignment is unchanged.
- The threading, the `BgraToRgba` bit math, the `.partial` rename and the scripts.

**Findings:**
- **One minor finding, fixed:** `SanitizeJpegQuality` sat under the feature tag's doc comment. It now has its own summary.
- **The CHANGELOG's "Nothing is bundled" was premature**, since exports still copy ffmpeg until the remove card. It now says "Recording needs no ffmpeg".
  - The remaining ffmpeg text (README, CHANGELOG export bullet, `CLAUDE.md`, the export plugin) is listed in `clp-m3-remove-ffmpeg`.
- **`SaveJob` has no automated test, and that stays:** it needs a renderer to have frames. Its parts are unit-tested, and the whole save is checked by the nested-KWin report, the sync check and the failure runs above.
