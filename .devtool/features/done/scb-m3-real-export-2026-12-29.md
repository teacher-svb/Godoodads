---
id: "scb-m3-real-export-2026-12-29"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T19:15:00.000Z"
completedAt: "2026-12-29T19:15:00.000Z"
labels: ["v1.0.0", "m3", "editor", "test", "acceptance"]
order: "d2"
---
# SCB M3: A real export, run and checked

Spec: `docs/briefs/godooscribe.md` §8 (AC-9, AC-10).

Script that exports a small C# project with the addon and runs the result: used files are there, unused and internal `.md` files are not. "All resources" and "selected scenes" presets, an existing `include_filter`, a missing file.

**Acceptance:** passes on 4.7.2 (pack) and 4.8 (full Linux export; templates are installed).

## Result
`demo/godooscribe/tools/export_check.sh`, about 25 s. All checks pass on 4.7.2 (packs) and 4.8 (packs and a Linux build that was run): "all resources" twice, "selected scenes" with an `include_filter`, a text resource without `[Tool]`, uncompressed and compressed `.res`, `.scn`, the project setting, missing files. Files that nothing uses, `CLAUDE.md` and the addon's own README stay out. Two deliberate breakages (binary files not scanned, missing files not reported) each made it fail.

Not covered: a Linux build on 4.7.2 (no templates installed), other platforms, two exports in one editor session.
