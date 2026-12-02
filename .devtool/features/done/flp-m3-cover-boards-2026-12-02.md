---
id: "flp-m3-cover-boards-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T12:08:21.000Z"
modified: "2026-12-02T13:27:18.000Z"
completedAt: "2026-12-02T13:04:28.883Z"
labels: ["v1.0.0", "m3", "runtime"]
order: "Zp"
---
# FLP M3: Covers: boards, overhang, closed and centred

Board request with the book's thickness. The covers get a board thickness (an edge band in a darker cover colour) and overhang the pages a little on the top, bottom and outer side. Needs the rigid covers card (brief §4.3: covers slightly larger than the pages, open and close with centring), so it is built with or after that work: the covers' size and the closed book's layout are decided there.

## Scope
- `FlipBookStyle`: `CoverThickness` (px), `CoverOverhang` (px), board edge colour (default: cover colour darkened).
- The board under each stack; a cover lies on top of all content sheets or on none (`PageStack.SheetHeights`), plus its own thickness.

## Design (2026-12-02, board said go)
- Brief §4.3 in full: rigid covers, slightly larger than the pages (overhang top, bottom, outer side), with a board thickness; closed shows one cover and the book is centred on it; opening turns the front cover and slides the book so the open spread is centred, in one tween (stepped too); closing the reverse.
- **Piles:** each half is a pile of layers. Open: its cover board (inside up), the sheets, the top page. Closed: back board, all sheets, front board (outside up). Core `PageStack.Pile(spread)` gives (boards, sheets) per side; the sheet in the air lies on and lands on piles the same way (covers included). Heights on screen: boards × `CoverThickness` + sheets × `SheetThickness`, snapped to whole pixels.
- **Covers drawn straight from the style** (cover-sized texture or colour rects), no longer through the page slots; a side whose top face is a cover shows its board, its page slot shows nothing. A turning cover gets the cover textures (a 1×1 texture of the cover colour when there is none) and the cover size on its mesh.
- **Size:** the book's rect holds the open book: page width = half − overhang, page height = height − tallest pile (closed book) − 2 × overhang.
- Each layer shows its edge as a band below it: sheet lines for paper, plain `CoverEdgeColour` for boards.
- Spine strip: separate card, next.

## Result
- Core `PageStack` now works in piles: `Pile(Boards, Sheets)` with `Height(board, sheet)`, `Piles(spread)`, `Under(from)`, `SheetPiles(from)`, `TurnPiles(turn)`, `Tallest`. 11 unit tests (open halves on their boards, closed book on one half, every spread keeps all sheets and both boards, content and cover sheets lifting and landing).
- Core `BookLayout(Size, Overhang, Reserve)`: page and cover size, spine, page/cover rect at a height, and the closed book's sideways offset (half a cover). 6 unit tests.
- `FlipBookStyle` *Covers*: `CoverOverhang` (8 px), `CoverThickness` (4 px), `CoverEdgeColour`, `CoverLook(side)`. Overhang and thickness emit `Changed` for the editor view.
- Runtime: everything drawn moved under an internal root `Book` that slides sideways; a `BookHalf` per side draws its pile (board + edge, sheet edges, top page, top board + edge on a closed book); `CoverFace` draws a cover side. Covers left `PageCache` and the slots (pages only now). Opening/closing tweens the slide with the turn's progress (so it steps with `TurnFramesPerSecond`). Turning covers get cover textures and the cover size. The editor placeholder draws the open book on its boards; the editor page view uses the run-time page rect.
- Tests: `PageStackLayoutTests` rewritten (piles at rest and mid-turn, closed book centred on its cover and sliding open, closing to the back, whole pixels with fractional thickness and overhang, flat book). Cache tests reduced to pages. Core 644, engine 193 pass; `shader_check`, `slot_check`, headless loads clean.
- Screenshots: closed book centred with its edge bands; the rigid cover mid-turn while the book slides; open book framed by the covers.
- **Manual check:** test bench (Close / Open / Next on both ends; Pixel look while opening).
- Board checked it in the test bench and approved it on 2026-12-02. Committed without a stern-reviewer pass (board asked to commit).

## Review (stern-reviewer, after the commit) and fixes
- **Major, fixed:** the closed book's offset was set only at rest, so a resize (or a resize mid-turn) left it off centre until the next landing. The slide's ends are now computed in `Layout` (`LayTurnExtras`) from the turn and the current size, and applied with the turn's progress (`ApplyProgress`). Engine test: a closed book resized from 800 to 1200 to 810 wide stays centred.
- **Minor, fixed:** the offset at rest is snapped to whole pixels (`SnapSigned`), so a closed cover's title does not blur at e.g. 810 px wide.
- **Minor, fixed:** a lifted sheet's own edge band vanished for the whole turn (4 px for a cover). Two internal bands (`LiftFromEdge`, `LiftToEdge`) stay where it lifted off and where it lands, fading out over the first quarter and in over the last. Engine test on the front cover.
- **Minor, fixed:** the slide test used an inclusive `IsBetween`, so it passed with no slide; it now asserts strictly between, on a slower turn.
- Core 645, engine 198 pass; `shader_check` (passed 3 runs; one earlier run failed its stack checks while the window was being resized by the desktop, not reproducible), `slot_check`, headless loads clean.
