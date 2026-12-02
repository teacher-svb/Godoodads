---
id: "flp-m0-skeleton-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T09:30:00.000Z"
modified: "2026-12-02T10:21:06.810Z"
completedAt: "2026-12-02T10:21:06.810Z"
labels: ["v1.0.0", "m0", "runtime", "infra"]
order: "Zz"
---
# FLP M0: Addon skeleton

Create `addons/godooflip/` with the layout in brief §3.

## Done when
- `plugin.cfg` (name `godooflip`, version `0.1.0`), `README.md` and `CHANGELOG.md` stubs, and `Core/`, `Resources/`, `Runtime/`, `Editor/` folders.
- `FlipBook : Control` (`[GlobalClass]`, `ProcessMode` Always by default) draws a placeholder rectangle; an empty `FlipBookStyle` resource.
- The editor plugin registers the node with an icon, nothing else.
- CONVENTIONS.md gets a short note on `Runtime/` (non-`#if TOOLS` engine code that ships in games).
- `tests/godooflip/` and the Core test project pick up the new folders; `tools/package_addon.sh godooflip 0.1.0` builds a zip.
- `pageflip.rar` stays untracked and out of the build.
- Root README lists godooflip as in development; CLAUDE.md names sub-project 5.
- Build clean, all tests pass, the editor loads headless without errors.
- Manual: add a FlipBook through *Add Child Node*; rebuild, focus Godot, it still works.

## Result (2026-12-02, not committed yet)
- `addons/godooflip/` 0.1.0: `plugin.cfg`, README and CHANGELOG stubs, `Core/` (empty, `.gitkeep`), `Resources/FlipBookStyle.cs` (empty `[GlobalClass]` resource), `Runtime/FlipBook.cs`, `Editor/GodooflipPlugin.cs` (empty), `Editor/flip_book.svg` (own icon).
- `FlipBook : Control`, `[Tool]`, `[GlobalClass]` with the icon; `ProcessMode` Always set in the constructor, so it is the class default and not written into scenes. It draws a paper rectangle with a spine line as placeholder.
- The plugin adds nothing: global classes appear in *Add Child Node* by themselves.
- Enabled in `project.godot`. CONVENTIONS.md: `Runtime/` folder and its namespace. Root README row, CLAUDE.md sub-project 5.
- Engine tests `tests/godooflip/FlipBookTests.cs`: a new book has ProcessMode Always; style and process mode survive a scene save and reload (2 pass).
- Gates: build 0 warnings, Core 519 pass, engine 156 pass, headless editor load clean (only the existing missing `godot_mcp` warning).
- **Not done:** `tools/package_addon.sh godooflip 0.1.0` reads from HEAD, so it can only run after a commit.
- Found: every headless editor or engine-test run rewrites `Godoodads.csproj` from `Godot.NET.Sdk/4.7.2` to `4.7.0` and leaves `Godoodads.csproj.old` (4.7.0 binary vs the SDK bumped in 4918c1a). Restored each time; backlog card `repo-sdk-version-rewrite-2026-12-02`.

## Manual check
1. Focus Godot so it reloads the assembly, and confirm **godooflip** is enabled in *Project Settings → Plugins*.
2. *Add Child Node*: search **FlipBook**; it shows with the book icon. Added under a Control, it draws a paper rectangle with a spine line and resizes with its rect.
3. The Inspector shows *Process → Mode: Always* and a **Style** slot that offers *New FlipBookStyle*.
4. Rebuild, focus Godot: the node still draws and the plugin can be toggled off and on.
5. Test bench: open `demo/godooflip/test_bench.tscn` (a dark background with an 800 × 560 FlipBook centred in a CenterContainer) and run it with *Run Current Scene* (F6): the placeholder book shows centred and stays centred when the window is resized. Later milestones add their checks to this scene.