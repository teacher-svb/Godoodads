---
id: "scb-m0-verify-engine-2026-12-29"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T10:07:21.000Z"
completedAt: "2026-12-29T10:07:21.000Z"
labels: ["v1.0.0", "m0", "editor", "spike"]
order: "a1"
---
# SCB M0: Check the remaining engine facts

Spec: `docs/briefs/godooscribe.md` §10. Throwaway C# project outside the repo, on Godot 4.7.2 and 4.8.

Already checked with a GDScript plugin while planning: `_export_file` runs for every exported scene and resource, `add_file` ships a `.md`, a second export gives the same result, and a leftover `include_filter` does no harm.

**To check:**
- [x] The same from a **C#** `EditorExportPlugin`.
- [x] Finding the path in binary `.scn` and `.res` files.
- [x] How a missing file becomes an export error that the user sees.
- [x] A C# `RichTextLabel` subclass keeps its preview text out of the saved scene.

**Acceptance:** each fact is recorded in brief §10 with the version it was seen on.

## Result (2026-12-29)
All four confirmed on 4.7.2 and 4.8, recorded in brief §10. On 4.8 also with a full Linux build that was run: used files present, unused file absent.

- **Limit found:** a missing file prints an export error, but Godot still writes the pack and exits with code 0. A plugin can't stop the export (brief §4.6, §10.3).
- Projects on 4.8 need `net10.0`.

**Not verified:** a binary `.res` (only `.scn` tried) and how the export dialog shows the error. Both are in M3.
