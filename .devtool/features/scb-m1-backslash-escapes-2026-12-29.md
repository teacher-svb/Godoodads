---
id: "scb-m1-backslash-escapes-2026-12-29"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T10:02:17.000Z"
completedAt: null
labels: ["v1.0.0", "m1", "core"]
order: "b1"
---
# SCB M1: Backslash escapes

Spec: `docs/briefs/godooscribe.md` §4.2 (AC-3).

A backslash before Markdown punctuation gives that character: `\*`, `\_`, `\[`, `\``, and `\|` inside a table cell. Inside code a backslash stays a backslash. Before any other character it stays too. This is the one intended change in output.

**Acceptance:** tests for each case, also inside bold, links, headings, lists and tables, and at the start of a line (`\- ` is not a list, `\# ` is not a heading).
