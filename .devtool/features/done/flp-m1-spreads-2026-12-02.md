---
id: "flp-m1-spreads-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T10:23:00.000Z"
modified: "2026-12-02T10:27:22.000Z"
completedAt: "2026-12-02T10:27:22.000Z"
labels: ["v1.0.0", "m1", "core"]
order: "a2"
---
# FLP M1: Spread indexing

Map spreads to what shows on each side (brief §4.1): closed front, open spreads, closed back; the turning sheet's two faces; what lies under a turning page; the spread of a page number.

## Done when
- Correct for N = 0, 1, 2, 3 and larger odd and even N (§8), including the blank facing the inside back cover for odd N.
- The sheet turned from spread j to j + 1 has Right(j) on its front and Left(j + 1) on its back, covers included.

## Result (2026-12-02, not committed)
- `Core/Spreads.cs`: `Face`/`FaceKind`, `Left`, `Right`, `Sheet(from)` (front = Right(from), back = Left(from + 1)), `IsCoverSheet`, `Under(from)`, `SpreadOfPage`, closed/open bounds. Bad spreads and pages throw.
- `tests/Core.Tests/FlipSpreadTests.cs`, 11 tests: exact tables for N = 0–3, every page once with odd pages on the right for N = 10, 11, 40, 41, sheets of a 5-page book including both covers, what lies under a turning sheet, refused input.
