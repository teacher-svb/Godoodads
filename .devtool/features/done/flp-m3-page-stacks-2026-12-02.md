---
id: "flp-m3-page-stacks-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T12:08:21.000Z"
modified: "2026-12-02T12:35:10.000Z"
completedAt: "2026-12-02T12:26:16.453Z"
labels: ["v1.0.0", "m3", "core", "runtime"]
order: "Zr"
---
# FLP M3: Page stacks (book thickness)

Board request: the book gets volume. Brought into v1 from brief §9 (the page-stack edge was out of scope); brief §4.1 updated.

The book is drawn with height as an upward shift on screen (y − lift·z), so a stack shows its thickness as a band of paper edges under each half, and its top page sits higher by the stack's height.

- Core `PageStack`: content sheets (⌈N/2⌉) left and right of each spread, the stacks under a turning sheet, and where the sheet lies before and after its turn. Covers are not counted.
- `FlipBookStyle`: `SheetThickness` (px per content sheet, 0 = flat book), `StackEdgeColour`, `StackLineColour`.
- `FlipBook`: reserves the full stack height at the top of its rect (pages are that much shorter), so the book does not jump; each half's page sits at its stack's height with an edge band under it (`StackEdge` node). Editor view uses the same page rect.
- The turning sheet starts on top of its stack and lands on the other (`flip_page.gdshader`, card flp-m3-sheet-lift).

## Acceptance
- Core: sheet counts per spread for odd and even N and N = 0, cover sheets, turn heights (unit tests).
- Engine: page rects and edge bands follow the stacks at rest and during a turn; a flat book (thickness 0) keeps the old layout.
- Looks right in the test bench (manual).

## Result
- Core `PageStack`: `Sheets` (⌈N/2⌉), `Left`/`Right(spread)`, `Under(from)` (the stacks while a sheet is in the air, matching `Spreads.Under`), `SheetHeights(from)`, `TurnHeights(turn)`. 9 unit tests (odd/even/0 pages, totals on every spread, content and cover sheets, range checks).
- `FlipBookStyle` group *Thickness*: `SheetThickness` (0.6 px, 0 = flat), `StackEdgeColour`, `StackLineColour`.
- `FlipBook`: reserves sheets × thickness at the top of its rect (pages that much shorter); `Rest` and `ShowTurn` set the stacks (at rest from the spread, during a turn from `PageStack.Under`) and lay out; each half's page sits at reserve − its stack, with an internal `StackEdge` band (paper colour, a line every 2 px) below it. The turning page's node sits at the book's base. Editor view uses the same page rect.
- `PageStackLayoutTests` (3 engine tests): page and band rects at rest, mid-turn and after landing; a flat book keeps the whole rect; a closed book stands on all its sheets.
- Test bench: `SheetThickness = 3` (the journal has only 4 sheets). Screenshots: right half on 9 px, left on 3 px, edge bands below; mid-turn the sheet lifts off the right stack.
- Core 635, engine 192 pass; `shader_check`, `slot_check`, headless loads clean.
- **Manual check:** test bench.

## Review (stern-reviewer) and fixes
- **Major, fixed:** with the default 0.6 px per sheet, the reserve, page offsets and page height were fractional, so resting pages drew their slot texture at sub-pixel offsets and stretched by a fraction: blurred text (brief §6.3 wants 1:1 pages pixel-identical). `FlipBook.StackHeight(sheets)` now snaps every stack height (and the reserve) to whole screen pixels with the book's global scale; the turning sheet gets the same snapped values. New engine test: 7 pages at 0.6 px, every page top and height whole on every spread.
- **Minor, fixed:** in the editor the page view did not follow style changes. The `Style` setter re-applies the view, the book follows the style's `Changed` signal (`SheetThickness` emits it), and a page removed in the editor lays the view out again (deferred). Method-name Callables, so it survives assembly reloads. **Not verified by hand.**
- Core 636, engine 193, `shader_check`, `slot_check`, headless loads pass.
- Board checked it in the test bench and approved it on 2026-12-02.
