---
id: "clp-m3-mjpeg-core-2026-12-19"
status: "done"
priority: "high"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T23:25:27.000Z"
modified: "2026-12-18T23:52:16.000Z"
completedAt: "2026-12-18T23:49:59.000Z"
labels: ["v1.0.0", "m3", "core", "feature"]
order: "c67"
---
# CLP M3: JPEG frame ring and AviWriter (Core)

After the spike. In Core, tested without the engine:
- **`JpegRing`:** keeps JPEG frames by time and trims to the clip length. Every frame stands alone, so there is no cutting at keyframes. A repeated frame reuses the bytes it repeats.
- **`AviWriter`:** RIFF/AVI 1.0 with an MJPEG video stream and a 16-bit PCM stereo audio stream, interleaved per second, plus the `idx1` index.

**Acceptance:** tests write an AVI and parse it back (the headers, frame count, durations, audio byte count, and index offsets); edge cases are an empty clip, one frame, and no audio.

## Plan (approved 2026-12-19)
**Reuse:** the shape of `TsClipRing`, the pacer's frame numbers (so the save's audio alignment keeps working), and the spike's AVI layout (brief §4.6).
- **`JpegRing`:**
  - `Append(frame, jpeg)`, and `Repeat(frame)`, which shares the previous array.
  - Trims by frame number to the clip length, with a `MaxBytes` cap that counts each array once.
  - `Snapshot(out firstFrame)` fills gaps by repeating the previous frame.
  - Thread-safe.
- **`AviWriter.Write(Stream, AviClip)`:**
  - The layout as in brief §4.6; float audio is converted to 16-bit with clamping.
  - With no audio, the file has one stream.
  - Sizes are computed first. Clips over 1 GB, of zero size or with an fps ≤ 0 are refused.
- **Tests:**
  - `ClipJpegRingTests`.
  - `ClipAviWriterTests`, with a small AVI parser in the tests.
  - An ffprobe check when ffprobe is on PATH.

## Result
**Built** as planned:
- `Core/JpegRing.cs`: a linked list of (frame number, array).
  - A gap longer than the clip moves the last frame before the gap to the window's start, so the clip still begins with a picture.
- `Core/AviWriter.cs`: `AviClip`, `Write`, `FileSize` and `ToPcm16`, with a 64 KB write buffer.
  - Audio is cut at the video's end: at most ceil(frames × rate / fps) samples.
- Brief §4.6 names the classes.

**Tests:** Core **768** (17 new). The build has no warnings, and the headless editor load is clean.
- `ClipJpegRingTests` (10): trimming and rounding, shared repeats counted once, bytes leaving with their last frame, the byte cap, short and long gaps, snapshots not changing afterwards, the order check, and Clear.
- `ClipAviWriterTests` (7):
  - The headers of both streams.
  - Per-second interleaving with odd sizes, and every `idx1` entry checked against its chunk.
  - Float to 16-bit clamping (and NaN).
  - No audio gives one stream.
  - Refused clips write nothing. The 1 GiB limit is tested with one shared 1 MB array.
  - ffprobe on PATH: `mjpeg|64|36|1.500000|30` and `pcm_s16le|48000`, with no errors.
- **Fixtures:** two 64×36 JPEGs from ffmpeg's testsrc (1.3 KB each). The new `Fixtures/.gdignore` keeps Godot from importing them.
- **Mutation checks:**
  - An `idx1` offset without the padding byte fails the writer tests.
  - The ffprobe test reads ffprobe's real output.

**Note:** the ffprobe test returns early without ffprobe, as the pipe tests do on Windows.

## Review (stern-reviewer, 2026-12-19): approved, no findings
**What the reviewer checked:**
- Every AVI header field and size against the AVI 1.0 structs.
- ffmpeg decodes without errors with 1 frame, with no audio, with audio shorter than the video, with audio longer than the video, and at 600 frames with 30 s at 48 kHz.
- A randomized check of 200k ring operations: the byte count always matched the distinct arrays, and the length never passed the capacity.

**Two edge cases it noted, now hardened anyway (Core 769):**
- **The same array appended twice:** it would have been counted twice. The newest array appended again now counts as a repeat.
- **Capacity rounding:** 0.7 s × 10 fps (6.999…) rounded up to 8 frames. There is now a 1e-9 margin, and both cases have tests.
