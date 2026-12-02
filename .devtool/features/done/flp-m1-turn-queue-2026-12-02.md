---
id: "flp-m1-turn-queue-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T10:23:00.000Z"
modified: "2026-12-02T10:27:22.000Z"
completedAt: "2026-12-02T10:27:22.000Z"
labels: ["v1.0.0", "m1", "core"]
order: "a3"
---
# FLP M1: Turn queue

Queued Next, Previous, GoTo, Open and Close (brief §4.4). Calls during a turn are queued (cap 3) and resolved one turn at a time when the previous one finishes; queued and multi-step turns are hurried.

## Done when
- Any sequence of calls during turns ends on the right spread, with no turn skipped or doubled; the cap drops extra calls (§8).
- Next and Previous stay within the open spreads, except Next on a closed front cover (opens) and Previous on a closed back cover; Close turns the covers.
- Instant GoTo snaps after the current turn.

## Result (2026-12-02, not committed)
- `Core/TurnQueue.cs`: `Next`, `Previous`, `Open`, `Close(toFront, animated)`, `GoTo(spread, animated)`, `Clear`; `StartNext` / `Finish` for the runtime; `Turn` (from, to, hurried, instant; direction and sheet). Cap 3 by default. Calls resolve against the spread the book is on when their turn comes; multi-step calls turn page by page, hurried until the last.
- Decision to confirm at the review: Next/Previous never close the book (brief §4.4).
- `tests/Core.Tests/FlipTurnQueueTests.cs`, 12 tests: opening, staying open, reopening from the back, Close page by page with hurry flags, queued calls, the cap, instant GoTo after the current turn, Clear, and 800 random runs (4 page counts × 200 runs × 30 calls, clicking during turns) against a reader's model: every turn moves exactly one spread and the book ends where the model does.
