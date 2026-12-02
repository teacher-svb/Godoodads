---
id: "flp-1-0-2-cover-spine-gap-2026-12-02"
status: "done"
priority: "high"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T16:00:00.000Z"
modified: "2026-12-02T16:40:00.000Z"
completedAt: "2026-12-02T16:40:00.000Z"
labels: ["v1.0.2", "runtime", "bug"]
order: "f6"
---
# FLP 1.0.2: No see-through split while a cover turns

Reported from a user project (screenshot): while the front cover opens, a vertical strip as wide as the spine between the turning cover and the right page is see-through.

Cause: `FlipBook.Layout` shows the spine strip only while both halves have a board. During a cover turn only one half has one, so the strip was hidden, but the cover turns on its own edge of the spine (`hinge_from_to`, brief §4.3), and that hinge crosses the strip during the turn. Nothing was drawn between the hinge and the lying board.

Fix in `addons/godooflip/Runtime/FlipBook.cs`: while a cover turns (spine width > 0), the strip and its edge run from the lying board's edge to the cover's hinge, which `ApplyProgress` follows (linear in progress, as `hinge_x` with the rigid shape's straight curl). Width 0 at the start of opening, the full spine when it lands; the reverse when closing.

## Result
- `PageStackLayoutTests.The_spine_joins_the_boards_while_both_halves_have_one` now checks mid-turn that the strip ends at the right board's edge (406) with a width between 0 and 12 (it asserted the old, hidden strip before). Engine suite 203/203 passed.
- Not verified: the look on screen. Please check opening and closing (front and back) in the journal demo or your project; the spine colour/texture now shows in the gap, stretched to the strip's width as it grows.
- Released as 1.0.2 on the user's go-ahead: plugin.cfg, CHANGELOG Fixed entry, root README row, CLAUDE.md.
