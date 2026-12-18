---
id: "clp-m3-mjpeg-spike-2026-12-19"
status: "done"
priority: "high"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T23:25:27.000Z"
modified: "2026-12-18T23:43:11.000Z"
completedAt: "2026-12-18T23:43:11.000Z"
labels: ["v1.0.0", "m3", "runtime", "spike"]
order: "c66"
---
# CLP M3: MJPEG spike (thread-safe JPEG, AVI in VLC)

Board decision 2026-12-19: godooclip drops ffmpeg and writes its own MJPEG `.avi` with 16-bit PCM sound. The videos only need to play in VLC on Linux. This avoids bundling, hosting, licences and patents. Measured so far: Godot's `Image.SaveJpgToBuffer` takes about 3 ms per 854×480 frame (0.06 cores at 20 fps), and gives 16–27 KB per frame (10–17 MB per 30 s, quality 0.5–0.9).

Questions to settle:
- Can `Image.SaveJpgToBuffer` run on a background thread (several frames in a row, while the game renders)?
- The CPU cost with the demo running, measured in the nested KWin.
- A minimal hand-written AVI (MJPEG plus PCM, with an `idx1` index) opens in VLC on Linux, with sound in sync and seeking working.

**Acceptance:** findings and numbers in this card. The AVI layout to use (AVI 1.0 is enough below 1 GB) is written into brief §4.

## Plan (approved 2026-12-19)
**Reuse:** `FrameSlot` and `FramePacer` (the encoder thread takes paced frames the way ffmpeg's writer does), `PcmRing` and `AudioClock`, the nested-KWin runner, `measure.sh` and the demo scene. All spike code stays in the scratchpad or in a throwaway copy.
1. **Thread safety:** 4 threads encode in parallel; compare the output byte for byte with a single-threaded encode, and read Godot's `save_jpg_to_buffer` source.
2. **Cost in the demo:** a scratch copy swaps ffmpeg's writer for a JPEG thread. In nested KWin, measure: off, ffmpeg, and JPEG at q 0.6 / 0.75 / 0.9.
3. **A hand-written AVI 1.0** (MJPG + PCM, `idx1`), checked with ffprobe, the sync check, and VLC in nested KWin with a seek.
4. **Result:** the numbers, a default quality, and the AVI layout in brief §4.

## Result
All three questions are answered with yes. The numbers and the AVI layout are in brief §4.6.
- **Thread safety:**
  - Godot 4.7.2 uses libjpeg-turbo 3.1.3, with its own TurboJPEG handle for each call and no shared state (checked in `image_loader_libjpeg_turbo.cpp`, 4.7-stable).
  - 4 threads × 600 encodes, with the main thread working on images at the same time: 0 mismatches against a single-threaded encode.
- **Cost in the demo** (scratch copy: the writer thread encodes JPEG instead of writing to ffmpeg; nested KWin, 1920×1080, 1500 cubes, 2 runs per mode):

  | Mode | Median frame time | p95 | Encoder |
  |---|---|---|---|
  | No recorder | 0.77 / 0.90 ms | 1.20 / 1.42 ms | – |
  | ffmpeg (x264) | 0.89 / 1.00 ms | 1.47 / 1.58 ms | 0.13 cores |
  | JPEG q 0.6 | 0.93 / 0.93 ms | 1.44 / 1.45 ms | 4.0–4.2 ms per frame, 19 KB |
  | JPEG q 0.75 | 0.93 / 0.95 ms | 1.49 / 1.48 ms | 4.2 ms per frame, 22.5 KB |
  | JPEG q 0.9 | 0.96 / 0.96 ms | 1.59 / 1.48 ms | 4.2–4.3 ms per frame, 31 KB |

  - About 18 fresh frames a second, so the JPEG thread uses about 0.08 cores.
  - GC counts are the same as with ffmpeg; they come from the readback arrays (`clp-idea-readback-gc`).
  - Each encode allocates only its output array.
- **AVI:**
  - `write_avi.py` (scratchpad) wrote 616 dumped JPEG frames (q 0.75) plus the audio of the H.264 clip from the same sync-test run: 30.8 s, 15.4 MB.
  - ffprobe and a full decode report no errors, only the note "Guessed Channel Layout".
  - The sync analysis is identical to the mp4: mean +7.9 ms, max 91 ms. This also shows that the frame alignment is right.
  - VLC 3.0.24 (flatpak, headless, scene filter plus afile output) seeked to 20 s: its frame is the AVI's own frame at 20 s (game clock 29.09 in both), and it decoded 4 s of sound.
- **Default quality:** 0.75.

**For the next cards:**
- The memory ring holds about 13.5 MB per 30 s, against ffmpeg's 90 MB process.
- The sample rate comes from the ring.
- WAVE_FORMAT_EXTENSIBLE is optional.
- A repeated frame is written again.

**Not verified:**
- The VLC window itself; this ran headless, without a video output.
- Opening the file in your own VLC.

**Board check 2026-12-19:** the clip plays and seeks fine in your own VLC.
