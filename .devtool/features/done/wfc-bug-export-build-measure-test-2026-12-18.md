---
id: "wfc-bug-export-build-measure-test-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godoowave"
dueDate: null
created: "2026-12-18T22:18:14.000Z"
modified: "2026-12-19T00:51:31.000Z"
completedAt: "2026-12-19T00:51:31.000Z"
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

## Result
This card is trivial: the fix was given in the card.
- **Fix:** `tests/godoowave/WfcPreviewMeasureTests.cs` is wrapped in `#if TOOLS` ... `#endif`, with a one-line comment giving the reason.
- **Acceptance:** `dotnet publish Godoodads.csproj -c ExportRelease -r linux-x64` now builds with no errors. The same command gave CS0234 in `clp-m3-export-ffmpeg`.
- **Other test files:** a scan of `tests/*/*.cs` for `.Editor;` usings found only this file. The publish succeeding also shows no other editor-only code is left outside `#if TOOLS`.
- **Editor build:** the 3 `WfcPreviewMeasure` gdUnit4 tests still pass.
