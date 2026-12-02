---
id: "flp-m5-acceptance-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:41:07.000Z"
modified: "2026-12-02T13:46:04.000Z"
completedAt: "2026-12-02T13:46:04.000Z"
labels: ["v1.0.0", "m5", "acceptance"]
order: "f1"
---
# FLP M5: Acceptance pass

Brief §8, criterion by criterion, each tied to the test or check that proves it; gaps get a test. Then the release dry run: `tools/package_addon.sh godooflip 1.0.0` and `tools/smoke_test_addon.sh` on the zip (clean C# project, headless editor load), after the version card.

## Result: brief §8, criterion by criterion
| Criterion | Proven by |
|---|---|
| Bend math (arc length within 0.1 %, k → 0 without a jump) | Core `FlipBendTests`: `The_page_keeps_its_width_along_the_curve`, `Point_matches_the_closed_formula_for_a_clear_bend`, `A_vanishing_bend_gives_the_straight_page_without_a_jump`; shader vs Core in `shader_check` |
| Turn ends flat, mirrored, within a pixel at 1080p | Core `A_turn_starts_and_ends_flat_within_a_pixel`, `At_rest_the_front_shows_before_a_forward_turn_and_the_back_after_it`; `shader_check` stacks and hinge checks |
| Queue: no skipped or doubled turns, cap drops extras | Core `FlipTurnQueueTests`; engine `A_next_during_a_turn_waits_and_lands` |
| Spreads for N = 0, 1, 2, odd, even | Core `FlipSpreadTests`, `FlipPageStackTests` |
| No wasted redraws | **New** engine test `At_rest_no_slot_renders_and_a_refresh_renders_only_its_page`; `PageSlotTests`; `slot_check` |
| Pause: Next completes and its sound plays | Engine `Turns_run_while_the_tree_is_paused`, `With_the_tree_paused_the_book_opens_slides_and_plays_its_sound`; heard by the board at the M3 review |
| No takeover: no input without actions; Close leaves the node | Engine `FlipBookInputTests`, `JournalDemoTests` |
| Look | Board approved at the M3 and M4 reviews |

- Release dry run: the packaging script needs `zip`, not installed here (the workflow runner has it); with a scratchpad stand-in (Python `zipfile`) `tools/package_addon.sh godooflip 1.0.0` builds the zip. `tools/smoke_test_addon.sh` on it **failed** first: `editor_tools_common/Editor/GridMapBoxGizmoPlugin.cs` needs the WFC solver the script drops (card gdd-package-wfc-dependents). After that fix: `== godooflip loaded cleanly`.
- `pageflip.rar`: not in the project folder; `.gitignore` keeps it out.
- Core 645, engine 202 pass.
