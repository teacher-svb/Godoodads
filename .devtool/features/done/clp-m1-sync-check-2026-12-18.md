---
id: "clp-m1-sync-check-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T17:10:00.000Z"
modified: "2026-12-18T21:50:00.000Z"
completedAt: "2026-12-18T21:50:00.000Z"
labels: ["v1.0.0", "m1", "demo", "acceptance"]
order: "c2c"
---
# CLP M1: audio/video sync check

Split off `clp-m1-audio-mux` (2026-12-18). Spec: brief §4.3, §8.

- Demo `--sync-test`: every 1.5 s a 100 ms white flash and a 1 kHz beep start in the same frame.
- `demo/godooclip/tools/sync_check.sh`: saves an `.mp4`, finds flash onsets (`signalstats` YAVG) and beep onsets (`astats`/`silencedetect`), and prints each offset, the mean and the max. Runs in the nested kwin.
- Check first whether the Dummy audio driver mixes and runs bus effects; else PulseAudio with a null sink (nothing on the speakers).

## Plan (approved 2026-12-18)
**Reuse:** the demo, `measure.sh`'s nested-kwin runner, `AudioClock`/`ClipClock`/`SaveJob`, ffmpeg's `signalstats` and `silencedetect`; a small Python script for the analysis. Nothing in the repo detects events in video.

- Demo `--sync-test` (100 ms flash + 1 kHz beep every 1.5 s, same `_Process`) and `--quiet-output` (Master −80 dB; checked first that the capture still records it, else stop and ask before touching the sound setup).
- `tools/sync_check.sh` + `tools/sync_analyze.py`: 40 s run, `.mp4`, flash onsets (YAVG jumps) and beep onsets (non-silent runs), pairs, offset per pair, mean, max, drift slope. Modes: uncapped / MaxFps 20 × Dummy / PulseAudio.
- Fixes by the numbers: `AudioClock` fits offset and rate (least squares over anchors across the clip length, outliers trimmed) if drift shows; a calibrated constant (setting `godooclip/audio_offset_ms` if it differs per driver); bus-effect re-creation check.
- Not covered: Windows drivers, real speaker latency.

**Acceptance:** *(changed 2026-12-18, board decision after the first runs: loosened)*
- **Mean offset within ±20 ms and every pair within ±100 ms**, uncapped and at MaxFps 20, PulseAudio (quiet output) and Dummy.
- ~~|offset| ≤ one video frame (50 ms at 20 fps) for every pair, at uncapped fps and at MaxFps 20. A constant offset that remains is calibrated once, with the reason in the card.~~

**Added 2026-12-18 (from `clp-m1-audio-runtime`):** under `--audio-driver Dummy` the demo's 1 s ticks land 0.93–1.02 s apart in the clip (sd 41 ms). Compare with PulseAudio on a null sink first: if the Dummy driver mixes in irregular bursts, it cannot measure sync to 50 ms.

**Added 2026-12-18 (review of `clp-m1-audio-runtime`):** check whether Godot re-creates the capture effect (clearing its buffer without counting discards) when the game adds or removes another effect on the Master bus. If so, older audio shifts by up to one pull. `AudioPull` already takes a counter that goes back as a new start.

## Findings so far (2026-12-18)

**Tools:**
- Demo `--sync-test` (100 ms white flash + 1 kHz beep every 1.5 s, same frame), `--quiet-output` (Master −80 dB), `--bus-churn=S`.
- `tools/sync_check.sh [driver] [args]` and `tools/sync_analyze.py`. `tools/nested_run.sh` is shared with `measure.sh`.
- `--quiet-output` works: the capture effect records before the bus volume, so PulseAudio can be measured with silent speakers.

**First runs** (uncapped ~60 fps, 40 s, 20 events):

| Driver | mean (audio − video) | sd | max abs | drift |
|---|---|---|---|---|
| Dummy | −94 ms | 48 ms | 215 ms | +4 ms/10 s |
| PulseAudio | −70 ms | 33 ms | 130 ms | +19 ms/10 s |

The acceptance (every pair within 50 ms) fails by far.

**Where the scatter comes from:** each series was fitted to a 1.5 s grid separately.
- Video onsets scatter by sd 30–43 ms (range −56 to +114 ms).
- Audio onsets scatter by sd 24–30 ms (range −49 to +74 ms).

So both streams jitter, not only Dummy's audio.
- **Video:** the writer stamps frames by clock tick, not by when the picture was shown. The flash's first frame can be up to 50 ms late from the readback request phase (requests every 1/fps, not aligned to ticks), plus up to 50 ms from tick quantisation, plus the readback latency. A mean content delay cannot remove that per-frame scatter.
- **Audio:** the onset depends on which mix chunk takes the `Play()` and on how full the output buffer is. To investigate after the video fix.
- **Drift:** small next to the scatter (+4 to +19 ms per 10 s). The `AudioClock` rate fit stays in the plan, but it is not the main cause.

## Board decision (2026-12-18)
**Loosen the target** in place of content-timed video. Fix only the constant offset (~−80 ms) and the drift, and accept ±1–2 frames of scatter. The new acceptance is above.
- Remaining work: `AudioClock` fits offset and rate over the clip (in place of the median of the last second at nominal rate); a calibrated `godooclip/audio_offset_ms`; 3 runs per mode; the bus-churn check.
- Not done: phase-aligned readbacks with a delayed writer that picks pictures by request time (expected video error ≤ 1 game frame). This stays possible as a later idea (`clp-idea-content-timed-video`).

## Fixes and acceptance runs (2026-12-18)

The offset changed with the frame rate, and with the driver's chunk size. That pointed to two timing bugs, not one constant:
1. **Video stamped one frame too new.** The copy SubViewport renders before the root viewport, so a readback holds the previous frame's picture. Pictures now get the previous `_Process` time. Effect: capped PA −108 → −59 ms, uncapped −81 → −45 ms.
2. **Audio anchored at the chunk's end.** A mix renders a whole chunk (11.6 ms PulseAudio, 92.9 ms Dummy), and a sound started before it begins at the chunk's start. The chunk's first frame (time since + time to next mix) is now anchored at the mix time plus `GetOutputLatency()` (25–47 ms PulseAudio, 0 Dummy), the time the frame is heard.
3. **`AudioClock` fit:** a line through quarter-second medians over the clip (offset and rate, outliers > 3 MAD dropped), with the median at the nominal rate below 8 buckets. Tests: 0.3 % slow, 0.05 % fast and exact rate, jitter ±6 ms plus outliers, all within 5 ms over 30 s.

No calibration constant was needed, so there is no `audio_offset_ms` setting.

**Runs** (40 s, 19–20 pairs each, `tools/sync_check.sh`):

| Mode | mean (3 runs) | max abs | sd |
|---|---|---|---|
| PulseAudio uncapped | +14, +9, +8 ms | 70, 62, 63 | 29–36 |
| PulseAudio MaxFps 20 | +0.5, −1.3, −1.3 ms | 12, 14, 16 | 6–7 |
| Dummy uncapped | −0.1, −4.7, −4.2 ms | 74, **123, 119** | 39–49 |
| Dummy MaxFps 20 | −13, −9, −17 ms | 58, 53, 65 | 27–28 |

- All means are within ±20 ms. Every pair is within ±100 ms, except Dummy uncapped (2 of 3 runs, at 119–123 ms). Dummy's 93 ms chunk is the audio onset's own granularity, and the uncapped video adds up to two clip frames.
- **Bus churn** (the game adds and removes an effect on Master at 20 s, MaxFps 20):
  - PulseAudio: mean −27 ms, drift −27 ms/10 s.
  - Dummy: mean −67 ms, max 144 ms.
  - Against −1 ms without churn: **audio shifts after a Master effect change**. Godot re-creates the effect instances, so the capture loses frames without counting them as discarded. Open: board decision.
- **Board (2026-12-18), bus churn:** document only. Brief §4.3 states the limit; backlog `clp-idea-audio-gap-fill`.
- **Board (2026-12-18), Dummy:** the ±100 ms per-pair limit applies to real drivers only (PulseAudio measured; WASAPI on Windows is checked on the board). For Dummy, the ±20 ms mean counts, and its 93 ms chunk is the reason. **Acceptance met** on these terms; the board accepted the result.
- Final gate: Core tests pass, gdUnit4 `~Clip` passes, build without warnings.
- **Not verified:** Windows (WASAPI) and real speakers (latency after the driver).
