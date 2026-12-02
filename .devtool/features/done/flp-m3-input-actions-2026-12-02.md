---
id: "flp-m3-input-actions-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T11:33:59.000Z"
modified: "2026-12-02T11:38:26.000Z"
completedAt: "2026-12-02T11:38:26.000Z"
labels: ["v1.0.0", "m3", "runtime"]
order: "c1"
---
# FLP M3: Optional input actions

Brief §4.4: input is off by default. `FlipBook` gets three exported `StringName`s, `NextAction`, `PreviousAction` and `CloseAction`. With none set, the book handles no input at all (unhandled input processing off). With one set, a press of that action (not an echo) while the book is visible in the tree calls `Next()`, `Previous()` or emits `CloseRequested` and runs `Close()`, and marks the event handled. It works while the tree is paused (the book processes Always).

Adds the `CloseRequested` signal. Close never frees the node or changes scene.

Files: `Runtime/FlipBook.cs`, `tests/godooflip/`. Test bench: set the three actions to `ui_right`, `ui_left`, `ui_cancel`.

## Acceptance
- §8 No takeover: no actions set → no input events handled, and Close leaves the node in the tree (engine test).
- With actions set, a parsed action press turns the book, also with the tree paused; echoes and presses on a hidden book do nothing (engine test).

## Result
- `FlipBook`: exported `NextAction`, `PreviousAction`, `CloseAction` (`StringName`, group *Input*) and the `CloseRequested` signal. Unhandled input processing is on only while at least one action is set, and never in the editor (Godot turns it on before `_Ready` because `_UnhandledInput` is overridden, so `_Ready` sets it again). A press (not an echo) on a book visible in the tree calls `Next()` / `Previous()`, or emits `CloseRequested` and runs `Close(toFront: true)`, and marks the event handled. An action missing from the InputMap is ignored.
- Test bench: `ui_right` / `ui_left` / `ui_cancel`; its buttons have focus mode None, otherwise a focused button takes the arrow keys for focus navigation before the book sees them.
- `FlipBookInputTests` (5 engine tests): no actions → no input processing and a key does nothing; actions turn the book with the tree paused; echoes and a hidden book do nothing; close emits `CloseRequested`, lands on spread 0 and leaves the node in the tree; clearing the actions turns input off. godooflip engine tests 29/29.
- Not verified by hand: the keys in the windowed test bench (M3 review).
