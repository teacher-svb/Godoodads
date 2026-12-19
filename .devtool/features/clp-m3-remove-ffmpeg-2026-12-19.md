---
id: "clp-m3-remove-ffmpeg-2026-12-19"
status: "todo"
priority: "high"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T23:25:27.000Z"
modified: "2026-12-19T00:16:45.000Z"
completedAt: null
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
