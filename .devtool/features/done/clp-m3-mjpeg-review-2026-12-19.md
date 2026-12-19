---
id: "clp-m3-mjpeg-review-2026-12-19"
status: "done"
priority: "high"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T23:25:27.000Z"
modified: "2026-12-19T00:47:02.000Z"
completedAt: "2026-12-19T00:47:02.000Z"
labels: ["v1.0.0", "m3", "runtime", "review"]
order: "c6a"
---
# CLP M3: checks and stern review of the MJPEG recorder

- Measure: frame cost with and without the recorder (`measure.sh`, adapted), clip size per 30 s.
- The sync check on a real clip.
- The nested-KWin report run, plus the recorder failure case (the encoder thread stopped).
- A stern-reviewer pass over the whole switch, with every finding fixed or explained.

**Acceptance:** numbers in this card, and the reviewer's findings handled.

## Result
Trivial checklist card; no plan. All runs are on the committed code (0b3120a), in nested KWin with Godot 4.7.2.

**Stern review of the whole switch** (`3d9aa60..HEAD`, 72 files): **approved**, no blocker or major findings.
- **Three minor text findings, all fixed:**
  - Brief §4.1, §4.4 and §5 still described ffmpeg (pix_fmt, `clip.mp4`, ffmpeg failure, the `ffmpeg_path` setting, no `jpeg_quality`).
  - The README's memory line counted only the picture. It now says about 24 MB: 12 MB of picture and 12 MB of sound, plus 12 MB briefly during a save.
  - Two stale comments in `ClipSettings`: the even-size rule, and the reason for the audio ring's 2 s of slack.
- **A pre-existing risk, fixed:** the timing tests ported from the pipe tests ran on the release workflow's shared runner. `ClipPacedEncoderTests` now carry `Category=Performance`, so the release workflow skips them and local runs include them. Core: 731 in total, 714 without that category.

**`measure.sh`** (3 runs, demo at 1920×1080 with 1500 cubes):
- Median frame time 0.92, 0.88 and 0.93 ms with the recorder; 0.79, 0.85 and 0.84 ms without.
- p95: 1.45, 1.41 and 1.44 ms against 1.20, 1.33 and 1.26 ms.
- The encoder uses 0.074–0.078 cores, and the ring holds 11.6–12.2 MB.
- The 40 s save gives `clip.avi`: mjpeg and pcm_s16le, 30.0 s, 19.1 MB.

**`sync_check.sh`:**

| Mode | Means | Largest offset |
|---|---|---|
| PulseAudio, wired output (`PULSE_SINK`), uncapped | +12.9, +9.0, +4.5 ms | 37, 24, 70 ms |
| PulseAudio, wired output, MaxFps 20 | −12.8 ms | 27 ms |
| Dummy, uncapped | +1.2, −1.6 ms | 126, 167 ms |
| Dummy, MaxFps 20 | −15.9 ms | 65 ms |

- The real driver passes the acceptance in brief §8 (means within ±20 ms, every pair within ±100 ms), at M1's level (+8 to +14 ms, 70 ms).
- Dummy has no per-pair limit (board decision in M1). Its uncapped scatter, up to 167 ms, comes from its 93 ms mix chunks.

**Found while checking: Bluetooth.** The default output is now Bluetooth headphones (Shokz OpenRun Pro 2).
- On it, PulseAudio gives means of +175 to +190 ms.
- The code from before the switch (3d9aa60, H.264) gives the same on this machine today: +165 and +179 ms. So the switch didn't cause it.
- It is by design: the sound is anchored at the mix time plus the driver's output latency, so the clip plays it as late as the player heard it.
- Documented in the README ("Good to know") and in brief §4.3.

**Encoder failure** (scratch copy of the current code; the encoder throws after 12 s):
- The log shows "the JPEG encoder stopped (IOException: …)".
- The report at 15 s holds `clip.avi` with 11.95 s of video (239 frames) and sound, plus the `recorder: stopped (…)` line.

**Report and export:** checked in `clp-m3-remove-ffmpeg` on the same code. The 4.8 playtest export reported a 10 s `clip.avi`, and the release export recorded nothing.

**For the board:** whether Bluetooth latency in clips is acceptable as designed (the clip matches what the player heard), or whether a setting should leave out the output latency.

**Board decision 2026-12-19:** keep the output latency in the timing as designed (Bluetooth clips sound as late as the player heard them).
