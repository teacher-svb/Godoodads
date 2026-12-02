---
id: "flp-m3-cast-shadow-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T11:33:59.000Z"
modified: "2026-12-02T12:35:10.000Z"
completedAt: "2026-12-02T12:26:12.045Z"
labels: ["v1.0.0", "m3", "runtime", "resources"]
order: "Zt"
---
# FLP M3: Shadow on the pages below

Board request (not in the brief before M3; brief §4.2 updated): the turning page casts a soft shadow onto the resting pages. A second grid mesh drawn between the resting pages and the turning page runs the same bend (shared shader include) but projects each point onto the book: x + offset·z, at its row (no lift). Its alpha grows with the height z and fades towards the outer edge; it is clipped to the book. Style: `CastShadowColour` (alpha = strength) and `CastShadowOffset`. Rigid covers cast one too.

Files: new `Resources/flip_shadow.gdshader`, `Resources/flip_bend.gdshaderinc` (bend shared with `flip_page.gdshader`), `Runtime/TurningPage.cs` or a `PageShadow` node, `Runtime/FlipBook.cs`.

## Acceptance
- No shadow at rest; the shadow follows the page through a turn and stays inside the book (windowed check).
- Looks right in the test bench (manual check).

## Result
- The bend moved into `Resources/flip_bend.gdshaderinc` (uniforms and `bend(uv, out phi, out r)`), included by `flip_page.gdshader` and the new `flip_shadow.gdshader`, so the page and its shadow cannot drift apart.
- `flip_shadow.gdshader`: each point drops onto the book at (x + offset·z, its row), with alpha = colour alpha × clamp(z / (0.25 W)) and soft edges at the top, bottom and outer edge; fragments outside the book (|x| > W, y outside the page) are discarded. Off by default (alpha 0).
- `TurningPage`: an internal `Shadow` MeshInstance2D sharing the grid mesh, `ShowBehindParent`, so it draws under the turning page but above the resting pages; same custom cull rect; shared uniforms go to both materials. `SetCastShadow(colour, offset)` hides it at alpha 0.
- `FlipBookStyle`: `CastShadowColour` (black, α 0.3), `CastShadowOffset` (0.3). Set per turn with the shading.
- Windowed `shader_check.tscn` on a white book over grey: none at p = 0 and 1; mid-turn (offset 0.8 in the check) 16/16 points Core predicts beside the page are in shadow, and no background pixel changes. At offset 0.3 most of the shadow lies under the page; what shows is a band beside the curl.
- Tests: Core 615, engine 187, `shader_check` and `slot_check` all pass. Screenshots of the test bench mid-turn look right (spine shadow, cast band, no jump on landing).
- **Manual check:** look in the test bench; tune `CastShadowOffset` / colour by eye.

## Review (stern-reviewer) and fixes
- **Major, fixed:** the shadow was clipped to the whole open book, so on cover turns (only one half has a page under the sheet) it fell on the game's background beside the book. `TurningPage.SetShadowExtent(left, right)` (`book_extent` uniform) now clips to the pages under the sheet; `FlipBook.ShowTurn` sets it from `Spreads.Under` (0 on a side with no page).
- **Minor, fixed:** along a row, x + offset·z turns back once the angle passes atan(offset) + π/2, so in backward turns the shadow mesh folded over itself and darkened up to three times (measured: darkest pixel 0.13 for one layer at 0.50). A fragment discard left slivers at the fold, so the vertex shader now keeps every point past its row's fold at the fold point: the folded-back part has no area. Canvas items have no max blend.
- `shader_check` adds: never darker than one layer through whole forward and backward turns (darkest 0.50 both ways), and nothing darkened right of the spine for a back cover closing. All checks pass; the checks now also clamp to the window's real size (it opened at 473 px high).
- Board checked it in the test bench and approved it on 2026-12-02.
