---
id: "flp-m0-verify-engine-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T09:30:00.000Z"
modified: "2026-12-02T10:09:27.000Z"
completedAt: "2026-12-02T10:09:27.000Z"
labels: ["v1.0.0", "m0", "runtime", "spike"]
order: "a1"
---
# FLP M0: Verify engine assumptions

Check brief §10.1–§10.5 headless with Godot 4.7 and record each as true or false with numbers in §10. Change §4 or §6 where a result requires it.

## Done when
- §10.1 vertex-shader grid moves per frame; culling at the edges checked, with the fix if needed.
- §10.2 cos φ face choice compared with the winding test along a full curled turn.
- §10.3 `UPDATE_ONCE` renders once per change, also while paused, and stays idle at rest.
- §10.4 Tween and AudioStreamPlayer behaviour under `Paused = true`.
- §10.5 BBCode page in a SubViewport renders sharp at 1:1.
- Spike code kept out of the addon (scratch scene or test only).

## Result (2026-12-02)
GDScript probes in a scratch Godot project outside the repo, run windowed (Vulkan, PulseAudio) because headless rendering draws nothing. All five hold; details and numbers in brief §10.
- §10.1 the vertex-shader grid follows `progress` per frame. Culling is by the mesh rectangle: off screen, 0 pixels drawn; `CanvasItemSetCustomRect` fixes it. Brief §4.2 now requires the custom rect.
- §10.2 cos φ and the winding test disagree only in a one-pixel line along the fold (≤ 703 px of 100k–225k), where the winding test is wrong. cos φ stays.
- §10.3 `UPDATE_ONCE` idle for 10 frames while paused, re-renders within one `frame_post_draw` when set again. The property keeps reading ONCE (§6.2).
- §10.4 tween from an Always node runs while paused, from a Pausable node it does not; Always audio plays.
- §10.5 BBCode page through a SubViewport at 1:1 is pixel-identical to drawing it directly.
- Brief changes: §4.2 (bounds, fold order), §6.1–§6.5, §10.
- Not verified: the draw order between rows at a fold, and whether a turn started in the same frame as `UPDATE_ONCE` shows the new content. Both are M2 checks.
