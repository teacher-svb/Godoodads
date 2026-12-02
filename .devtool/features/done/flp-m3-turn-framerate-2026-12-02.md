---
id: "flp-m3-turn-framerate-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T11:58:08.000Z"
modified: "2026-12-02T12:35:10.000Z"
completedAt: "2026-12-02T12:26:13.667Z"
labels: ["v1.0.0", "m3", "core", "runtime"]
order: "Zs"
---
# FLP M3: Stepped turn framerate for pixel games

Board request: a framerate for the turn, so the book suits low-res pixel games (with a low mesh resolution, which `GridColumns` / `GridRows` already set).

`FlipBookStyle.TurnFramesPerSecond`: 0 (default) moves the page every frame, as now. Above 0 the turn's progress advances in steps at that rate, like hand-made animation; the turn takes as long as before, and its last step is the landed page. The easing (sine in-out) is applied to the stepped time.

Files: new `Core/TurnTiming.cs` (stepped, eased progress, unit-tested), `Runtime/FlipBook.cs` (tween a linear time and set the progress from Core), `Resources/FlipBookStyle.cs`.

## Acceptance
- Core: at 0 fps the progress is the plain sine in-out of t; at N fps it takes round(duration·N) distinct values, starts at 0, ends at 1, never decreases (unit tests).
- Engine: a turn at a low rate shows only stepped progress values and still lands (engine test).
- Looks right in the test bench (manual).

## Result
- Mesh resolution needed nothing new: `GridColumns` / `GridRows` (2–64, default 24 × 12) were already in the style and used on every rebuild; the board meant those.
- Core `TurnTiming.Progress(t, duration, fps)`: sine in-out (same curve as Godot's Sine InOut tween) of the time, stepped into round(duration·fps) steps (at least 1) when fps > 0; `Steps` and `Ease` public. 11 unit tests (`FlipTurnTimingTests`): smooth at 0 fps, step counts incl. hurried and very short turns, 0 → 1, never decreasing, steps + 1 distinct values, clamping.
- `FlipBookStyle.TurnFramesPerSecond` (0–60, default 0). `FlipBook` tweens a linear time and sets the progress from Core, so hurried turns get fewer steps of the same rate.
- Engine test: at 4 fps over 0.5 s the page only shows 0, 0.5 and 1 and lands (fails with a smooth tween).
- Test bench: *Pixel look* toggle (12 fps, 6 × 3 grid).
- Core 626, engine 189, `shader_check` pass; headless test bench clean.
- **Manual check:** toggle *Pixel look* in the test bench.

## Review (stern-reviewer) and fixes
- **Minor, fixed:** each step held the pose at its start, so a stepped turn began with a dead 1/fps pause at rest and showed the landed pose only on the tween's last call; a 1-step hurried turn (0.28 s at 4 fps) never left the book. Steps now hold the pose at their end (`Ceiling`, with a 1e-4 bias against float noise at boundaries): the page moves on the first frame and the last step is the landed page. New unit test; 12 timing tests.
- Board checked it in the test bench and approved it on 2026-12-02.
