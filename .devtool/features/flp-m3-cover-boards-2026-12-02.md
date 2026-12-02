---
id: "flp-m3-cover-boards-2026-12-02"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T12:08:21.000Z"
modified: "2026-12-02T12:08:21.000Z"
completedAt: null
labels: ["v1.0.0", "m3", "runtime"]
order: "c9"
---
# FLP M3: Cover boards

Board request with the book's thickness. The covers get a board thickness (an edge band in a darker cover colour) and overhang the pages a little on the top, bottom and outer side. Needs the rigid covers card (brief §4.3: covers slightly larger than the pages, open and close with centring), so it is built with or after that work: the covers' size and the closed book's layout are decided there.

## Scope
- `FlipBookStyle`: `CoverThickness` (px), `CoverOverhang` (px), board edge colour (default: cover colour darkened).
- The board under each stack; a cover lies on top of all content sheets or on none (`PageStack.SheetHeights`), plus its own thickness.
