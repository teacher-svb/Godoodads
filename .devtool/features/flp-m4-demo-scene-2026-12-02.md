---
id: "flp-m4-demo-scene-2026-12-02"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:19:48.000Z"
modified: "2026-12-02T13:19:48.000Z"
completedAt: null
labels: ["v1.0.0", "m4", "demo"]
order: "e2"
---
# FLP M4: Demo scene: a spinning cube and a reading panel

Brief §7 M4. `demo/godooflip/journal_demo.tscn`: the game is a spinning cube (Node3D with camera and light, process mode Pausable, so pausing is obvious). A *Journal* button and the J key open a reading panel (CanvasLayer, process mode Always): a dimmed backdrop, the `FlipBook`, Back / Next / Close buttons. Opening pauses the tree and opens the book; Close (button, Escape through `CloseAction`, or `CloseRequested`) closes the book to the front, and on `Closed` the panel hides and the tree unpauses. The book never frees itself or changes scene (§4.4).

## Acceptance
- The cube stops while the journal is open and turns again after it closes (manual, plus a headless smoke test that the scene loads and opens/closes).
