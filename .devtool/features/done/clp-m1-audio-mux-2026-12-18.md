---
id: "clp-m1-audio-mux-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-18T18:20:00.000Z"
completedAt: "2026-12-18T17:40:00.000Z"
labels: ["v1.0.0", "m1", "adapters"]
order: "c2"
---
# CLP M1: audio ring and mux

`AudioEffectCapture` added to the Master bus at runtime, 30 s PCM ring (about 11 MB). At save, a second ffmpeg run copies the video and adds the audio into an `.mp4`.

**Acceptance:** audio and picture in sync within one video frame, measured with a beep-and-flash demo.

## Plan (approved 2026-12-18)
**Changed scope:** split in three. This card keeps Core (PCM ring, timeline, mux). The runtime capture and async save moved to `clp-m1-audio-runtime`; the beep-and-flash demo and the sync acceptance to `clp-m1-sync-check`.

**Reuse:** `FfmpegPipe`/`FfmpegArgs` (process start, argument lists, stderr tail), `TsClipRing` (gains snapshot start PTS), `FrameSlot`, `ClipSettings`. Nothing in the repo captures or encodes audio, so the PCM ring and the mux step are new.

- `PcmRing`: interleaved stereo float, clip length at the mix rate, absolute sample index.
- `AvTimeline`: audio sample index → Stopwatch time from anchors (pushed frames, time since last mix; median); video tick → time (writer start + k/fps − mean content delay; FrameSlot frames carry their request time, the pacer averages the delay); audio range for a clip with silence padding.
- `TsClipRing`: first PTS of the stream and of a snapshot.
- `FfmpegArgs.BuildMux`: `.ts` temp file + f32le stdin, `-c:v copy -c:a aac -b:a 96k`, `+faststart`, `.mp4`.
- Tests: ring, timeline (drift, padding, trimming), mux args; mux process with a stub script and with real ffmpeg (skipped when missing).

**Acceptance (changed scope):**
- Core tests for the above pass; a real-ffmpeg mux of the fixture `.ts` with a generated tone gives an `.mp4` with h264 + aac whose audio starts with the video.
- ~~Audio and picture in sync within one video frame, measured with a beep-and-flash demo.~~ (moved to `clp-m1-sync-check`)

## Result (2026-12-18)

- **Core** (`Godoodads.Clip.Core`):
  - `PcmRing`: stereo float, absolute frame index, silence outside what it holds.
  - `AudioClock`: median offset of the last 63 anchors.
  - `ClipClock`: the shared Stopwatch clock, `FrameOfPts`, `ShownAt`.
  - `CapturedFrame`: data plus request time.
  - `FfmpegArgs.BuildMux` and `FfmpegRun`: a one-shot ffmpeg run. stdin is fed on its own task, stderr is drained, there is a timeout and a kill.
  - `TsClipRing.FirstPts` and `Snapshot(out startPts)`.
  - `FfmpegPipe.StartSeconds`, `MeanContentDelay`, `TickOfFrame`. Stream frames and clock ticks part after a skip, and the pipe records it.
- **Runtime:** `ClipRecorder` only passes request times (a FIFO of readback request times) into `CapturedFrame`. Capture and save are for `clp-m1-audio-runtime`.
- **Brief §4.3:** the one-clock approach and the mux.
- **Tests:** 17 new.
  - `ClipAudioTests.cs`: PcmRing, AudioClock (jitter, drift window), ClipClock, ring PTS on the fixture (first PTS 126000, the 2 s snapshot starts at keyframe 2), mux arguments, `FfmpegRun` with a stub (3 MB through stdin, exit code, stderr) and a timeout.
  - Real ffmpeg: the fixture snapshot plus a 4 s 1 kHz tone gives an `.mp4` with h264 and aac. The audio starts within ±30 ms of the video, both last ~3 s (`-shortest`). The test ran here (127 ms) and is skipped where ffmpeg is missing.
  - `ClipFfmpegPipeTests`: start time and content delay (mean ~0.6 s for one frame repeated for 1 s with 0.1 s initial age), and the tick shift after a forced stall (cap 5, slow reader).
- **Checks:** Core **703 passed**, gdUnit4 `~Clip` 1 passed, build without warnings. Demo 12 s: h264 854×480, 11.85 s.

**Not verified here:** real audio from Godot (the Dummy driver question) and the sync itself. Both are for `clp-m1-audio-runtime` and `clp-m1-sync-check`. The mux's ±30 ms start alignment is ffmpeg's AAC priming, so `clp-m1-sync-check` should measure the end-to-end offset in the saved file, not trust the stream start times.

### Review (stern-reviewer, 2026-12-18)
Verdict **block**: two defects, fixed in `clp-m1-audio-runtime` (they only matter once that card builds on them).
1. **Blocker:** `MeanContentDelay` averages every frame since the start, repeats included. A 3 s freeze puts a later clip's start ~140 ms early, and the error stays all session. Fix: the delay of fresh frames only, per stream frame, averaged over the clip's frames.
2. **Major:** frames the capture effect discards after a freeze would shift all older audio by the gap. Fix: `PcmRing.AppendSilence`, so the index follows the mixer's count (pushed + discarded).

Reviewer confirmed correct: skip bookkeeping and `TickOfFrame`, `FirstPts` as frame 0, mux start alignment, `FfmpegRun` without deadlocks, ring index math, locking.
Nits: anchors are mix time, not output time (output latency; measured in `clp-m1-sync-check`); the save reads several values non-atomically (documented); `ProbeEncoders` duplicates `FfmpegRun` (backlog `clp-idea-ffmpeg-run-capture`).
