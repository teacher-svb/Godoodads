---
id: "flp-m4-journal-content-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:19:48.000Z"
modified: "2026-12-02T13:40:20.000Z"
completedAt: "2026-12-02T13:40:20.000Z"
labels: ["v1.0.0", "m4", "demo"]
order: "e3"
---
# FLP M4: Journal content built in code

Brief §7 M4: text pages built in code. The journal is a list of entries (date, title, BBCode text) in code; the demo builds one child Control per page from it at startup (formatted text with a page number), plus an image page (a map drawn in code) and an odd page count. An *Add entry* button appends a page at run time (adoption as the last page, §4.1), to show pages from game data.

## Acceptance
- Pages follow the entries; adding an entry while the journal is open keeps the book on its spread (manual).

## Result
- `JournalPages.cs`: `Entry(Date, Title, Text)` records (9 entries, one `null` for the map page: 9 pages, odd); `Page(entry, number)` builds a `MarginContainer` with date, title, BBCode text and a page number; the map page is drawn in code (`Map`: coast, river with falls, dashed route, the marked stone, north arrow). The demo adds each page as a child of the book at startup.
- *Add entry* appends a page while reading (adopted as the last page; numbered from the entries, since adoption is deferred).
- Found by looking: `FitContent` on the expanding text pushed the page number off the page; removed.

- Board approved M4 on 2026-12-02.
