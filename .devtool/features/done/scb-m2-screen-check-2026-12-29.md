---
id: "scb-m2-screen-check-2026-12-29"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T16:36:00.000Z"
completedAt: "2026-12-29T16:36:00.000Z"
labels: ["v1.0.0", "m2", "runtime", "acceptance"]
order: "c3"
---
# SCB M2: Every element looked at in a real RichTextLabel

Spec: `docs/briefs/godooscribe.md` §8 (AC-8). Comparing strings is not enough.

A check scene with every element: headings with and without sizes, bold, italic, strikethrough, inline code, code block with brackets and indentation, nested lists, quote, table, rule, link, image, missing image, literal `*`. Screenshots in an isolated nested KWin on 4.7.2 and 4.8.

**Acceptance:** screenshots looked at and findings recorded here; faults fixed or given their own card.

## Result
`demo/godooscribe/tools/elements_check.tscn` (needs a window; `-- --shot=path.png` saves a screenshot). Looked at on Forward+, on 4.7.2 and 4.8: all elements are right, and the two screenshots differ only in the edges of the SVG image.

- **Code has no monospace font** with Godot's default theme: RichTextLabel falls back to the normal font. A project sets `mono_font` in its theme; goes into the README.
- **Missing image:** nothing shows and Godot logs an error. Its alt text is not shown either.
- **Quotes** are only indented, as in Edugame.
