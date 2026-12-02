---
id: "flp-m3-sheet-lift-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T12:08:21.000Z"
modified: "2026-12-02T12:35:10.000Z"
completedAt: "2026-12-02T12:26:17.777Z"
labels: ["v1.0.0", "m3", "runtime"]
order: "Zq"
---
# FLP M3: Turning sheet lifts off its stack

Board request (brief §4.2). The turning page starts at the height of the stack it lies on and lands on the other stack's height (`PageStack.TurnHeights`), so it does not clip into the edge bands: `flip_page.gdshader` subtracts mix(start, end, p_row) from its screen y. The cast shadow falls on each stack at that stack's height (`flip_shadow.gdshader`, by the side of the spine it lands on).

## Acceptance
- Windowed check: with stacks, at p = 0 the turning page covers exactly the resting page it left, at p = 1 the one it lands on.
- Looks right in the test bench (manual).

## Result
- `flip_page.gdshader`: `stack_from_to` (px); each row's screen y is lowered by mix(start, end, p_row), so the sheet leaves the top of its stack and lands on the other. `flip_shadow.gdshader`: `stack_heights` (left, right px); each shadow point drops onto the stack on its side of the spine.
- `TurningPage.SetStacks(start, end, left, right)`; `FlipBook.ShowTurn` sets them from `PageStack.TurnHeights` / `Under` × `SheetThickness`.
- Windowed `shader_check`: with a 10 px start and 20 px end stack, the page spans exactly the left-behind page's rect at p = 0 and the landing page's rect at p = 1. All checks pass.
- **Manual check:** test bench (turns on a thick book, covers included).
- Board checked it in the test bench and approved it on 2026-12-02.
