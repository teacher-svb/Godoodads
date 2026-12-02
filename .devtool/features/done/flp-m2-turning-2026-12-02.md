---
id: "flp-m2-turning-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T10:44:41.000Z"
modified: "2026-12-02T11:04:09.000Z"
completedAt: "2026-12-02T11:04:09.000Z"
labels: ["v1.0.0", "m2", "runtime"]
order: "b4"
---
# FLP M2: Turning in the runtime

`FlipBook` drives `TurnQueue`: `Next`, `Previous`, `GoTo`, a Tween on progress (pause mode follows the book), hurried turns faster, signals `TurnStarted` and `TurnFinished`. `FlipBookStyle` gets the turn settings (duration, hurry factor, peak bend, row delay, curl, lift, grid size). Covers turn rigid but without the open/close centring (M3).

## Done when
- The test bench shows a book with Next and Back buttons and a page list, turning pages both ways; fast clicking queues.
- Engine tests: a Next during a turn is queued and lands; turns run while the tree is paused.

## Result (2026-12-02, not committed)
- `Runtime/FlipBook.cs`: builds at run time (placeholder in the editor) four `PageSlot`s, two resting `TextureRect`s and the `TurningPage`, all internal children. `Next`, `Previous`, `Open`, `Close(toFront)`, `GoToPage(page, animated)`, `GoToSpread`, `RefreshPage(page)`; `CurrentSpread`, `IsTurning`, `IsOpen`, `Spreads`; signals `TurnStarted(from, to)`, `TurnFinished(spread)`. Pages from `PageList` (inspector) or `Pages` (code); `StartSpread` (default 1). At rest the two slots show `Left`/`Right`; during a turn the sheet's faces move to the turning slots and the uncovered pages to the resting ones (`Spreads.Sheet`/`Under`), so each page Control is in one slot at a time. One `Tween` per turn (sine in-out), from the book, so it follows its process mode; hurried turns run `HurrySpeed` times faster; covers turn rigid.
- Slots render at the page's size on screen (`Size2DOverride` with stretch), laid out at the page size (§6.3).
- `FlipBookStyle`: turn duration, hurry speed, peak bend, row delay, curl, lift, grid size; `Shape`.
- Test bench `demo/godooflip/test_bench.tscn`: a journal built in code (BBCode text and a drawn map page, 7 pages so the last spread has a blank), Back, Next, Open, Close to front/back, Pause tree, spread readout.
- 5 engine tests (`FlipBookTurnTests`): a Next during a turn waits and lands; the sheet and the pages under it during a turn, both ways; turns run while paused; instant GoToPage and new pages keep the book consistent; a book outside the tree ignores calls.
- **Three problems found by looking at the bench, fixed:**
  1. The book showed at 64 × 40: my hand-written `.tscn` put `script` after `custom_minimum_size`, and the constructor (run on script attach) overwrote it. Fixed both ways: `script` first in hand-written scenes, and the floor moved to `_GetMinimumSize`. Rule added to CONVENTIONS.md.
  2. The turning page showed blank paper: a page moved to another slot needs a frame or two to lay out its text, and the slot rendered once. Slots now render for 3 frames after a change (`PageSlot.SettleFrames`), then stop; brief §4.1 and §8 updated, slot tests and `slot_check` adjusted (all pass).
  3. `EffectiveStyle` would have written a default style into `Style`; it uses a separate default now.
- Gates: Core 564, engine 172, shader_check and slot_check pass, headless editor load clean, build 0 warnings.
- Seen in screenshots: page 1 curls with its text at the start of a turn; after the turn page 2 and the map show, with the tree paused.
- Not verified: how it looks in motion, fast clicking by hand, covers (no centring yet, M3), a scaled book.
