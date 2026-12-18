---
id: "clp-m1-audio-runtime-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T17:10:00.000Z"
modified: "2026-12-18T19:30:00.000Z"
completedAt: "2026-12-18T19:30:00.000Z"
labels: ["v1.0.0", "m1", "runtime"]
order: "c2b"
---
# CLP M1: audio capture and async save

Split off `clp-m1-audio-mux` (2026-12-18). Spec: brief §4.3.

- `ClipRecorder` adds an `AudioEffectCapture` (buffer 0.5 s) to the Master bus at runtime, pulls it every frame (also while paused) into `PcmRing`, and removes it on exit.
- Setting `godooclip/record_audio` (default on).
- `SaveClip(path)` returns at once and works in a Task: `.mp4` muxes video and audio, `.ts` stays video-only. `ClipSaved(path, error)` signal on the main thread. Busy and nothing buffered return an error at once.

## Plan (approved 2026-12-18)
**Changed scope:** first fixes the two findings of the M1 Core review (see `done/clp-m1-audio-mux`).

**Reuse:** the M1 Core (`PcmRing`, `AudioClock`, `ClipClock`, `FfmpegPipe` timing, `TsClipRing.Snapshot(out startPts)`, `BuildMux`, `FfmpegRun`), `ClipSettings` with the plugin's `Register`, the demo and the nested-kwin runner. New: the capture tap and the save task.

- Review fixes: per-frame content delay of fresh frames only, in a clip-long ring (`MeanContentDelay(from, to)`); `PcmRing.AppendSilence(n)` for discarded frames. Document output latency (sync-check measures it) and the non-atomic reads in the save.
- Capture: `godooclip/record_audio`; `AudioEffectCapture` (0.5 s) on Master; pull every frame (also paused); discarded frames as silence; one anchor per pull at `Now − TimeSinceLastMix`; remove the effect by reference on exit.
- Save: `SaveClip` returns Busy / Unavailable / Ok at once; a Task does snapshot, clip start, audio range, temp `.ts`, `BuildMux` (or `BuildRemux` without audio), 30 s timeout; `ClipSaved(path, error)` via `CallDeferred`.
- Demo: a generated tick every second; F9 saves `.mp4`; `--save-after` waits for the signal.
- Checks: Core tests (`BuildRemux`, review fixes), engine test (Unavailable, no signal), Dummy audio driver check, 40 s `.mp4` with h264 + aac and audible ticks, one `measure.sh` run. Then `review`.

**Acceptance:**
- The demo saves an `.mp4` that ffprobe reads as h264 + aac, 28–32 s, and that plays with sound.
- Engine test without an audio device: no capture, no errors.

## Result (2026-12-18)

**Review fixes (M1 Core):**
- `FfmpegPipe.MeanContentDelay(fromFrame, toFrame)` replaces the session-wide mean. It stores per stream frame the delay of the **first send of each new picture** (repeats NaN) in a ring of clip length + 2 s, and the save averages over the clip's frames. Test `AFreezeDoesNotMoveTheContentDelay`: 0.4 s of 50 ms-old pictures, an 0.8 s freeze (≥ 30 repeats), 0.4 s more gives a mean of 0.05–0.08 s; a repeats-only range gives NaN. Mutation check: counting repeats again fails it.
- `PcmRing.AppendSilence(n)`: discarded frames advance the index as silence. Tests cover a gap read across and a gap longer than the ring.
- Output latency documented at the anchor (mix time; `clp-m1-sync-check` measures it). Non-atomic reads documented on `SaveJob`. `ProbeEncoders` duplication: backlog `clp-idea-ffmpeg-run-capture`.

**Runtime:**
- `godooclip/record_audio` (default on), registered by the plugin.
- `AudioEffectCapture` (0.5 s) on Master; pulled every frame (also paused); discarded frames as silence; one anchor per pull at `Now − TimeSinceLastMix`; removed by reference on exit.
- `SaveClip` returns Busy / Unavailable / Ok at once. `SaveJob` on a Task: snapshot, clip start from `ShownAt(StartSeconds, TickOfFrame(first), fps, MeanContentDelay(first, …))`, audio from `IndexAt(start)`, temp `.ts`, `BuildMux` (or the new `BuildRemux` without audio), 30 s timeout. `ClipSaved(path, error)` via `CallDeferred`; failures log ffmpeg's stderr. `Stop` waits for a running save before the game quits.
- Demo: a generated 25 ms 1.5 kHz tick on every whole second of the timer; F9 saves `.mp4`; `--save-after … --quit` quits on `ClipSaved`. `measure.sh` runs Godot with `--audio-driver Dummy` (nothing on the speakers) and probes the `.mp4`.

**Checks:**
- Core **707 passed**, gdUnit4 `~Clip` 1 passed (`.mp4` and `.ts` Unavailable, no signal, no audio). Build without warnings.
- **Dummy audio driver** mixes and runs bus effects: the recorded clip has the ticks.
- 40 s `measure.sh` run: **h264 854×480, 30.75 s + aac, 30.80 s, 3.05 MB**. The save finished 0.11 s after the call. Frame cost: median 0.92 against 0.87 ms without the recorder, p99 2.39 against 2.08 ms (Dummy audio in both). ffmpeg 0.13 cores.
- 31 ticks in the clip, mean interval 0.997 s, sd 41 ms, min 0.927, max 1.022 s.

**For `clp-m1-sync-check`:** the tick spacing in the clip jitters by about ±70 ms around 1 s. The ticks are played on whole seconds of the game timer (frame granularity is 17 ms), so most of that jitter is likely the Dummy driver mixing in irregular bursts. The index-to-time map assumes a steady mix rate. The sync check should compare the Dummy driver with PulseAudio on a null sink before trusting either.

**Not verified:** playing the `.mp4` by ear (board); a real audio device; Windows.

### Review (stern-reviewer, 2026-12-18)
Verdict: changes requested, two major findings, both fixed. The reviewer confirmed that the earlier Core finding 1 (content delay) is fixed, and found the SaveJob timing math, the async save safety and the Godot specifics correct.
1. **Audio order after a freeze (major):** the effect keeps the *oldest* 0.5 s when full and discards later mixes. The silence went in before the buffered frames, so those 0.5 s would play ~2.5 s late after a 3 s hitch. Fix: new `Core/AudioPull` drains the buffer first, then reads the discard counter and appends the discards as silence. A counter that goes back is taken as a new start. `ClipRecorder.PullAudio` uses it. Test `PullAppendsBufferedFramesBeforeTheDiscardedOnes`.
2. **Flaky test (major):** `AFreezeDoesNotMoveTheContentDelay` failed 10/10 under load (0.0489–0.0499 against ≥ 0.05). Its bounds are now 0.03–0.08, and it asserts that the full-range mean equals the after-freeze mean within 10 ms.
   - The same load (2 cores, 4 busy loops) also tripped three older pipe tests once each. `FrameCountFollowsTheClockWithOneFrame` now takes its bounds before and after `Stop`. The hang-guard limits went to 5–10 s, still far below the 30 s hang they guard against.
   - Under that load, all 63 godooclip tests then passed 8 of 8 runs.
- **Nits fixed:**
  - `IsSaving` is cleared in `FinishSave` before the signal, so a `ClipSaved` handler can save again.
  - Extensions other than `.mp4` and `.ts` give `InvalidParameter`.
  - The fail-path wait in `Stop` is documented.
- **Nits noted:**
  - On Windows, the temp `.ts` may leak if the delete runs right after a timeout kill (the error is swallowed). The board checks this on Windows.
  - Whether Godot re-creates the capture effect when the game changes Master's effects is unverified; added to `clp-m1-sync-check`.

After the fixes: Core **708 passed**, gdUnit4 `~Clip` 1 passed, build without warnings. Demo 12 s (Dummy audio): h264 11.85 s + aac 11.84 s, 12 ticks.

- Board approved on 2026-12-18 (clip played with sound).
