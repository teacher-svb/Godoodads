---
id: "clp-m3-export-ffmpeg-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-18T16:30:00.000Z"
completedAt: null
labels: ["v1.0.0", "m3", "editor", "distribution"]
order: "c6"
---
# CLP M3: export hook, ffmpeg fetch, notices

`EditorExportPlugin` that copies ffmpeg next to the executable only for presets with the `playtest` feature. `tools/fetch_ffmpeg.py` downloads pinned LGPL builds (Windows + Linux x64, openh264) into a git-ignored folder; check the current release and size before pinning. Licence text and source link in the export. README, CHANGELOG.

**Acceptance:** a playtest export holds the recorder and ffmpeg; a release export holds neither (checked on the export file list).
