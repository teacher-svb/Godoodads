---
id: "scb-m1-review-2026-12-29"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T16:28:28.000Z"
completedAt: "2026-12-29T16:28:28.000Z"
labels: ["v1.0.0", "m1", "review"]
order: "b3"
---
# SCB M1: Milestone review

Demo for the board. The board moves this card to *Done* when approved. Do not start the next milestone before that.

## Results
- **Same output as Edugame's converter:** `credits.md`, `licences.md`, `CREDITS.md` and three documents, each with 32 option sets: identical. 200,000 random texts without backslashes or brackets in addresses: 0 differences.
- Core tests 771 passed (40 new), engine tests 212 passed, build without warnings, smoke test passes on 4.8 and 4.7.2.
- The Core timing tests failed twice while other work ran next to them; one cause was a slow random test of mine, now 0.2 s. Three runs after that passed.

**Not done yet:** looking at the output in a real RichTextLabel (`scb-m2-screen-check`), and an independent code review.

## Review checklist for the board
1. Read the cases in `tests/Core.Tests/ScribeMarkdownEscapeTests.cs`: input left, BBCode right.
2. Agree with `\|` inside code in a table, and with `%5B`/`%5D` in image addresses.

## Board decision
M1 approved, with an independent review before the commit and its findings fixed.

## Independent review (stern-reviewer): six findings, all fixed
1. **Quotes in link addresses (blocker):** Godot skips a `]` between quotes, so `Conway's_Game` in an address broke the label from there on. `"` and `'` are now `%22` and `%27` in `[url=]`.
2. **Huge tables:** 24 KB of text could use all memory. A table over 10,000 cells is now plain text.
3. **Slow lines:** three patterns took seconds on one long line. Links, images and autolinks now accept 2000 characters per part; the heading and table row patterns are trimmed in code. 13 hostile texts of 40 KB and more each take under 0.1 s.
4. **Tests that missed finding 1:** quotes are in the cases and in the random test, with a check that no tag contains one.
5. **Very deep lists** could overflow the stack: items below level 32 stay on that level.
6. **Code inside an image inside an address** left internal characters in the address.

An autolink now shows its address as typed, with only the address in the tag encoded. The comparison with Edugame's converter was repeated: still identical.
