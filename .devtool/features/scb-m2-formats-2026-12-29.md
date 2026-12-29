---
id: "scb-m2-formats-2026-12-29"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T10:02:17.000Z"
completedAt: null
labels: ["v1.0.0", "m2", "resources"]
order: "c0"
---
# SCB M2: Formats: options resources and the extension list

Spec: `docs/briefs/godooscribe.md` §4.3 (AC-1).

- A `[Tool]` options resource for Markdown with the converter's options, so the inspector can edit them.
- One list from file extension to format. Adding a format is a converter class, its options resource and one line here.

**Acceptance:** a test adds a dummy format without changing the Markdown classes; an unknown extension gives a clear error.
