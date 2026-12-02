---
id: "gdd-package-wfc-dependents-2026-12-02"
status: "done"
priority: "high"
assignee: "claude"
epic: "Godoodads"
dueDate: null
created: "2026-12-02T13:44:14.000Z"
modified: "2026-12-02T13:46:04.000Z"
completedAt: "2026-12-02T13:46:04.000Z"
labels: ["v1.0.0", "tools", "bug"]
order: "a0"
---
# Godoodads: Packaging drops shared files that need the WFC solver

Found in the godooflip 1.0.0 release dry run (card flp-m5-acceptance). `tools/package_addon.sh` removes `editor_tools_common/Wfc` for addons that do not use the solver, but `editor_tools_common/Editor/GridMapBoxGizmoPlugin.cs` (added 2026-11-20 with godoowave 1.5) uses `Godoodads.Common.Wfc.Core` / `.Editor`, so such a zip fails to build in a clean project (`error CS0234`) and the *Release addon* workflow fails at its smoke test. Affects every addon without the solver released after 2026-11-20 (godooflip, and the next godooscatter or godoocurves release).

Fix: when the solver is dropped, also drop the shared `.cs` files outside it that reference it (and their `.uid`). Only godoowave and godoodungeon use the gizmo, and they ship the solver.

## Acceptance
- `tools/smoke_test_addon.sh` passes on a godooflip zip built by the script's steps; a godoowave zip still contains the gizmo.

## Result
- `tools/package_addon.sh`: when the solver is dropped, `grep -rlZ` finds the shared `.cs` files that reference `Godoodads.Common.Wfc` and removes them with their `.uid`.
- godooflip zip: no gizmo, no `Wfc/`; smoke test (clean C# project, SDK 4.7.2, headless editor) passes. godoowave 1.6.0 zip still contains `GridMapBoxGizmoPlugin.cs` and its `.uid`.
- Not run in CI yet: the release workflow uses it on the next tag.
