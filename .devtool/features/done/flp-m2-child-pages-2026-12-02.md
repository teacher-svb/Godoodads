---
id: "flp-m2-child-pages-2026-12-02"
status: "done"
priority: "high"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T11:23:37.000Z"
modified: "2026-12-02T11:37:01.000Z"
completedAt: "2026-12-02T11:37:01.000Z"
labels: ["v1.0.0", "m2", "runtime"]
order: "b4m"
---
# FLP M2: Pages are child nodes of the FlipBook

Board request at the M2 review. Replaces the page sources of `flp-m2-page-sources` (brief §4.1).

## Decisions (board, 2026-12-02)
- **Children only:** the FlipBook's child Controls are content pages 1..N in tree order. `IFlipBookPages` and `FlipBookPageList` are removed. A game that builds pages from data adds child Controls in code.
- **Reparent while shown:** at run time the book parks its pages under one hidden internal holder and moves a page into a slot while it shows. Pages stay alive the whole time (no create/free per spread). `GetNode` paths to a page change at run time; hold references instead.
- **Editor view:** only the page selected in the Scene tree (or a node inside it) shows, at its place on the open book (odd pages right, even left); the others are hidden, like TabContainer's tabs.

## Scope
- `Runtime/FlipBook.cs`: page list from children, internal holder, adopt Controls added at run time, `PageCount`, `GetPage(int)`; editor selection view (`#if TOOLS`).
- `Runtime/PageCache.cs`: pages from the book's list; only covers are made and freed.
- Delete `Runtime/IFlipBookPages.cs`, `Resources/FlipBookPageList.cs`, `tests/godooflip/PageSourceTests.cs` (replaced by child-page tests).
- `demo/godooflip/test_bench.tscn`: the journal's seven pages as child nodes; `Sketch` gets its own script.
- Brief §2, §4.1, §7 M2 row.

## Acceptance
- Pages 1..N follow the children's tree order; non-Control children are not pages.
- A page keeps its state across turns (same instance in every slot).
- A Control added to the book at run time becomes the last page; the book stays on its spread where it still exists.
- Editor: selecting a page (or a node inside it) shows only that page at its half; saving the scene and running it shows every page.

## Result
- `FlipBook`: pages are its child Controls in tree order (non-Controls ignored). `Build` moves them under an internal hidden holder `Pages`; slots take them while they show and `PageCache.Keep` parks them again. New API: `PageCount`, `GetPage(int)`, `RemovePage(Control)` (detached, not freed). A Control added at run time is adopted as the last page through a deferred call (it cannot be reparented while it enters the tree), and the book stays on its spread. `Pages` / `PageList` are gone.
- `PageCache` takes the page list and the holder; only covers are made and freed. Covers are now freed with `Free()` once off their slot (a queued free showed up as an orphan node in tests).
- `PageSlot.Show` sets the page visible, since the editor view saves hidden pages as `visible = false`.
- Editor view (`#if TOOLS` in `FlipBook`): listens to `EditorSelection.SelectionChanged` through a method-name Callable (survives assembly reloads), shows the page holding the selected node at its half and hides the rest. With nothing selected yet, every page is hidden.
- Test bench: the seven journal pages are child nodes in `test_bench.tscn` (`Day1`..`Day7`, Day 3 is `Sketch.cs`); `TestBench.cs` only wires the buttons.
- Deleted `IFlipBookPages`, `FlipBookPageList`, `PageSourceTests`; new `PageChildrenTests` (6 tests: tree order, same instance through turns, run-time adoption, removal, every face, parking). `FlipBookTurnTests` builds its books from child Labels.
- Brief §2, §4.1 and the M2 row of §7 updated.
- Tests: Core 611 passed, engine 177 passed (godooflip 21). Headless editor load and a headless run of `test_bench.tscn` print no errors.
- **Not verified (needs the board):** the editor view (selection shows only that page at its half; hidden pages still turn at run time), and an assembly reload with the scene open.

## Review (stern-reviewer) and fixes
- **Major, fixed:** moving pages with `RemoveChild` + `AddChild` cleared the scene owner and unique names of every page and the nodes inside it (`%Day1`, `%Title` lookups failed after the first build; packing the running scene dropped the pages). Pages now move with `Node.Reparent` (`PageCache.Park`, `PageSlot.Show`) and are never left without a parent: `FlipBook.ShowFace`/`ClearSlot` release a slot's page to the holder before the slot drops it, and `Rebuild` parks pages before it clears the slots.
- **Pre-existing, fixed:** a rebuild mid-turn (style change, page added or removed) now lands the turn on its target and emits `TurnFinished`; waiting calls are dropped (documented on `Rebuild`).
- **Pre-existing, fixed:** `_ExitTree` no longer kills the turn's tween. A bound tween halts outside the tree and resumes on return, so a book removed mid-turn lands when it comes back instead of staying `IsTurning`.
- New tests: owner and unique names through build, turns and a mid-turn rebuild; rebuild mid-turn lands; out-of-tree mid-turn lands on return. Core 611, engine 180 (godooflip 24) passed; headless test bench clean.
- Board approved M2 on 2026-12-02. The editor view was not checked by hand.
