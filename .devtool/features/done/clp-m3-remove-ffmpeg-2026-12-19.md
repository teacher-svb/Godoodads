---
id: "clp-m3-remove-ffmpeg-2026-12-19"
status: "done"
priority: "high"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T23:25:27.000Z"
modified: "2026-12-19T00:22:37.000Z"
completedAt: "2026-12-19T00:21:47.000Z"
labels: ["v1.0.0", "m3", "runtime", "refactor"]
order: "c69"
---
# CLP M3: remove ffmpeg and update the docs

Once the JPEG recorder works:
- **Remove:** the pipe, `FfmpegArgs`, the TS ring, the encoder probe, the *Ffmpeg Path* setting, ffmpeg copying in the export plugin (the feature-tag gate stays), `fetch_ffmpeg.py` and its tests, `tools/ffmpeg-build/`, and `.github/workflows/build-ffmpeg.yml`.
- **Docs:** README (install, settings, licences), brief §4/§4.5/§5/§6.6 (marked as replaced, with the decision), CHANGELOG.
- **Kept:** the release tag `godooclip-ffmpeg-9.1-1` stays in git history; whether to delete the tag is the board's decision.

**Acceptance:** `grep -ri ffmpeg addons/godooclip` finds only the history notes; all gates pass; the 4.8 playtest export runs and reports without any extra file.

**Added 2026-12-19 (review of `clp-m3-mjpeg-runtime`):**
- Also update the godooclip paragraph in `CLAUDE.md`, which still says "encoded by a bundled ffmpeg process … MPEG-TS".
- Update the CHANGELOG's "Playtest exports" bullet, the README's install, export and licence sections, and the Feature Tag row.
- `GodooclipExportPlugin` still copies ffmpeg.
- All of this must land before `clp-m3-release`.

## Plan (approved 2026-12-19)
- **Delete:**
  - Code: `FfmpegPipe`, `FfmpegArgs` (with `ClipEncoder`), `FfmpegRun`, `TsClipRing`, `ClipClock.FrameOfPts`, everything in `ExportChoice` except `MayRecord`, `GodooclipExportPlugin`, and the `ffmpeg_path` setting.
  - Tools and CI: the fetch script, `ffmpeg-build/`, the `build-ffmpeg` workflow, and `tests/godooclip_tools/`.
  - Their tests, and the TS fixture.
- **Wording:** code comments, `plugin.cfg`, and `CLAUDE.md`.
- **Docs:** README (install, export, licences), CHANGELOG, and brief §4.2/§4.5/§6.6 marked as replaced by §4.6.
- **Not deleted by me:** the local leftovers `addons/godooclip/ffmpeg/` and `tools/__pycache__`, and the tag `godooclip-ffmpeg-9.1-1` on origin. These are the board's decision.
- **Checks:**
  - A grep for ffmpeg, all gates, and the headless editor load.
  - In Godot 4.8, a playtest export runs and reports a `clip.avi`, and a release export records nothing.

## Result
**Removed** (with `git rm`, so the deletions are staged):
- Code: `FfmpegPipe`, `FfmpegArgs` (with `ClipEncoder`), `FfmpegRun`, `TsClipRing`, `GodooclipExportPlugin`, and `ClipClock.FrameOfPts`. `ExportChoice` keeps only `MayRecord`, and the `ffmpeg_path` setting is gone.
- Tools and CI: `fetch_ffmpeg.py`, `tools/ffmpeg-build/`, `build-ffmpeg.yml`, `tests/godooclip_tools/`, and the `.gitignore` lines for Python bytecode.
- Tests: the pipe, TS ring, args, mux and export-copy tests, the engine export tests, and the `.ts` fixture.

**Reworded:** the comments in `ClipClock`, `FramePacer`, `PixelFormats`, `AviWriter` and `ClipSettings`, plus `plugin.cfg`, the strings in `ClipReportTests`, and `CLAUDE.md`.

**Docs:**
- **README:** the requirements (desktop; Linux tested), install without a fetch step, export with the tag only, and a Licences section with no third-party code.
- **CHANGELOG:** the ffmpeg, fetch and build entries are gone.
- **Brief:** §2, §3, the layout, §7, §8 and §9 are updated. §4.2, §4.5 and pitfalls 4–7 are marked "replaced by §4.6", and §4.6 is no longer marked "planned".

**Checks:**
- `grep -ri ffmpeg addons/godooclip` finds only the README and CHANGELOG lines that say ffmpeg isn't needed.
- Core **731**: 53 ffmpeg/TS tests gone. gdUnit4 `~Clip` **9**: the 3 export-plugin tests gone.
- Build: 0 warnings; the old CA1416 warning from the pipe tests is gone too. The headless editor load is clean.
- **Godot 4.8 export** of a fresh copy (with the earlier presets, `main_scene` set, and the godoowave test patched as in `wfc-bug-export-build-measure-test`):
  - Playtest and release are both just `Game.x86_64`, `Game.pck` (1,737,960 bytes each) and the data folder. No extra files.
  - Run in nested KWin, the playtest gives "report at 10.01 s: Ok": `clip.avi`, mjpeg 10.0 s with 200 frames, pcm 441,000 samples.
  - The release gives "report … Unavailable", so it records nothing.

**Left for the board:**
- The local leftovers `addons/godooclip/ffmpeg/` (git-ignored fetched binaries) and the `__pycache__` folders in `addons/godooclip/tools/` and `tests/godooclip_tools/`. Not tracked, so not deleted by me.
- The tag `godooclip-ffmpeg-9.1-1` on origin.

**Board decisions (2026-12-19):**
- **Leftovers:** deleted. These were `addons/godooclip/ffmpeg/` and the two `__pycache__` folders, plus the then-empty `addons/godooclip/tools/` and `tests/godooclip_tools/`.
- **The tag `godooclip-ffmpeg-9.1-1`:** "delete on origin". It was already gone, both on origin (`git ls-remote --tags origin` lists no ffmpeg tag) and locally, so nothing was pushed.
