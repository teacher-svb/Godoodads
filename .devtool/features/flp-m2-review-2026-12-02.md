---
id: "flp-m2-review-2026-12-02"
status: "review"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T10:44:41.000Z"
modified: "2026-12-02T11:04:09.000Z"
completedAt: null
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
7. Optional: `$GODOT --path . --resolution 1280x720 res://demo/godooflip/tools/shader_check.tscn` and `slot_check.tscn` print their checks.

## Summary
- Cards: page shader, page slots, page sources, turning: all done (results on each card).
- Found by looking, fixed: scene property order (book shown at 64 × 40), a single slot render caught pages before their text laid out, now 3 frames.
- Tests: Core 564, engine 172, two windowed checks.
- Nothing from M2 is committed yet; M0 and M1 are on `godooflip-1.0` (pushed).
