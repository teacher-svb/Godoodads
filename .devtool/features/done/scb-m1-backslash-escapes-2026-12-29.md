---
id: "scb-m1-backslash-escapes-2026-12-29"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T12:24:19.000Z"
completedAt: "2026-12-29T12:24:19.000Z"
labels: ["v1.0.0", "m1", "core"]
order: "b1"
---
# SCB M1: Backslash escapes

Spec: `docs/briefs/godooscribe.md` §4.2 (AC-3).

A backslash before Markdown punctuation gives that character: `\*`, `\_`, `\[`, `\``, and `\|` inside a table cell. Inside code a backslash stays a backslash. Before any other character it stays too. This is the one intended change in output.

**Acceptance:** tests for each case, also inside bold, links, headings, lists and tables, and at the start of a line (`\- ` is not a list, `\# ` is not a heading).

## Result (2026-12-29)
All cases of the card are tested (`ScribeMarkdownEscapeTests`).

- `\|` in a table cell is a pipe **also inside code**, as on GitHub: a table has no other way to write one. This is the one exception to "a backslash in code stays".
- `\[` and `\]` give a literal bracket also with Escape Literal Brackets off.
