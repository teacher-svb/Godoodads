---
id: "scb-m3-export-plugin-2026-12-29"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T10:02:17.000Z"
completedAt: null
labels: ["v1.0.0", "m3", "editor"]
order: "d1"
---
# SCB M3: Export plugin and the extra files setting

Spec: `docs/briefs/godooscribe.md` §4.6 (AC-9, AC-10).

- `EditorExportPlugin` that scans each exported scene and resource and adds the files found, each once. Binary `.scn`/`.res` as found in `scb-m0-verify-engine`.
- Project setting with extra files, for paths built in code (`Register` pattern of `GodooclipPlugin`).
- A used file that doesn't exist is an export error naming the file and the scene.

**Acceptance:** build and headless editor load without errors; checked in `scb-m3-real-export`.
