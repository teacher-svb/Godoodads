---
id: "wfc-bug-export-build-measure-test-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godoowave"
dueDate: null
created: "2026-12-18T22:18:14.000Z"
modified: "2026-12-18T22:18:14.000Z"
completedAt: null
labels: ["v1.7.0", "test", "bug"]
order: "a1"
---
# WFC: an editor-only test breaks the project's export build

Found in `clp-m3-export-ffmpeg` (2026-12-18). Exporting this repo's project runs `dotnet publish -c ExportRelease`, where `TOOLS` is not defined.
- `tests/godoowave/WfcPreviewMeasureTests.cs` uses `Godoodads.Common.Wfc.Editor` without `#if TOOLS`.
- The C# build fails (CS0234), so no export of the repo project works, for any addon's demo.
- The same bug in the new `tests/godooclip/ClipExportTests.cs` was fixed on that card.

**Fix:** wrap the file in `#if TOOLS` ... `#endif`, like `WfcPinBoxTests.cs`. Check the other `tests/*/` files for editor namespaces outside `#if TOOLS`.

**Acceptance:** `dotnet publish Godoodads.csproj -c ExportRelease -r linux-x64` builds without errors.
