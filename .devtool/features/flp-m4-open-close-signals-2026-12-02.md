---
id: "flp-m4-open-close-signals-2026-12-02"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:19:48.000Z"
modified: "2026-12-02T13:19:48.000Z"
completedAt: null
labels: ["v1.0.0", "m4", "runtime"]
order: "e1"
---
# FLP M4: Opened and Closed signals

Brief §4.4 lists `Opened` and `Closed(bool toFront)`; they were not built yet, and the demo needs `Closed` to hide its panel after the close animation. `Opened` when a turn lands on an open spread from a closed one, `Closed(toFront)` when one lands on a closed spread (instant jumps too).

## Acceptance
- Engine tests: open from the front and the back, close to either side, instant jumps; no signal for turns between open spreads.
