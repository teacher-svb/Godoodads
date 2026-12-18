---
id: "clp-idea-capture-phase-2026-12-18"
status: "backlog"
priority: "low"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:20:00.000Z"
modified: "2026-12-18T16:20:00.000Z"
completedAt: null
labels: ["v1.0.0", "runtime", "idea"]
order: "cB"
---
# CLP Idea: fewer repeated frames when the game runs fast

Found in `clp-m0-measure`. Even at ~1200 fps, about 13% of the frames sent are repeats (118 of 898 in 30 s), and a few are replaced (7–9). The readback requests run at exactly fps on the main thread, and the writer's ticks run at fps on its own clock. Their phases drift, so a tick sometimes comes before the next readback has arrived. The clip stays tied to real time, but motion stutters slightly on those frames.

Options: request readbacks a little faster than fps (e.g. 1.25×) so a fresh frame is usually waiting; or align the writer to the arrival of frames while keeping the count tied to the clock. Measure the repeat share and the readback cost before and after.
