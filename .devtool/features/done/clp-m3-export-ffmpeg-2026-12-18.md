---
id: "clp-m3-export-ffmpeg-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-19T00:50:29.000Z"
completedAt: "2026-12-19T00:50:29.000Z"
labels: ["v1.0.0", "m3", "editor", "distribution"]
order: "c6"
---
# CLP M3: export hook, ffmpeg fetch, notices

`EditorExportPlugin` that copies ffmpeg next to the executable only for presets with the `playtest` feature. `tools/fetch_ffmpeg.py` downloads pinned LGPL builds (Windows + Linux x64, openh264) into a git-ignored folder; check the current release and size before pinning. Licence text and source link in the export. README, CHANGELOG.

**Acceptance:** a playtest export holds the recorder and ffmpeg; a release export holds neither (checked on the export file list).

*(Scope changed by the plan: the fetch script lives in `addons/godooclip/tools/` so the addon zip carries it; the C# code stays in release exports but does nothing there, and those exports get no ffmpeg.)*

## Plan (approved 2026-12-18)
**Board decisions:** H.264 patents: accept the risk for playtest builds and document it (brief §6.6). Release exports keep the compiled code, which does nothing without the feature tag, and get no ffmpeg.

**Reuse:** `GodooclipPlugin` (settings, autoload), `FfmpegArgs.Locate` (already looks next to the executable), `ClipSettings`, `tools/package_addon.sh` (zips committed files only). No export plugin existed yet.
- **Setting** `godooclip/feature_tag` (default `playtest`). In exported builds the autoload records only with that tag; editor runs are unchanged.
- **Export hook** `GodooclipExportPlugin`: for presets with the tag, on Windows or Linux x64, it copies `ffmpeg(.exe)`, `ffmpeg-LICENSE.txt` and `ffmpeg-NOTICE.txt` next to the executable. Without the tag it does nothing. A missing ffmpeg is an export error that names the fetch command.
- **Core** `ExportChoice`: binary name and source folder per platform, and the feature gate.
- **Fetch script** `addons/godooclip/tools/fetch_ffmpeg.py`: stdlib only. It downloads BtbN LGPL ffmpeg 9.1 from one pinned, dated autobuild, checked by sha256, into `addons/godooclip/ffmpeg/<platform>/` (`.gdignore`, git-ignored).
- **Tests:** Core; gdUnit4 drives the export plugin against a temp folder; the script's checksum check.
- **Real export:** needs the 4.7.2 mono export templates (not installed). Otherwise the engine test stands in and the board checks.
- **Docs:** README, CHANGELOG, brief §4.5/§5/§6.6.

## Result
**Built** (as in the plan):
- **Core:** `ExportChoice`, which gives the copy / none / unsupported choice per preset, the file list, the missing files, and `MayRecord`. Also `ClipSettings.FeatureTagKey` (default `playtest`) and `SanitizeFeatureTag`.
- **Runtime:** `ClipReporter.StartRecording()` starts nothing in an exported build without the tag. This covers `enabled` and the game's own calls.
- **Editor:**
  - `GodooclipExportPlugin`: in `_ExportBegin`, the choice plus a check for missing files. A missing ffmpeg is an export-log error that names the fetch command; an unsupported platform gets a warning.
  - `_ExportEnd` copies the three files and sets the execute bits on Linux.
  - The plugin registers `feature_tag` and adds and removes the export plugin.
- **`addons/godooclip/tools/fetch_ffmpeg.py`:** pins BtbN `autobuild-2026-11-30-12-45` (n9.1-7-gb19b76de55) with sha256 per platform. Options: `--archive`, `--update TAG`. It writes `NOTICE.txt` and puts `.gdignore` and `.gitignore` (`*`) in the `ffmpeg/` folder.
- **Docs:** addon README (install, fetch, API, settings, export, licences and patents), CHANGELOG 1.0.0 (Unreleased; the release card sets the date), and brief layout, §4.5 "as built", §5, §6.6 decision.

**Checks:**
- Core **744 passed** (11 new); gdUnit4 `~Clip` **11 passed** (3 new: a playtest export copies the 3 files with the execute bit; a release export copies nothing; a missing build names the fetch command). Script tests (`python3 -m unittest discover -s tests/godooclip_tools`): **4 passed**. Build without warnings; headless editor load clean (only the old godot_mcp warning).
- **Fetched for real:** both checksums matched.
  - `ffmpeg.exe` is 138 MB and `ffmpeg` 146 MB.
  - Their configure strings show `--enable-version3` and `--enable-libopenh264`, and no `--enable-gpl`.
  - The licence is **LGPL v3**, not 2.1 as I first wrote. The notice was fixed.
- **openh264, its first run:** a nested-kwin demo report with the fetched Linux build first on PATH. `clip.mp4`: h264 Constrained Baseline (no x264 SEI; the system ffmpeg has no openh264), 742 kbit/s, 11.85 s, plus aac.

**Surprises:**
- **Binary size:** about 140 MB per platform, so every playtest build grows by that. Idea card `clp-idea-small-ffmpeg`, now the M3 card `clp-m3-minimal-ffmpeg`.
- **Export errors:** `AddMessage` errors are shown in the export log, but they don't stop the export.

**Real export (acceptance), with Godot 4.8 and its templates** (board: 4.8 is fine; 4.7.2 templates are not installed):
- **Setup:** a copy of the project in the scratchpad, so the 4.8 editor rewrote nothing here. Two Linux x86_64 presets, `Linux Playtest` (custom feature `playtest`) and `Linux Release`. The demo was the copy's main scene, because release templates refuse a scene path on the command line.
- **File lists:**
  - Playtest: `Game.x86_64`, `Game.pck`, `data_…/`, plus `ffmpeg` (execute bit set), `ffmpeg-LICENSE.txt` and `ffmpeg-NOTICE.txt`.
  - Release: only `Game.x86_64`, `Game.pck` and `data_…/`.
  - `Game.pck` is the same size in both (1.79 MB), so the `ffmpeg/` folder is not packed (`.gdignore` works).
- **Run in nested kwin, with `/usr/bin` (the system ffmpeg) on PATH:**
  - The playtest build: `report … Ok`. The folder holds `clip.mp4` (h264 Constrained Baseline, so openh264 from the bundled copy, 9.9 s, plus aac) and `message.txt`.
  - The release build: `report … Unavailable`, with no recorder although the demo calls `StartRecording()`.
- **Found by the export:**
  - The new `tests/godooclip/ClipExportTests.cs` broke the export build: the `ExportRelease` build lacks `TOOLS`. It is now wrapped in `#if TOOLS`, like `WfcPinBoxTests`.
  - Older and unrelated: `tests/godoowave/WfcPreviewMeasureTests.cs` breaks it the same way, so no export of this repo's project built before either. Patched only in the copy; bug card `wfc-bug-export-build-measure-test`.
- The Linux preset's features matched; `linux` or `linuxbsd`, both are accepted.

**Not verified:**
- An export with 4.7.2.
- Windows: the export and running `ffmpeg.exe` (SmartScreen).
- The script tests don't run in CI.

## Review (stern-reviewer, 2026-12-18, on commit 1ac29c6)
**Verdict: changes requested.** Two major findings and two minor ones:
1. **Major, gate only in the autoload:** a `ClipRecorder` node placed in a scene (it is a GlobalClass) recorded in a release export whenever ffmpeg was on the player's PATH.
   - **Fixed:** `ClipRecorder._Ready` checks `ExportChoice.MayRecord` first, so every way of starting a recorder goes through the gate. The autoload keeps its own check, so `IsRecording` stays false.
   - Not run in an export: the 4.8 export run covered the autoload path. The new check is the same one, unit-tested in Core.
2. **Major, third-party licences:**
   - The BtbN build links about 60 libraries in statically, and the archive carries only FFmpeg's `LICENSE.txt`, which I checked.
   - Their BSD, MIT and Apache notices and the GPL v3 text that LGPL v3 builds on are missing from playtest builds.
   - **Board decision:** our own minimal build, card `clp-m3-minimal-ffmpeg` (todo, M3). Until it is done, playtest exports from this card lack those notices.
3. **Minor, `.pyc` files committed:** the two `__pycache__` files are removed from the index, and `.gitignore` now has `__pycache__/` and `*.pyc`.
4. **Minor, partial installs:**
   - **Fixed:** the script unpacks into `.<platform>.partial` and swaps it in once the binary, licence and notice are all written. A failure leaves the previous install or none.
   - Tests: refusal leaves nothing behind; a failed re-fetch keeps the old install; a re-fetch replaces it.
   - A real re-fetch of linux64 over the existing install worked.

After the fixes: Core **744**, gdUnit4 `~Clip` **11**, script tests **6**, build without warnings.

- **Licence finding, resolved by `clp-m3-minimal-ffmpeg` (2026-12-18):** our own build carries every licence it needs; the export plugin copies its `LICENSE.txt` and `NOTICE.txt` unchanged.

## Superseded (2026-12-19)
The board chose its own MJPEG `.avi` without ffmpeg, because the GitHub ffmpeg release was taken down over hosting concerns. `clp-m3-remove-ffmpeg-2026-12-19` removes this work, except the feature-tag gate. The Windows check is no longer needed.

**Closed 2026-12-19 (board):** superseded. godooclip 1.0.0 shipped without ffmpeg (`clp-m3-remove-ffmpeg`, tag `godooclip-v1.0.0`); the work here stays in git history.
