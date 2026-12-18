---
id: "clp-m0-review-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-18T17:00:00.000Z"
completedAt: "2026-12-18T17:00:00.000Z"
labels: ["v1.0.0", "m0", "review"]
order: "c1"
---
# CLP M0: review

Board review of M0 (`clp-m0-capture-video-ring`). The board watches a saved clip from the demo and moves this card to `done`.

## Review checklist for the board
Focus Godot first so it loads the new build (and enable the godooclip plugin under Project Settings → Plugins if it shows off). Needs ffmpeg on PATH; the system ffmpeg has libx264.
1. **Settings:** Project Settings → General → Godooclip shows Clip Size 854×480, Fps 20, Clip Seconds 30, Ffmpeg Path (empty).
2. Open `demo/godooclip/clip_demo.tscn` and press **F6**. The stats line reads `recording True  X264 rgba  854x480@20`, and "buffered" climbs to ~30 s and stays there.
3. After 40 s or more, press **F9**. The Output panel prints the path under `user://clips/` (Project → Open User Data Folder). Play the `.ts` file (mpv, VLC): ~30 s long, the timer in the corner runs smoothly, the HUD text is readable, and the colours are right.
4. Press **F2** (max fps 20), wait 40 s, then press **F9** again. The clip still covers ~30 s of the timer.
5. Stop the scene: no `ffmpeg` process is left running (`pgrep ffmpeg`).
6. Optional: under Compatibility (`--rendering-method gl_compatibility`) or with `--render-thread separate`, one warning and no recording.
7. **Decide:** the M0 open points below, before M1 starts.

## Summary
- **Cards:** brief and TS ring (`clp-m0-capture-video-ring`, review), capture and ffmpeg (`clp-m0-capture-ffmpeg`, review), measurements (`clp-m0-measure`, done), smaller clips (`clp-m0-clip-size`, done).
- **Built:** `ClipRecorder` node (SubViewport copy, async readback, frames tied to the clock, ffmpeg in the background, `SaveClip` to `.ts`). `FfmpegPipe`, `FramePacer`, `TsClipRing` in Core. Editor plugin with four project settings. Demo and `tools/measure.sh`.
- **Acceptance (brief §8, M0):**
  - ffprobe h264, 28–32 s, at the set size: 30.85 s at 854×480, 20 fps (960×540: 30.87 s).
  - Clip time = real time below the fps setting: within 0.07 s at MaxFps 20.
  - Game side ≤ ~1 ms per frame: +0.11 ms median (p99 +0.8 ms).
  - Compatibility: one warning, no errors.
- **Size and cost now:** 3.1 MB per 30 s demo clip (was 10.2 MB), ffmpeg 0.13 cores and 89 MB.
- **Reviews:** stern-reviewer twice. The ring: no defects; two brief fixes. Capture: one major finding (the process code had no tests) fixed by `FfmpegPipe` and 8 stub-process tests, plus four nits fixed.
- **Tests:** Core 688, engine (`~Clip`) 1; build without warnings; headless editor load clean.

## Open points for the board
- **H.264 patents** (brief §6.6): accept the risk for playtest builds, load Cisco's openh264 binary, or use another codec. Needed by M3.
- **openh264 not tested yet:** quality at 1 Mbit/s and its keyframe options. Checked in M3 with the fetched build.
- **GC cost** (`clp-idea-readback-gc`): ~70 full GCs per 20 s, so p99 is +0.8 ms. Fix before 1.0.0 or accept?
- **Repeated frames** (`clp-idea-capture-phase`): ~11% of the frames sent are repeats, even at high fps. This may cause slight stutter (check it in step 3).
- **Separate render thread:** not supported, one warning (`clp-idea-separate-render-thread`).
- **Housekeeping, outside godooclip:** CLAUDE.md names the Godot 4.7 binary, but only 4.7.2 is installed. Every editor run rewrites `Godoodads.csproj` to SDK 4.7.2 (backlog `repo-sdk-version-rewrite`). `.runsettings.example` has `--` inside an XML comment, which `dotnet test` rejects.

- Board approved M0 on 2026-12-18.
