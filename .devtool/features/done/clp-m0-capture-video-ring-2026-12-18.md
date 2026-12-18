---
id: "clp-m0-capture-video-ring-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-18T17:00:00.000Z"
completedAt: "2026-12-18T17:00:00.000Z"
labels: ["v1.0.0", "m0", "core", "adapters"]
order: "c0"
---
# CLP M0: capture and 30-second video ring

Spec: `docs/briefs/godooclip.md` (from the Edugame card `addon-playtest-clip-2026-12-18`, research of 2026-12-18).

Runtime addon `addons/godooclip/` (C#). Downscaled SubViewport copy of the root viewport (default 960×540, a setting), async readback (`RenderingDevice.texture_get_data_async`) every second frame, pixel format read at runtime (RGBA/BGRA, 8-bit/HDR). Frames go to an ffmpeg process over stdin (argument list, `CreateNoWindow`, openh264 / LGPL build, one keyframe per second, MPEG-TS on stdout). C# keeps the last 30 s of stdout in a ring cut at keyframes. `SaveClip(path)` writes a video-only `.ts`. Under the Compatibility renderer the addon disables itself with one clear message. ffmpeg path is a project setting; finding it is all this card needs (fetch and export are M3).

## Plan (approved 2026-12-18)
**Changed scope:** split in three. This card keeps the brief and the Core ring. Capture, ffmpeg, `SaveClip` and the demo moved to `clp-m0-capture-ffmpeg`; the measurements and the ffprobe acceptance to `clp-m0-measure`.

**Reuse:** runtime addon layout of godooflip (Core/ Resources/ Runtime/ Editor/, empty `[Tool]` plugin, plugin.cfg); `tests/Core.Tests` already compiles `addons/**/Core`. Nothing in the repo parses MPEG-TS, so `TsClipRing` is new.

- Brief `docs/briefs/godooclip.md` in godooflip's section shape, from the Edugame research card with its measurements; a godooclip paragraph in CLAUDE.md.
- `Godoodads.Clip.Core.TsClipRing`: takes stdout chunks of any size, reassembles 188-byte packets (resync on 0x47), keeps the latest PAT/PMT, starts a GOP at a video packet with payload_unit_start + random_access_indicator, reads the PES PTS per GOP, drops the oldest GOPs while the rest still covers the length (clip = length..length+1 GOP). `Snapshot()` returns PAT+PMT+GOPs. Byte cap as a safety.
- xunit tests: synthetic packets (split chunks, resync, trimming, PTS wrap) and a small committed ffmpeg fixture.

**Build tasks:**
- [x] Brief `docs/briefs/godooclip.md`
- [x] Core: keyframe-cut ring buffer over MPEG-TS packets (unit tests in `tests/Core.Tests`)
- [ ] ~~Capture node: SubViewport copy, async readback, format detection~~ (moved to `clp-m0-capture-ffmpeg`)
- [ ] ~~ffmpeg process wrapper (start, feed, drain stdout, stop cleanly on quit)~~ (moved to `clp-m0-capture-ffmpeg`)
- [ ] ~~`SaveClip` writes `.ts`; demo scene `demo/godooclip/`~~ (moved to `clp-m0-capture-ffmpeg`)
- [ ] ~~Measure game-side frame cost and ffmpeg CPU in the demo~~ (moved to `clp-m0-measure`)

**Acceptance (changed scope):**
- Core tests: a fed fixture stream gives a snapshot that starts with PAT/PMT and a keyframe and covers the configured length; chunk splitting and resync do not change the result.
- ~~`ffprobe` reads a saved clip as H.264, 28–32 s, at the configured size.~~ (moved to `clp-m0-measure`)
- ~~Game-side cost at most ~1 ms per frame at 960×540 in the demo (measured, numbers in the Result).~~ (moved to `clp-m0-measure`)
- ~~Compatibility renderer: one message, no errors, no capture.~~ (moved to `clp-m0-capture-ffmpeg`)

## Result (2026-12-18)

- **Brief** `docs/briefs/godooclip.md`: context, goal, baseline, requirements per milestone (§4), settings, pitfalls, milestones M0–M3, acceptance, out of scope, the research measurements (§10). A godooclip paragraph in CLAUDE.md. Checked: GodotSharp 4.7.0 has `RenderingDevice.TextureGetDataAsync` and `RenderingServer.TextureGetRdTexture`.
- **Core** `addons/godooclip/Core/TsClipRing.cs` (`Godoodads.Clip.Core`): as planned. Repeated PAT/PMT/SDT are not stored in GOPs; the latest PAT and PMT are written once at the start of a snapshot. Thread-safe (one lock) for the stdout reader thread and a snapshot from the main thread.
- **Tests** `tests/Core.Tests/ClipTsRingTests.cs`, 20 tests, with the fixture `tests/Core.Tests/Fixtures/clip_testsrc_5s.ts` (98 KB, ffmpeg testsrc 160×90, 30 fps, 5 s, libx264 `-g 30`; copied to the test output by the csproj). Fixture: snapshot starts with PAT, PMT and a keyframe; length 2 s keeps 3 GOPs (2.0 s between keyframes); chunk sizes 1 / 7,187,189 / 4096 / 65536,3 and garbage between packets give the same snapshot. Synthetic: nothing before the first keyframe, no snapshot without PAT/PMT, 40 s at length 30 keeps 31 GOPs starting at GOP 9, video PID taken from the PMT, tables written once, open GOP cut before its last frame start, PTS wrap at 2^33, byte cap, Clear, length validation.
- `dotnet test tests/Core.Tests`: **665 passed**, 0 failed. `dotnet build Godoodads.csproj`: succeeded, no warnings. Headless editor load: no errors.
- **ffprobe check** (throwaway console program, not committed): a 40 s libx264 stream (320×180, `-g 30 -sc_threshold 0`) through a 30 s ring in 1000-byte chunks gives a snapshot ffprobe reads as h264 320×180, **30.97 s**; `ffmpeg -f null` decodes it without a warning. The 5 s fixture through a 2 s ring: 2.97 s, decodes cleanly.

**Surprise:** x264 adds keyframes at scene cuts, so GOPs can be shorter than 1 s; the ring handles any GOP length. The capture card should still pass `-sc_threshold 0` to x264 for even cuts (openh264 has its own scene-change option, to check in M3).

**Not verified:** openh264 output (no build with it on this machine); real ffmpeg pipe output (the capture card). The `.uid` files for the two new scripts appear on the next editor open (this fresh worktree has no editor cache yet). 

### Review (stern-reviewer, 2026-12-18)
No defects found in `TsClipRing`. The reviewer reran it end to end: 40 s of raw RGBA through libx264 gave 31 GOPs, 30.97 s, and it decoded cleanly. It also checked the adaptation-field edge cases, the PAT/PMT offsets, the PTS bits and the unwrap with B-frames. Two findings were in the brief, both fixed:
1. **Timestamps (major):** dropping frames, or capturing below the fps setting, would shorten video time against real time, so the clip would play too fast and audio could not stay in sync. Brief §4.2 now ties the frame count to the clock: one frame per 1/fps tick, repeating the last frame when none is new. It also adds an acceptance check below the fps setting. Carried into `clp-m0-capture-ffmpeg`.
2. **Patents (minor):** openh264 compiled into ffmpeg is not covered by Cisco's royalty payment. Brief pitfall §6.6 now records this as an open board decision for M3.
Below the bar, not changed: resync trusts a single 0x47 byte; the byte cap never drops the last GOP; `BufferedBytes` counts packets, not array capacity; `Clear()` keeps `SkippedBytes`.
