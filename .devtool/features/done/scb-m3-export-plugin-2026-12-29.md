---
id: "scb-m3-export-plugin-2026-12-29"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-31T10:00:00.000Z"
completedAt: "2026-12-31T10:00:00.000Z"
labels: ["v1.0.0", "m3", "editor"]
order: "d1"
---
# SCB M3: Export plugin and the extra files setting

Spec: `docs/briefs/godooscribe.md` §4.6 (AC-9, AC-10).

- `EditorExportPlugin` that scans each exported scene and resource and adds the files found, each once. Binary `.scn`/`.res` as found in `scb-m0-verify-engine`.
- Project setting with extra files, for paths built in code (`Register` pattern of `GodooclipPlugin`).
- A used file that doesn't exist is an export error naming the file and the scene.

**Acceptance:** build and headless editor load without errors; checked in `scb-m3-real-export`.

## Result
`TextFileExportPlugin`, and the project setting `godooscribe/export/extra_files`. Files are recognised by their first bytes, not their extension. Uncompressed binary resources without a known extension in their bytes are skipped, so large meshes are not converted to text. Build without warnings, headless editor load without errors.

## Manual check
1. Build, focus Godot, enable **godooscribe** in Project Settings > Plugins. In Project Settings > General, **Godooscribe > Export** has **Extra Files**, with a file picker per entry.
2. Export a scene with a ScribeLabel from the Export dialog, twice without closing Godot: the text shows in the game both times.
3. Rename the text file and export again: the dialog names the missing file and the scene.

## Review fixes
Independent review of 2026-12-31: approved with three minor findings, all handled. Binary resources are converted only when they also contain `res://`; `.md` alone occurs by chance in large meshes and cost up to 1.5 GB of memory. Written down: the project must be built before a command-line export, and a game's own format must be registered in the editor too. The reviewer also ran two exports in one editor process: both had the same files.
