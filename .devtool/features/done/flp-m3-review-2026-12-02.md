---
id: "flp-m3-review-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:07:43.000Z"
modified: "2026-12-02T13:17:25.000Z"
completedAt: "2026-12-02T13:17:25.000Z"
labels: ["v1.0.0", "m3", "review"]
order: "d3"
---
# FLP M3: Milestone review

Demo for the board. The board moves this card to *Done* when approved. Do not start M4 before that.

## Review checklist for the board
Focus Godot first so it loads the new build. Open `demo/godooflip/test_bench.tscn` and press F6.
1. **Covers:** Close to front / Close to back / Open: the closed book is centred on its cover, the cover turns rigid, the book slides to the open spread in the same move. Covers overhang the pages; their board edges show as dark bands.
2. **Spine:** a darker strip between the boards, visible above and below the pages; a turning cover swings across it.
3. **Thickness:** the left stack grows and the right shrinks as you read; a turning page lifts off one stack and lands on the other.
4. **Shading:** spine shadow on the turning page, curl shading, the cast shadow on the page below (also on backward turns, never darker than one layer, never outside the book).
5. **Sounds:** rustle on page turns, thumps on open and close; with **Pause tree** on, turns and sounds still run.
6. **Input:** arrow keys turn, Escape closes.
7. **Pixel look:** stepped turns on a coarse grid, the slide steps too.
8. Optional: `$GODOT --path . --resolution 1280x720 res://demo/godooflip/tools/shader_check.tscn` prints its checks.

## Summary
- Cards done: input actions, sounds, spine shadow, curl shading, cast shadow, stepped framerate, page stacks, sheet lift, covers (boards, overhang, centring), spine strip, pause.
- Brief: thickness came into v1 from §9; curl shading and cast shadow added to §4.2; covers drawn from the style and the spine between the boards (§4.3).
- Reviews: stern-reviewer on child pages, input/sounds/shading and framerate/thickness, all findings fixed. Covers and spine (4b58713) were committed without a review, at the board's request.
- Tests: Core 645, engine 195; `shader_check` and `slot_check` pass.
- On `godooflip-1.0`, PR #36 (not a release; no tag until M5).

## Result
- Board approved M3 on 2026-12-02.
