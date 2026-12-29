---
id: "scb-m3-real-export-2026-12-29"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T10:02:17.000Z"
completedAt: null
labels: ["v1.0.0", "m3", "editor", "test", "acceptance"]
order: "d2"
---
# SCB M3: A real export, run and checked

Spec: `docs/briefs/godooscribe.md` §8 (AC-9, AC-10).

Script that exports a small C# project with the addon and runs the result: used files are there, unused and internal `.md` files are not. "All resources" and "selected scenes" presets, an existing `include_filter`, a missing file.

**Acceptance:** passes on 4.7.2 (pack) and 4.8 (full Linux export; templates are installed).
