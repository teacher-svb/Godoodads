# Project Godoodads: Godot Editor Tools

## Sub-project 5: godooflip

**Decisions by:** the board (Syndias)
**Status:** brief approved for M0 by the board on 2026-12-02. Milestones M0–M5 in §7, tracked in the epic `godooflip` with the labels `v1.0.0` and `m0` to `m5`.
**Reference material:** `pageflip.rar` at the repo root (untracked, from the board; deleted in M5): *Ultimate PageFlip for Godot*, a GDScript addon (`PageFlip2D`, `PageRigger`, `BookAPI`, one shader). Its readme says MIT, but the archive has no LICENSE file and no copyright holder, so godooflip copies **no code, shaders, images or sounds** from it. It is used only to understand the effect (§1).

---

### 1. Context

A book that turns its pages on screen makes reading panels, journals and menus feel physical. The reference addon shows the effect works without 3D. It draws a page as a 2D mesh, and a page turning around the vertical spine is projected flat, so it narrows to a line at 90° and lifts upward on screen:

- **Page content:** four off-screen render textures (`SubViewport`s) hold the left page, the right page, and the front and back of the turning page. Each holds an image or a scene.
- **Deformation:** the turning page is a 9 × 6 point `Polygon2D` grid. Each of its 6 rows is driven by a chain of 9 `Bone2D`s (54 bones). The spine bone turns from 0° to −180°, and the bones along the row add a lift-and-land bend. A point at distance d from the spine sits at x = d·cos θ, y = row + d·sin θ.
- **Corner curl:** a delay per row (`curl_lag`): the top corner leads and the bottom follows (or the other way round).
- **Front and back:** the fragment shader takes the triangle's winding from `dFdx(UV)`/`dFdy(UV)` to pick the front or back texture (the back mirrored). It also darkens the page with a gradient near the spine while the page is in the air.
- **Around it:** a page-stack edge that grows and shrinks, a squash on landing, rigid covers, and two sounds. The rig and about 60 animation tracks are generated each time the game runs.

What does not fit a game that already has its own UI:

- It owns the screen: it adds its own `Camera2D`, reads `ui_left`/`ui_right`/`ui_cancel` and mouse clicks itself, and closes by `queue_free()` or `change_scene_to_file`.
- It never sets `process_mode`, so it stops while the tree is paused, and reading panels often run on a paused tree.
- The left and right page textures use `UPDATE_ALWAYS` and redraw every frame. The two turning-face textures are switched off between turns.
- Pages are given as file paths (images or scenes), so a game's own text and data have to be pushed into page scenes afterwards.

---

### 2. Goal

Deliver a C# runtime addon with a `FlipBook` Control. A game places it in its own UI, gives it its pages as child nodes, and calls `Next()`, `Previous()` and `Close()`. The book turns curled pages with a front and back, has rigid covers that open and close, darkens the page near the spine during a turn, and plays optional sounds. It works while the tree is paused and never takes over the camera, the input or the scene.

---

### 3. Technical baseline

| Item | Decision |
|---|---|
| Engine | Godot 4.7 or later, .NET build |
| Language | C# |
| Addon | `addons/godooflip/`, namespace `Godoodads.Flip`, release tag `godooflip-v<version>` |
| Usage | **Runtime** (in game). It is the suite's first runtime addon; the editor plugin only registers the node type and icon |
| Node | `FlipBook : Control`, so it sits in containers and UI scenes |
| Deformation | One grid mesh with a `canvas_item` vertex shader driven by a progress value. No bones and no generated animations (§4.2) |
| Animation | One `Tween` per turn on the progress value, with pause mode Process |
| Testing | Core unit tests without the engine (bend math, turn queue, spread indexing), gdUnit4 for the engine side, demo scene for manual checks |

#### Layout

```
addons/godooflip/
  plugin.cfg, README.md, CHANGELOG.md
  Core/        Bend curve, page grid, spread indexing, turn queue
  Resources/   FlipBookStyle (sizes, curl, shadow, sounds), shaders
  Runtime/     FlipBook, page slots (SubViewports), page mesh, cover pieces
  Editor/      Plugin: node type and icon only
demo/godooflip/
tests/godooflip/
```

`Runtime/` is new to the suite: engine code that is not `#if TOOLS` and ships in the game build. CONVENTIONS.md gets a short note on it in M0.

---

### 4. Functional requirements

#### 4.1 Pages and content

- A book has a **front cover** (outside and inside), **content pages** 1..N, and a **back cover** (inside and outside).
- **Spreads:** spread 0 is the closed front cover. Spread 1 shows the inside front cover and page 1. Spread j shows pages 2j−2 (left) and 2j−1 (right). The last open spread has the inside back cover on the right: with an even N its left side is page N, and with an odd N it is a blank page (the back of page N). That gives ⌈N/2⌉ + 1 open spreads, followed by the closed back cover. Core owns this indexing and tests it.
- **Pages are child nodes** (decided at the M2 review, replacing an `IFlipBookPages` interface and a `FlipBookPageList` resource): the book's child Controls are content pages 1..N in tree order; other child nodes are not pages. A game that builds pages from its own data (formatted text, drawings) adds child Controls in code; a Control added at run time becomes the last page, and `RemovePage` takes one out without freeing it. `PageCount` and `GetPage(int)` read them.
- **Pages live the whole time:** at run time the book parks its pages under a hidden internal holder and moves a page into a page slot while it shows, so a page keeps its state between turns. Its node path changes at run time; hold references, not paths.
- **Editor view:** only the page selected in the Scene tree (or a node inside it) shows, at its place on the open book (odd pages right, even left); the others are hidden, as TabContainer hides its tabs.
- **Paper:** an optional paper texture drawn behind every page, so transparent page content sits on paper.
- **Four page slots:** `SubViewport`s for left page, right page, turning front and turning back, sized to the page. They redraw **only when their content changes**: for 3 frames after a change, then not at all (decided in M2: a single `UPDATE_ONCE` render caught a page just moved between slots before its text had laid out, and the turning page showed blank paper). A page can ask for a redraw (`FlipBook.RefreshPage(index)`) or declare itself live (`UPDATE_ALWAYS` while visible).
- **Thickness** (added in M3): each content sheet has a thickness set in the style. On screen, height is an upward shift (y − lift·z), so a stack shows as a band of paper edges under each half, and its top page sits higher by the stack's height. The left stack grows and the right one shrinks as the book is read; covers are not counted. The book reserves the full stack height at the top of its rect, so it never jumps. Core `PageStack` owns the counts. Covers get a board thickness and overhang with the covers work (§4.3).
- Page content gets no input in v1 (§9).

#### 4.2 The turning page

- A grid mesh (default 24 × 12 cells) in page UV space. The vertex shader moves each vertex. The page bends around the vertical spine, with a bend angle that grows evenly along the page from the spine: φ(s) = θ₀ + k·s, for s from 0 (spine) to W (outer edge). The page's points are then on a circular arc in the turning plane:

  - x(s) = (sin(θ₀ + k·s) − sin θ₀) / k, depth z(s) = (cos θ₀ − cos(θ₀ + k·s)) / k, with the straight-page limit x = s·cos θ₀, z = s·sin θ₀ when k → 0.
  - On screen, x stays x and depth becomes a lift: y_screen = y_row − lift·z(s) (lift ≈ 0.1–0.2, a style setting), which gives the "fake 3D" look of the reference.

- **Progress** p in [0, 1] drives θ₀ from 0 to π for a forward turn, and from π to 0 for a backward one. The bend k = ∓ peak·sin(π·p_row)/W rises and falls during the turn. Its sign makes the outer edge trail the spine in either direction (decided in M1): a backward turn is not a forward turn played in reverse, because then its edge would lead. `FlipBookStyle` sets the peak bend and timing; covers use peak 0.
- **Corner curl:** each row uses its own progress, p_row = clamp((p − delay·r)/(1 − delay)), with r running 0..1 from the leading corner, and the delay at most 0.9. The style sets Top First, Bottom First or Straight, and the delay. Straight ignores the delay, so every row turns with p.
- **Reference math:** `Core/PageBend` holds these formulas, written with sin(b)/b and (1 − cos b)/b for b = k·s, so there is no division by k and no jump at k = 0. The shader uses the same form, and the Core tests are the reference.
- **Front or back:** the vertex shader passes cos φ(s) to the fragment shader. A positive value shows the front-face texture and a negative one the back face, mirrored. M0 showed this is more reliable than the reference's winding test (§10.2).
- **Bounds:** the page mesh's canvas item gets a custom rect covering the whole book area, because Godot culls a canvas item by its mesh rectangle, not by where the vertex shader moves it (§10.1).
- **Fold order:** where a curled row folds over itself on screen, its outer part is nearer the viewer and must be drawn on top. Triangles in order of increasing u within a row give that; the order between rows with different delays is checked by eye in M2.
- **Spine shadow:** the fragment shader darkens a band near the spine, using a gradient set in the style, while the page is in the air (strongest at p = 0.5, none at rest).
- **Curl shading** (added at the start of M3): the turning page is lit by its bend. Its surface normal in the turning plane is (−sin φ, cos φ); with a light direction L tilted by an angle α from the viewer, brightness = 1 + strength·(|n·L| − cos α) on both faces, relative to a flat page, so a landed page matches the resting pages at any α (a page standing up darkens, one tilted towards the light brightens). Style: strength and light angle.
- **Cast shadow** (added at the start of M3): the turning page casts a soft shadow onto the resting pages. A second grid mesh, drawn between the resting pages and the turning page, runs the same bend but puts each point on the book at x + offset·z on its row (no lift), with an alpha that grows with z. It is clipped to the pages under the sheet (one half on a cover turn), and points past the fold where a row's shadow turns back on itself stay at the fold, so it never darkens twice. Style: shadow colour (its alpha is the strength) and offset.
- **Lifting off the stack:** the turning sheet starts on top of the stack it lies on and lands on top of the other one (§4.1 Thickness); its cast shadow falls on each stack at that stack's height.
- **Draw order:** the turning page is drawn above both resting pages. The pages under it already show the next spread's content during the turn.

#### 4.3 Covers

- Covers are **rigid** (k = 0) and slightly larger than the pages (style setting), with their own textures for the outside and the inside. A side without a texture is drawn in the style's cover colour.
- **Drawn from the style** (decided in M3): covers do not go through the page slots. Each is a cover-sized texture or colour rect: the page plus the overhang on its top, bottom and outer side (`CoverOverhang`), with a board thickness (`CoverThickness`) that shows as a band in `CoverEdgeColour`. A turning cover gets its cover textures (a 1×1 texture of the cover colour when it has none) at cover size.
- **Piles** (with §4.1 Thickness): an open half is its cover board (inside up), the sheets turned to it and the top page; with no sheets its board's inside face is what shows. A closed book stands on one half: back board, every sheet, front board outside up. Core `PageStack.Piles` owns this, and a turning sheet or cover lifts off one pile and lands on the other. The book's rect holds the open book plus room for the closed pile (Core `BookLayout`).
- **Closed:** only one cover shows, and the book is centred on it. **Opening** turns the front cover like a page and slides the book so the open spread is centred, in one tween. Closing is the reverse, to the front or the back.
- A spine strip (colour or texture, width set in the style) shows between the two sides when the book is open. Decided in M3: it joins the boards, which sit a spine-width apart with the strip at board height and its own edge band; the pages meet in the middle over it, so it shows in the overhang above and below them. It shows while both halves have a board (open, or a page turning). A turning cover hinges on its own edge of the spine, so its hinge crosses the strip during the turn (like the lift between piles).

#### 4.4 Control and input

- **API:** `Next()`, `Previous()`, `GoTo(int page, bool animated)`, `Open()`, `Close(bool toFront)`. Properties `CurrentSpread`, `IsTurning`, `IsOpen`.
- **Queued presses:** a call during a turn is queued and runs when the turn ends. A turn runs faster (hurried, style setting) while more turns wait behind it, and the last one lands at normal speed, so fast clicking never skips or breaks a page. Waiting calls that will do nothing do not count. The queue length is capped (default 3). Core owns the queue and tests it. A call resolves against the spread the book is on when its turn comes. A multi-step call (GoTo, or Close from inside the book) turns page by page, hurried until its last turn. An instant GoTo snaps once the current turn lands.
- **Next and Previous never close the book** (decided in M1, approved at the M1 review). Next on the closed front cover opens it, and Previous on the closed back cover opens it at the end. At the first and last open spreads they do nothing; only Close turns a cover shut.
- **Signals:** `TurnStarted(int fromSpread, int toSpread)`, `TurnFinished(int spread)`, `Opened`, `Closed(bool toFront)`, `CloseRequested`.
- **Input is off by default.** Optional settings name input actions for next, previous and close. With none set, the book reads no input at all. Close only emits `CloseRequested` and runs the close animation. It never frees the node or changes scene.
- **Pause:** `FlipBook` defaults to `ProcessMode` Always, and its tweens, page slots and audio players keep working while the tree is paused. A process mode the user picks, Inherit included, survives a save and reload (a hidden stored copy; Godot skips saving Inherit because it is the engine's default).

#### 4.5 Sounds

- Optional `AudioStream`s in the style: page turn, cover open, cover close. They are played on the book's own `AudioStreamPlayer` (bus set in the style). The addon ships no sound files; the demo uses sounds made for it, or none.

---

### 5. UI requirements

- The editor plugin registers `FlipBook` with an icon, so it appears in *Add Child Node*. Nothing else in the editor.
- `FlipBook` shows its closed front cover in the editor (or a placeholder rectangle), so its size can be laid out.
- All look settings sit in one `FlipBookStyle` resource, so several books can share one look.

---

### 6. Known pitfalls

1. **Pause:** a `Tween` created from a node uses that node's process mode: from a `Pausable` node it stops while the tree is paused (§10.4). Tweens are created from the `FlipBook` itself, which defaults to Always.
2. **`UPDATE_ONCE`:** the property still reads `UPDATE_ONCE` after the render, so it cannot tell whether a slot has rendered. To redraw, set it to `UPDATE_ONCE` again. The slot renders before the next `frame_post_draw` (§10.3), and the main view already shows the new content in that same frame (checked in M2, `slot_check.tscn`), so a turn can start in the frame its slots are set.
3. **Fonts and scaling:** page content renders at the `SubViewport`'s size, then the mesh scales it. Text is sharp only if the slot size matches the page's size on screen: at 1:1 it is pixel-identical to drawing it directly (§10.5). The slots follow the book's global scale.
4. A canvas item is culled by its mesh rectangle, not by where the vertex shader moves it: a page whose rectangle is off screen is not drawn at all (§10.1). The custom rect in §4.2 fixes it.
5. The winding test from `dFdx(UV)` picks the wrong face in a one-pixel band along the fold, where a triangle straddles it (§10.2). The face choice uses cos φ.
6. The reference archive's licence is unclear (no LICENSE file, no copyright holder). Copy nothing; write everything fresh and make new demo art.

---

### 7. Milestones

Each milestone ends with a board review. Cards use the epic `godooflip` with the labels `v1.0.0` and the milestone, for example `m1`.

| # | Milestone | Content |
|---|---|---|
| M0 | Foundations | §10 checks, addon skeleton (plugin, `FlipBook` node that draws a placeholder), `Runtime/` note in CONVENTIONS.md, `pageflip.rar` kept out of git |
| M1 | Core | Bend curve with its k → 0 limit, row delay, front/back sign, spread indexing, turn queue; all unit-tested |
| M2 | Turning page | Grid mesh, vertex and fragment shader, the four page slots with redraw-on-change, pages as child nodes, Next and Previous with the queue |
| M3 | Covers and polish | Rigid covers, open and close with centring, spine strip, spine shadow, sounds, optional input actions, pause behaviour |
| M4 | Demo | A journal in a paused-tree reading panel: text pages built in code, an image page, covers, Next, Back and Close buttons. **Board check on result quality** |
| M5 | Release | Acceptance pass, README with screenshots or GIF, CHANGELOG, version 1.0.0, delete `pageflip.rar` |

---

### 8. Acceptance criteria

Automated unless noted:

- **Bend math:** points on the curve are exactly W from the spine along the arc (within 0.1 %) for any θ₀ and k, and the k → 0 formula matches the limit without a jump.
- **Turn ends:** at p = 0 the page lies flat on the right, and at p = 1 it lies flat on the left, mirrored, within one pixel at 1080p.
- **Queue:** any sequence of Next, Previous and Close calls during turns ends on the right spread, with no turn skipped or doubled. The cap drops extra calls.
- **Spreads:** page index ↔ spread mapping is correct for N = 0, 1, 2 and odd and even N.
- **No wasted redraws:** with the book at rest, no page slot renders; after `RefreshPage`, only that slot renders, for 3 frames.
- **Pause:** with `GetTree().Paused = true`, Next completes a turn and its sound plays. (Engine test for the tween, manual check for the sound.)
- **No takeover:** with no input actions set, the book handles no input events, and Close leaves the node in the tree.
- **Look:** curl, front and back, shadow and covers look right in the demo. (Manual check.)

---

### 9. Out of scope for v1

- Input inside pages (interactive page scenes and the reference's input handover).
- Dragging a page corner with the mouse to turn it.
- A squash on landing. (The page-stack edge was out of scope here until M3; it is now §4.1 Thickness.)
- A real 3D book (`MeshInstance3D`).
- The reference's global `BookAPI`, its own camera, and changing scene on close.
- Editor tools beyond registering the node.

Note further ideas as idea cards in the epic `godooflip` with the labels `v2.0.0` and `idea`, or in the repo's `README.md` backlog.

---

### 10. Assumptions to verify in M0

Results from card `flp-m0-verify-engine` (2026-12-02): GDScript probes in a scratch project, run **windowed** with Godot 4.7 (Vulkan, PulseAudio), because the headless dummy renderer draws nothing. Page 400 × 560 on a 24 × 12 grid, the §4.2 shader, top-row delay 0.3, lift 0.15.

1. **True, with a fix.** A `MeshInstance2D` with an `ArrayMesh` grid and the §4.2 vertex shader follows the `progress` uniform each frame (224,000 page pixels at p = 0, 125,525 at p = 0.5). Culling is by the mesh's rectangle: with the node's rectangle off screen and the shader moving the page on screen, **0 pixels** are drawn. `RenderingServer.CanvasItemSetCustomRect` on the node's canvas item fixes it (224,000). A rectangle partly on screen is drawn normally.
2. **True; cos φ is the better test.** Comparing the cos φ choice with the winding test per pixel at p = 0.1 to 0.9 and bend 1.2 and 2.5 rad, they disagree on 0 to 703 pixels of 100,000 to 225,000. All the disagreeing pixels lie in a one-pixel line along the fold silhouette, where a triangle straddles the fold, so the winding test from `dFdx` is the one that is wrong there.
3. **True.** A `SubViewport` with `UPDATE_ONCE` and an animated (`TIME`) shader stayed unchanged for 10 frames while the tree was paused. Setting `UPDATE_ONCE` again re-rendered it within one `frame_post_draw`, also while paused. The property still reads `UPDATE_ONCE` after rendering (§6.2).
4. **True.** While paused, a tween created from an Always node finished (1.00 after 0.5 s), and one from a Pausable node did not move (0.00). An Always `AudioStreamPlayer` played (position 0.49 s after 0.5 s). A Pausable player started *after* the pause also played; the book uses Always anyway.
5. **True.** A BBCode `RichTextLabel` page drawn through a 400 × 200 `SubViewport` at 1:1 is pixel-identical to the same page drawn directly (0 of 80,000 pixels differ).
