---
id: "scb-m1-converter-move-2026-12-29"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T10:02:17.000Z"
completedAt: null
labels: ["v1.0.0", "m1", "core"]
order: "b0"
---
# SCB M1: Converter interface and the Markdown converter

Spec: `docs/briefs/godooscribe.md` §4.1, §4.2 (AC-1, AC-2).

- `ITextConverter`: text in, BBCode out. Options go to each converter's constructor.
- `MarkdownToBbcodeConverter`, `MarkdownToBbcodeOptions` and `Escape` move from Edugame's `scripts/Lib/MDtoBB.cs` with the same names, defaults and output. Edugame is only read.
- The 9 checks of `CreditsTestRoom.TestMarkdown()` become Core tests. The endless-loop one ("- " and "## " without text) gets a timeout.

**Acceptance:** the 9 checks pass with unchanged expected output; no Godot type in Core.
