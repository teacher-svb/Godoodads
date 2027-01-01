# Conventions

These rules apply to every addon in the Godot Editor Tools suite.

## Engine and language

- The repo builds with Godot **4.8 .NET**, C# targeting `net10.0`. One Godot project (`Godoodads.csproj`) serves as the demo and test project for all addons.
- The addons support Godot **4.7+**, where projects target `net8.0`: use no API or default language feature that is new in 4.8, .NET 10 or C# 13+. The release workflow smoke-tests every zip on both versions.
- Wrap editor-only code (anything that touches `EditorPlugin`, `EditorInterface` or editor controls) in `#if TOOLS`.
- Godot classes are `partial`. Classes that run inside the editor carry `[Tool]`. A script that is referenced by path (`plugin.cfg`, `.tres`) has a file name that matches its class name.
- A node script's constructor runs when the script is attached, which can be after a scene has set the node's native properties. Do not set user-facing native properties there (override `_GetMinimumSize` instead of setting Custom Minimum Size). In hand-written `.tscn` files, put `script = ...` first under the node header, as the editor does.

### Surviving assembly reloads

The editor reloads the C# assembly after every rebuild. Afterwards Godot recreates script instances with their **parameterless constructor**, and it restores only fields of Variant-compatible types and signal connections whose delegate target is a GodotObject. So in editor code:

- Give every `[Tool]` GodotObject class a parameterless constructor.
- Do not keep editor state in plain C# classes. Make them `[Tool]` GodotObjects (for example `RefCounted`), and use Godot collections (`Godot.Collections.Dictionary/Array`) instead of `List`/`Dictionary` for state that must survive.
- Use `[Signal]` instead of C# `event`s on Godot classes.
- When connecting to editor-owned objects (built-in menus, editor singletons), use method-name Callables: `obj.Connect(signal, new Callable(this, MethodName.X))`.
- No lambdas in signal connections or `Callable.From` that outlive a reload: compiler-generated lambda names change between builds. Use named methods. For per-item actions, store the data in fields of a small `[Tool]` control and override a virtual such as `_Pressed` (see `ToolRowButton`).
- Clear references to other GodotObjects when an editor helper is removed. It may stay alive until garbage collection, and the next reload serializes it.

## Addon layout

```
addons/<addon>/
  plugin.cfg
  README.md, CHANGELOG.md
  Core/        Pure logic. No engine objects: only GodotSharp value types (Vector3, Basis, Quaternion, ...)
               and plain C#. Unit tested without the engine.
  Resources/   Engine-side data types (settings Resources, presets). Not editor-only.
  Adapters/    Engine glue between Core and Godot objects (Mesh -> SurfaceData, MultiMesh writer). Not editor-only.
  Editor/      EditorPlugin, dialogs, menu integration. Everything inside #if TOOLS.
  Runtime/     Only in runtime addons (godooflip, godooclip, godooscribe): nodes that ship in the game build and run in play mode.
               Not inside #if TOOLS. They must not depend on Editor/ or editor_tools_common/Editor.
addons/editor_tools_common/
  Editor/      Shared editor UI: ToolDialog, SpatialMenuHook, NodePickerRow, Notify, UndoHelpers.
  Wfc/         The WFC solver shared by godoowave and godoodungeon, with the same Core/,
               Resources/, Adapters/ and Editor/ split as an addon. Wfc/Editor holds the tile set
               preview and its inspector plugin, and the bounds gizmo.
               This folder is a code library, not a plugin, and has no plugin.cfg.
```

Moving a script that saved resources reference breaks files that name it by path only, which is every file `ResourceSaver.Save` writes outside the editor. Keep an empty `[Tool]` subclass at the old path, in a `.Legacy` namespace with a new `.uid` and without `[GlobalClass]`. Remove these classes once no user project needs them: godoowave 1.4.3 and godooscatter 1.3.2 removed the ones from the 1.3.3 move and the renames. A zip only ships `addons/<addon>/` and `addons/editor_tools_common/`, so a kept old folder must be added to `tools/package_addon.sh`.

Namespaces: `Godoodads.Common` for shared code, `Godoodads.Common.Wfc` (with `.Core`, `.Adapters` and `.Editor`) for the shared WFC solver, `Godoodads.<Addon>` for resources, `Godoodads.<Addon>.Core` for pure logic, `Godoodads.<Addon>.Adapters` for engine glue, and `Godoodads.<Addon>.Editor` for editor code. Runtime nodes use `Godoodads.<Addon>`, so game code needs one `using`.

## Editor UI pattern

The UX follows Godot's built-in *MultiMesh > Populate Surface*:

1. **Menu entry in the 3D viewport toolbar.** `SpatialMenuHook` adds items to the matching built-in menu button, found by its editor icon. If that button is missing, it adds a separate button and the plugin shows or hides it from `_MakeVisible`. Addons with the same icon share that separate button (godoowave and godoodungeon both use the GridMap menu): it shows while any of them asks, and the last one to leave removes it. An inspector plugin that two addons need, like `TileSetInspectorPlugin`, registers through a shared list so that only one instance handles an object.
2. **Popup dialog** (`ToolDialog`). It holds node pickers in its header, an embedded `EditorInspector` for the settings and a status area. It stays open after the action and after errors.
3. **Settings are a `Resource`** with `[Export]` properties. `[ExportGroup]` defines the collapsible sections, `PropertyHint.Range` the slider and spinbox, and `_ValidateProperty` hides options that do not apply. Do not hand-build controls for things the inspector already renders.
4. **Node selection** uses `NodePickerRow`, which wraps `EditorInterface.PopupNodeSelector` with type filtering. Small related actions are `[ExportToolButton]`s grouped into one row with `ToolButtonRowInspectorPlugin` (registered by the plugin).
5. **Only the tool's settings appear in the dialog.** `DialogInspectorFilterPlugin` hides script and resource rows for the edited object, and `ToolDialog` hides inherited class sections and Add Metadata. Give enums readable labels through `_ValidateProperty` hint strings.
6. **Every change to the scene is undoable**, through `EditorUndoRedoManager` (see `UndoHelpers`).
7. **Errors and warnings** go to the dialog status area and the editor toaster (`Notify`), never only to the console.
8. **Never modify user assets.** Work on copies, for example for tangent generation or decompressed textures.

## Testing

| Kind | Where | Command |
|---|---|---|
| Core unit tests (no engine) | `tests/Core.Tests/` (compiles `addons/**/Core/**`) | `dotnet test tests/Core.Tests` |
| Engine tests (gdUnit4, headless Godot) | `tests/<addon>/` (compiled into the Godot project) | `dotnet test Godoodads.csproj --settings .runsettings` |

- Run a single test with `--filter "FullyQualifiedName~<name>"`.
- `.runsettings` points `GODOT_BIN` at the Godot 4.8 .NET binary. It is machine-specific and git-ignored: create it once with `cp .runsettings.example .runsettings` and set your own path.
- Headless runs use a dummy rendering server. `MultiMesh.GetInstanceTransform` returns zeros there, so assert on `MultiMesh.Buffer`. Mesh surface arrays and `Image` work normally.
- Put math in Core so it can be tested quickly. Use engine tests only for code that has to touch engine objects.
- UI is checked by hand in the editor. Record the results on the card or the milestone review card.

## Documentation

- Each addon has a `README.md` (usage, options, screenshots) and a `CHANGELOG.md` ([Keep a Changelog](https://keepachangelog.com) format, semantic versioning). The version in `plugin.cfg` matches the latest CHANGELOG entry.

## Work tracking

- Work is planned and tracked as kanban cards in `.devtool/features/`, using the VS Code extension *Kanban Markdown* (`lachyfs.kanban-markdown`).
- One card is one small, self-contained ticket. The `epic` field is the project: `"godooscatter"`, `"godoowave"`, `"godoodungeon"`, `"godoocurves"`, `"godooflip"`, `"godooclip"`, `"godooscribe"`, or `"Godoodads"` for repo-wide work such as release workflows and the root README.
- `labels` hold everything else, in this order:
  - **Version** the card ships in, always three parts: `"v1.0.0"`, `"v1.3.1"`. Backlog ideas without a release use `"v2.0.0"`.
  - **Milestone** for work towards a 1.0.0: `"m0"` to `"m5"`.
  - **Layer** the card touches, matching the addon folders: `core`, `resources`, `adapters`, `editor`. Add `ui` for dialog, inspector and preview work.
  - **Type:** `demo`, `docs`, `test`, `acceptance`, `performance`, `bug`, `spike`, `review`, `release`, `planning`, `refactor`, `infra`, `ci`, `common` (shared code in `editor_tools_common`), `distribution`, `idea`.
- Filter by epic plus a version or milestone label to see one release, for example *godoowave* + `v1.5.0`, or *godoodungeon* + `m2`.
- Columns are `backlog`, `todo`, `in-progress`, `review` and `done`. Cards with status `done` live in `.devtool/features/done/`.
- Update `status` and `modified` when work starts and ends. Set `completedAt` when a card is done. Add results and findings to the card body.
- Cards that need a manual check in the editor go to `review`. The board moves milestone review cards to `done`.
