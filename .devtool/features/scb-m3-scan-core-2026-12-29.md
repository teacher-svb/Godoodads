---
id: "scb-m3-scan-core-2026-12-29"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T10:02:17.000Z"
completedAt: null
labels: ["v1.0.0", "m3", "core"]
order: "d0"
---
# SCB M3: Find the text files a scene or resource uses

Spec: `docs/briefs/godooscribe.md` §4.6 (AC-9).

Core function: the text of a `.tscn` or `.tres` in, the `res://` paths with a known extension out, without duplicates.

**Acceptance:** tests with a node property, a resource property such as Edugame's `CreditsText.TextFile`, arrays, escaped characters, a path inside a longer text, and other extensions.
