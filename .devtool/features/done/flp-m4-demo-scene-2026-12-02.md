---
id: "flp-m4-demo-scene-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:19:48.000Z"
modified: "2026-12-02T13:40:20.000Z"
completedAt: "2026-12-02T13:40:20.000Z"
labels: ["v1.0.0", "m4", "demo"]
order: "e2"
---
# FLP M4: Demo scene: a spinning cube and a reading panel

Brief §7 M4. `demo/godooflip/journal_demo.tscn`: the game is a spinning cube (Node3D with camera and light, process mode Pausable, so pausing is obvious). A *Journal* button and the J key open a reading panel (CanvasLayer, process mode Always): a dimmed backdrop, the `FlipBook`, Back / Next / Close buttons. Opening pauses the tree and opens the book; Close (button, Escape through `CloseAction`, or `CloseRequested`) closes the book to the front, and on `Closed` the panel hides and the tree unpauses. The book never frees itself or changes scene (§4.4).

## Acceptance
- The cube stops while the journal is open and turns again after it closes (manual, plus a headless smoke test that the scene loads and opens/closes).

## Result
- `demo/godooflip/journal_demo.tscn` + `JournalDemo.cs`: root process mode Always; `World` (Pausable) with camera, sun, environment and an orange cube spinning by `SpinningCube.cs`; `Hud` with a *Journal* button (and J); `Reader` CanvasLayer (layer 10, Always, hidden) with a dimmed backdrop, the `FlipBook` (980 × 640, starts closed, arrows / Escape as its actions) and Back / Next / Add entry / Close buttons (no keyboard focus, so the arrows reach the book).
- Flow: `OpenJournal` shows the panel, pauses the tree and opens the book; `CloseJournal` (or Escape through the book's close action) closes it to the front; the book's `Closed` signal hides the panel and unpauses. A Close while already closed just hides.
- Engine test `JournalDemoTests`: opening pauses and turns, an added entry becomes the last page while open, closing keeps the panel until the book has closed, then unpauses; the book is never freed. Headless run clean.
- Screenshots: the cube; the cover opening over the paused game; the open journal.

- Board approved M4 on 2026-12-02.
