---
id: "flp-m2-page-slots-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T10:44:41.000Z"
modified: "2026-12-02T11:04:20.000Z"
completedAt: "2026-12-02T10:54:42.000Z"
labels: ["v1.0.0", "m2", "runtime"]
order: "b2"
---
# FLP M2: Page slots

The four `SubViewport` slots (brief §4.1): left, right, turning front, turning back, sized to the page. `UPDATE_ONCE` on content change only; `RefreshPage(index)`; pages that declare themselves live render every frame while visible. Paper texture behind every page.

## Done when
- At rest no slot renders; a content change renders that slot once (engine test via the slot's texture, windowed check for rendering).
- Check whether a turn started in the frame its slots were set already shows the new content (brief §6.2); wait a frame if not.

## Result (2026-12-02, not committed)
- `Runtime/PageSlot.cs` (`SubViewport`): paper colour and texture under one page Control; `Show(face, content)` / `Detach()` attach pages but never free them (the book owns pages, so a page can move between slots with its state); `Active`, `Refresh()`, `SetPageSize()`; live pages are Controls in the group `godooflip_live`. Input to pages is off (`GuiDisableInput`, §9).
- Render rule: inactive → Disabled; active and changed → Once (a render asked for while inactive is owed until it is active again); active and live → Always.
- `FlipBookStyle`: `PaperTexture`, `PaperColour`.
- 4 engine tests (`PageSlotTests`): update modes for inactive, changed, owed and live slots; pages attached, moved and never freed.
- Windowed check `demo/godooflip/tools/slot_check.tscn`, tree paused throughout, all pass: no render at rest for 10 frames; Refresh renders within one frame and stops; live renders every frame; inactive never renders; paper shows behind transparent content.
- Brief §6.2 answered: the main view shows a slot's new content in the first frame after it is set, so a turn needs no extra frame.
- `FlipBook.RefreshPage(index)` moves to `flp-m2-turning`, where the book gets its slots.
- My test bug, fixed: freeing a slot frees the page still in it, so the tests detach first.
- Gates: engine 163 pass, build 0 warnings.

## Later change (flp-m2-turning)
The single render (Once) caught a page just moved between slots before its text had laid out. Slots now render for `SettleFrames` = 3 frames after a change, then stop; tests and `slot_check` were adjusted and pass.
