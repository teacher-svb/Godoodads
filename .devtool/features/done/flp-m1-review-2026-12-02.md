---
id: "flp-m1-review-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T10:23:00.000Z"
modified: "2026-12-02T10:39:05.929Z"
completedAt: "2026-12-02T10:39:05.929Z"
labels: ["v1.0.0", "m1", "review"]
order: "Zx"
---
# FLP M1: Milestone review

Demo for the board. The board moves this card to *Done* when approved. Do not start M2 before that.

## Review checklist for the board
1. Open `demo/godooflip/bend_preview.tscn` and press F6 (focus Godot first so it loads the new build). The wireframe is the Core math the M2 shader will copy: green where the front faces you, blue where the back does.
   - Drag **Progress** or tick **Play**: the page lifts from the right, narrows, shows its back after the middle and lands flat on the left.
   - **Backward**: it starts on the left and lands on the right, with the edge still trailing.
   - Try **Top first / Bottom first / Straight**, **Bend**, **Delay** and **Lift**, and say whether the defaults (1.2, 0.3, 0.15) look right.
2. Confirm or change the rule in brief §4.4: **Next and Previous never close the book**; only Close does.
3. Results on the three M1 cards in `done/`.

## Summary
- Core: `PageBend` (curve, turn profile, row delay, projection), `Spreads`, `TurnQueue`. 40 new Core tests; all 559 pass, build 0 warnings.
- One bug found by the tests and fixed (Straight curl landed early).
- Nothing is committed yet (M0 and M1 on `main`'s working tree).
- Next, after approval: M2 (grid mesh and shader, the four page slots, page sources, Next/Previous in the runtime).

## Independent review (stern-reviewer, 2026-12-02): changes requested, all fixed
1. **Major:** `pageflip.rar` was not git-ignored, so `git add -A` would have committed it (and the mirror would publish it). Added to `.gitignore` by name.
2. **Minor:** `Hurried` counted waiting calls that do nothing, and the brief said "queued turns run faster" while the code meant "more turns follow". The rule is now "hurried while more real turns follow" in code and brief §4.4; no-op calls are skipped. New test `Calls_that_will_do_nothing_do_not_hurry_the_last_real_turn`.
3. **Flagged below the bar, confirmed real:** a FlipBook set to Process Mode **Inherit** came back as Always after save and reload (Godot skips Inherit as the engine default; the constructor then set Always). Probe: Godot takes a getter-backed export's default as 0. Fix: hidden `StoredProcessMode` = mode + 1, always saved, read live. New engine test: all five modes survive a round trip.
- Gates after fixes: Core 560 pass, engine 157 pass, build 0 warnings, test bench loads clean.
- Unrelated: `PerformanceTests.Large_min_distance_with_a_large_amount_stays_bounded(1)` (godooscatter) failed once at 4 s while the engine build ran in parallel, then passed 3 runs in a row: timing noise, not this change.
- Note for M0 card: the skeleton result said ProcessMode Always "is not written into scenes"; that was wrong in the other direction too (Always is written as a non-default). Corrected by the fix above.
## Board decision (2026-12-02)
M1 approved, with the review fixes. The defaults (bend 1.2, delay 0.3, lift 0.15) and the rule that Next and Previous never close the book stand. M2 may start.
