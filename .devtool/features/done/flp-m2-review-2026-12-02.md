---
id: "flp-m2-review-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T10:44:41.000Z"
modified: "2026-12-02T11:37:01.000Z"
completedAt: "2026-12-02T11:37:01.000Z"
labels: ["v1.0.0", "m2", "review"]
order: "b5"
---
# FLP M2: Milestone review

Demo for the board. The board moves this card to *Done* when approved. Do not start M3 before that.

## Review checklist for the board
Focus Godot first so it loads the new build. Open `demo/godooflip/test_bench.tscn` and press F6.
1. **Next / Back:** pages curl from the top corner and land; text on the turning page stays readable and is mirrored correctly on its back.
2. **Fast clicking:** click Next quickly several times: every turn lands, none skipped, the queued ones run faster, the last lands at normal speed (up to 3 waiting clicks).
3. **Pause tree** on, then Next/Back: the book still turns.
4. **Close to front / back, Open:** the covers turn rigid. The book is not centred when closed yet (M3), so a closed book sits to one side.
5. Day 7 (odd page count): the last spread has a blank page facing the inside back cover.
6. Look at the fold at mid-turn, especially between rows near the top corner (brief §4.2 fold order).
7. **Pages as child nodes (`flp-m2-child-pages`):** in the editor, expand the FlipBook in `test_bench.tscn` and select `Day1`, `Day2`, `Day3` (or the `Text` inside one): only that page shows, page 1 and 3 on the right half, page 2 on the left. Run the scene: all seven pages turn as before. After a rebuild, focus Godot and select a page again (assembly reload).
8. Optional: `$GODOT --path . --resolution 1280x720 res://demo/godooflip/tools/shader_check.tscn` and `slot_check.tscn` print their checks.

## Summary
- Cards: page shader, page slots, page sources, turning: all done (results on each card).
- Found by looking, fixed: scene property order (book shown at 64 × 40), a single slot render caught pages before their text laid out, now 3 frames.
- Tests: Core 564, engine 172, two windowed checks.
- M0, M1 and M2 are on `godooflip-1.0` (pushed, `fce7468`). The child-page change is not committed yet.
- Board request at this review: pages as child nodes of the FlipBook (`flp-m2-child-pages`), in review.
