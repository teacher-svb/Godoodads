---
id: "flp-m2-page-sources-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T10:44:41.000Z"
modified: "2026-12-02T10:56:28.000Z"
completedAt: "2026-12-02T10:56:28.000Z"
labels: ["v1.0.0", "m2", "runtime", "resources"]
order: "b3"
---
# FLP M2: Page sources

`IFlipBookPages` (page count, `Control CreatePage(int index)`) and the built-in `FlipBookPageList` resource (a list of `Texture2D` or `PackedScene`) (brief §4.1). Covers come from the style's textures.

## Done when
- A page list with textures and scenes fills the slots for every spread and sheet (`Spreads`).
- Pages are created on demand and freed when they leave the slots.
- Engine tests for the list and for a code-built source.

## Result (2026-12-02, not committed)
- `Runtime/IFlipBookPages.cs`: `PageCount`, `Control CreatePage(int page)` (null = paper only). The book owns and frees what it returns.
- `Resources/FlipBookPageList.cs` (`[GlobalClass]`, implements the interface): `Texture2D` entries become a `TextureRect` keeping aspect, `PackedScene` entries are instantiated (a non-Control root is reported with `PushError` and gives an empty page), null is paper only.
- `Runtime/PageCache.cs`: makes a face's Control on first use (content from the source, covers from the style), returns the same one while it shows, `Keep(faces)` frees the rest, `Reset` on a new source or style. `OnPaper(face)`: content pages and blanks get paper, covers do not.
- `FlipBookStyle`: four cover textures and `CoverColour` for a side without a texture (brief §4.3 updated).
- 3 engine tests: page list (texture, scene, empty, out of range); every face of every spread and sheet of a 5-page book from a code-built source; made once while showing, freed on `Keep` and `Reset`.
- Not tested: the error path for a scene with a non-Control root (gdUnit may treat `PushError` as a failure); checked by reading.
- Gates: engine 166 pass, build 0 warnings.
