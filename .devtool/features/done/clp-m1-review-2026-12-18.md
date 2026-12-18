---
id: "clp-m1-review-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-18T23:20:00.000Z"
completedAt: "2026-12-18T23:20:00.000Z"
labels: ["v1.0.0", "m1", "review"]
order: "c3"
---
# CLP M1: review

Board review of M1 (`clp-m1-audio-mux`).
The board listens to a saved clip from the demo and moves this card to `done`. *(Scope grew: M1 also holds `clp-m1-audio-runtime`, `clp-m1-sync-check` and `clp-m1-audio-length`.)*

## Review checklist for the board
Focus Godot first so it loads the new build (the godooclip plugin is enabled in `project.godot`).
1. **Settings:** Project Settings → General → Godooclip shows Record Audio (on) and Audio Seconds (−1), next to the M0 settings.
2. Open `demo/godooclip/clip_demo.tscn` and press **F6**. You hear a short tick every second; the stats line shows audio recording.
3. After 40 s or more, press **F9**. The Output panel prints a `.mp4` path under `user://clips/`. Play it: ~30 s, with the ticks on the whole-second changes of the timer.
4. **Sync by eye and ear:** in a terminal, run `$GODOT --path . res://demo/godooclip/clip_demo.tscn -- --sync-test`. Save with F9 after 40 s and play the clip: each white flash and beep start together.
5. **Audio length:** set Audio Seconds to 5, run the demo again and save: the clip is ~30 s, and only the last ~5 s have ticks. Set it back to −1.
6. Optional, Windows: steps 3–4 on WASAPI (not measured here).
7. **Decide:** the M1 open points below, before M2 starts.

## Summary
- **Cards:**
  - Audio ring and mux in Core (`clp-m1-audio-mux`).
  - Audio in the recorder and async save (`clp-m1-audio-runtime`).
  - Sync measurement and fixes (`clp-m1-sync-check`).
  - Separate audio length (`clp-m1-audio-length`).
  - All done.
- **Built:**
  - `AudioEffectCapture` on Master, pulled every frame into a `PcmRing` in the mixer's order, with discards during a freeze as silence (`AudioPull`).
  - `AudioClock` fits offset and rate over the clip.
  - `SaveClip` runs in the background and emits `ClipSaved(path, error)`. `.mp4` = copied H.264 + AAC 96 kbit/s; `.ts` stays video-only.
  - Settings `record_audio` and `audio_seconds`.
  - Demo `--sync-test`, `--quiet-output`, `--bus-churn`.
  - `tools/sync_check.sh` + `sync_analyze.py`; `tools/nested_run.sh` is shared with `measure.sh`.
- **Acceptance (brief §8, M1; target loosened by the board):** sync measured over 40 s, 3 runs per mode.

  | Mode | mean | max abs |
  |---|---|---|
  | PulseAudio, uncapped | +8 to +14 ms | 70 ms |
  | PulseAudio, MaxFps 20 | −1 to +0.5 ms | 16 ms |
  | Dummy, uncapped | 0 to −5 ms | 123 ms (Dummy's own 93 ms chunks; the mean is what counts) |
  | Dummy, MaxFps 20 | −9 to −17 ms | 65 ms |

  - Before the fixes, the offset was −70 to −94 ms. The causes: the video was stamped one frame too new, and the audio was anchored at the chunk's end.
- **Cost:** saving a 30 s `.mp4` takes ~0.1 s in the background, and the 30 s clip is ~3.05 MB. Game median frame time 0.92 ms against 0.87 ms without the recorder (measure.sh, 1920×1080).
- **Reviews:** stern-reviewer twice.
  - **Core audio (block):** content delay counted repeats, and discarded frames shifted older audio. Both were fixed in the runtime card, checked by mutation.
  - **Runtime (changes requested):** the audio order after a freeze, and a flaky timing test (plus three others loosened under load). Both were fixed, and the tests pass 8/8 on 2 loaded cores.
  - **Sync fixes and audio length (approve):** one minor doc finding, fixed (see below).
- **Tests:** Core 717, engine (`~Clip`) 1; build without warnings; headless editor load clean.

## Open points for the board
- **Master bus effects:** changing an effect on Master while recording makes later audio play 27–67 ms early. Documented in brief §4.3; fix is backlog `clp-idea-audio-gap-fill`.
- **Uncapped scatter:** uncapped games scatter sd ~30–45 ms, from video tick quantisation; backlog `clp-idea-content-timed-video`.
- **Not measured:** Windows (WASAPI) and the latency of real speakers.
- **Still open from M0:**
  - H.264 patents (needed by M3).
  - GC p99 cost (`clp-idea-readback-gc`).
  - Repeated frames (`clp-idea-capture-phase`).
  - openh264 untested.
- **Review of the latest changes:** done, see below.

## Review of the sync fixes and the audio length (stern-reviewer, 2026-12-18)
**Verdict: approve.**
- **Minor, fixed:** the brief said a Master-effect change shifts only the later audio. The line fit actually spreads the step over the clip (±s/2 around the change). The brief now says so, and `clp-idea-audio-gap-fill` notes it.
- **Nit, fixed:** a test comment.
- **Checked fine:**
  - The bucket ring and its wrap: a simulated 5 h session stays within 0.14 ms.
  - Fit conditioning: within 0.37 ms at 100 h of play.
  - `IndexAt`/`RateRatio` inversion and thread safety.
  - Stalled indices, the chunk anchor (a pull mid-mix skews one anchor, absorbed by the medians), the first-frame NaN fallback.
  - Audio-length clamping and ring sizing, the save padding, the scripts' quoting and pairing.
- **Not verified (engine):** whether `TextureGetDataAsync` in frame N reads the SubViewport as rendered in N−1, which would make the stamp one frame late. The measured means within ±20 ms at MaxFps 20 show no 50 ms bias.

- Board approved M1 on 2026-12-18.
