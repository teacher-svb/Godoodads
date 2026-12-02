---
id: "flp-m3-spine-strip-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T12:57:22.000Z"
modified: "2026-12-02T13:27:18.000Z"
completedAt: "2026-12-02T13:04:27.885Z"
labels: ["v1.0.0", "m3", "core", "runtime"]
order: "ZqV"
---
# FLP M3: Spine strip

Brief §4.3: a spine strip (colour or texture, width set in the style) shows between the two sides when the book is open. Board decision (2026-12-02): **between the boards**: the covers are joined by the spine, the two boards sit a spine-width apart and the strip fills the gap at board height, with its own edge band. The pages still meet in the middle over it, so it shows in the overhang above and below the pages and in its band.

- Core `BookLayout`: a spine width; boards sit half of it off the middle, pages still meet in the middle; the page width and the closed book's offset include it.
- `FlipBookStyle`: `SpineWidth` (px), `SpineColour`, `SpineTexture`.
- Runtime: a spine strip node between the boards, shown while both halves have a board (open, or a page turning); hidden on a closed book and during cover turns.
- A turning cover hinges on its own edge of the spine: its hinge moves from one side of the strip to the other during the turn (`hinge_from_to` in `flip_bend.gdshaderinc`, like the lift between piles), so it starts and lands exactly on its board.

## Acceptance
- Core: board, page and spine rects and the closed offset with a spine (unit tests).
- Engine: spine shown on open spreads and page turns, hidden closed and during cover turns.
- Windowed: a cover with a hinge shift starts and lands on its board's rect.
- Looks right in the test bench (manual).

## Result
- Core `BookLayout` gets `Spine` (and `HalfSpine`, `SpineStrip(height)`): boards sit half the spine off the middle; a cover keeps its outer overhang exactly and is half the spine narrower, so the page width does not change and the page reaches over the strip to the middle; the closed offset centres the cover. New unit test (7 layout tests).
- `FlipBookStyle`: `SpineWidth` (12 px, emits `Changed`), `SpineColour`, `SpineTexture`, `SpineLook`. The width is snapped to an even pixel count so each board sits whole pixels off the middle.
- `FlipBook`: internal `Spine` (`CoverFace`) and `SpineEdge` band under the halves, at board height, shown while both halves have a board. `flip_bend.gdshaderinc` `hinge_from_to` / `hinge_x(r)`: a turning cover's hinge moves from its board's edge of the strip to the other (page and shadow shaders); pages hinge in the middle. `TurningPage.SetHinge`.
- Tests: engine test (hidden closed and during the front cover's turn, between the boards when open, shown during a page turn, closed-back offset with the spine); `PageStackLayoutTests` pin spine 0 for their exact rects. Windowed `shader_check` adds: a rigid cover with a 12 px spine starts on the right board and lands on the left, clear of the strip. Core 645, engine 194, `shader_check`, `slot_check`, headless loads pass.
- Screenshots: the strip between the bare left board and page 1; the front cover swinging across it while closing.
- **Manual check:** test bench.
- Board checked it in the test bench and approved it on 2026-12-02. Committed without a stern-reviewer pass (board asked to commit).

## Review (stern-reviewer, after the commit) and fixes
- **Minor, fixed:** with no spine strip showing (closed book, cover turning), pages and sheet edges reached the middle, half the spine past the boards: a stub of paper edges beside a closed book, and page 1 appearing past the opening cover's hinge. `BookHalf` now clips the paper (sheet edges and top page) to the board's edge in that case (`Paper` clip node, inset = half the spine). Engine test.
