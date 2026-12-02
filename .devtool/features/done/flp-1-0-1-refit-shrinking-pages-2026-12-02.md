---
id: "flp-1-0-1-refit-shrinking-pages-2026-12-02"
status: "done"
priority: "high"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T15:00:00.000Z"
modified: "2026-12-02T15:20:00.000Z"
completedAt: "2026-12-02T15:20:00.000Z"
labels: ["v1.0.1", "runtime", "bug"]
order: "f5"
---
# FLP 1.0.1: Re-fit a page when its minimum size changes

Reported from a user project during the 1.0.0 release review: figure pages came out 1791 and 2944 px tall instead of the page size. The page's text is laid out once before it has a width (an autowrapping Label then asks for a huge height), and `PageSlot.FitContent` sets the page's `Size` only when it is attached. Godot grows a Control up to its minimum size but never shrinks it back, so the page stays stuck at the inflated height.

Fix in `addons/godooflip/Runtime/PageSlot.cs`: while a slot holds a page, listen to the page's `minimum_size_changed` and set its size to the page size again (the minimum still wins when it is larger), then refresh the slot so the shrunken page is drawn. Disconnect when the page leaves the slot. Signal connection by method name (CONVENTIONS, surviving reloads).

Acceptance: an engine test in `tests/godooflip/PageSlotTests.cs` where a page's minimum height first exceeds the page and then drops below it ends at the page size.

## Result
- `PageSlot` connects the shown page's `minimum_size_changed` (method-name Callable) and fits it to the page size again, then refreshes; `Detach` disconnects. A page moved to another slot is ignored by the old slot's handler (`Holds` check).
- Found while testing: Godot emits `minimum_size_changed` only when the minimum differs from the last one it recorded, and a minimum set before the page entered the tree is never recorded, so lowering it later is silent. The slot therefore also re-fits the page during its settle frames (only while active).
- New test `A_page_whose_minimum_size_shrinks_returns_to_the_page_size` covers the signal path, the before-tree path, and that a detached page is no longer resized. Engine suite 203/203 passed; `slot_check.tscn` all checks passed (exit 0). Released as 1.0.1 (1.0.0 was already tagged): CHANGELOG 1.0.1 Fixed entry, plugin.cfg, root README row, CLAUDE.md.
- Not verified: the reporter's real pages (autowrapping text) with the fix; they work around it in their own code. The editor view (`FlipBook.ApplyEditorView`) sets page sizes the same once-only way, but re-applies on every editor view change; not changed.
