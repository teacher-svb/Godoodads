---
id: "flp-m2-page-shader-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T10:44:41.000Z"
modified: "2026-12-02T10:48:10.000Z"
completedAt: "2026-12-02T10:48:10.000Z"
labels: ["v1.0.0", "m2", "runtime", "core"]
order: "b1"
---
# FLP M2: Page mesh and shader

The turning page on screen (brief §4.2): a grid mesh (Core builds its UVs and triangle order, increasing u within a row for the fold order), a canvas_item shader that copies `PageBend` exactly (progress, direction, peak bend, row delay, curl, lift), front and back textures chosen by cos φ with the back mirrored, and a custom canvas rect so the page is never culled.

## Done when
- Core grid tests: vertex count, UVs, every cell's two triangles, triangle order by row then increasing u.
- A windowed check scene (`demo/godooflip/tools/shader_check.tscn`) renders the shader page and compares it with `PageBend.Project` at many points and progress values, both directions: page pixels where Core puts the page, and the face Core expects.
- Turning page is drawn when its node rect is off screen (custom rect).
- Shader and Core share the uniform names and defaults of `TurnShape`.

## Result (2026-12-02, not committed)
- `Core/PageGrid.cs`: UVs row by row from the spine, two triangles per cell, ordered by row then increasing u (outer part of a fold drawn last). 5 Core tests: layout, same winding and exact tiling, order, refused empty grid.
- `Resources/flip_page.gdshader`: the vertex step is `PageBend.Project` line for line (row progress, pose, point with sin(b)/b and (1 − cos b)/b); the fragment step picks front or back (mirrored) by cos φ.
- `Runtime/TurningPage.cs` (`MeshInstance2D`): builds the grid mesh, forwards page size, progress, direction, shape and face textures to the shader, and sets a custom canvas rect (both pages plus a page of margin) so it is never culled.
- Windowed check `demo/godooflip/tools/shader_check.tscn` (command in CLAUDE.md): 6 × 1,100 points (both directions × 3 curl modes × p = 0..1) render where Core puts them, with the face Core expects; culling check with the node rect off screen draws the page. All pass.
  - First run reported up to 30 "not drawn" points: all at |cos φ| ≤ 0.23, where the page is an edge-on sliver 1–2 px wide and the rounded Core position lands beside it. The check now accepts page pixels within 2 px for drawing (face check stays exact).
  - 6–34 points per run are covered by the outer part of a fold, which is the intended order (§4.2); judged by eye, a textured render at p = 0.25, 0.5, 0.75 looks right (back text reads left to right on the left).
- 2 engine tests: the mesh is the Core grid; every setting reaches a uniform the shader declares.
- Gates: Core 564, engine 159 pass, build 0 warnings.
- Not verified: the look of the fold order between rows (M2 review in the test bench).
