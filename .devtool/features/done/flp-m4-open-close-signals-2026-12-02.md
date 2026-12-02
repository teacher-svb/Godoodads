---
id: "flp-m4-open-close-signals-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:19:48.000Z"
modified: "2026-12-02T13:28:05.000Z"
completedAt: "2026-12-02T13:28:05.000Z"
labels: ["v1.0.0", "m4", "runtime"]
order: "e1"
---
# FLP M4: Opened and Closed signals

Brief §4.4 lists `Opened` and `Closed(bool toFront)`; they were not built yet, and the demo needs `Closed` to hide its panel after the close animation. `Opened` when a turn lands on an open spread from a closed one, `Closed(toFront)` when one lands on a closed spread (instant jumps too).

## Acceptance
- Engine tests: open from the front and the back, close to either side, instant jumps; no signal for turns between open spreads.

## Result
- `FlipBook`: `Opened` and `Closed(bool toFront)` signals, emitted with `TurnFinished` by one `Landed(from, to)` helper when a turn (animated or instant) lands, and when a rebuild lands a turn in progress. A multi-step close signals once, on the last landing.
- `OpenCloseSignalTests` (2 engine tests): open, turns between open spreads (nothing), close to the back page by page, open from the back, close to the front; instant jumps to and from a closed spread. godooflip engine tests 44/44.
