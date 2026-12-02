---
id: "flp-m3-spine-shadow-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T11:33:59.000Z"
modified: "2026-12-02T12:35:10.000Z"
completedAt: "2026-12-02T12:26:09.651Z"
labels: ["v1.0.0", "m3", "runtime", "resources"]
order: "Zv"
---
# FLP M3: Spine shadow

Brief §4.2: the fragment shader darkens a band near the spine on the turning page while it is in the air: strongest at p = 0.5, none at rest. The style sets it as a `Gradient` from the spine (0) to the band edge (1) and a band width as a share of the page width. Rigid covers get it too.

Files: `Resources/flip_page.gdshader`, `Resources/FlipBookStyle.cs`, `Runtime/TurningPage.cs`.

## Acceptance
- No darkening at p = 0 and p = 1; strongest at mid-turn (windowed shader check, `shader_check.tscn`).
- Looks right in the test bench (manual check).

## Result
- `flip_page.gdshader`: a band along the spine edge (UV.x = 0 on both faces) mixes towards the gradient's colour by its alpha × sin(π·p_row), so it is strongest mid-turn and gone at rest. Off by default in the shader (`spine_shadow_width = 0`).
- `FlipBookStyle` group *Shading*: `SpineShadow` (Gradient, default black α 0.45 → 0) and `SpineShadowWidth` (0.2 of the page width). `TurningPage.SetShading` turns it off for a null gradient or zero width; `FlipBook` sets it at the start of every turn (with the shape), so style edits apply on the next turn. Rigid covers get it too.
- Windowed `shader_check.tscn` (white faces, straight curl): no darkening at p = 0 and p = 1; at p = 0.5 every sampled pixel is 1 − the gradient's alpha (within 0.06). All checks pass, the M2 geometry checks too.
- **Manual check:** look in the test bench.
- Board checked it in the test bench and approved it on 2026-12-02.
