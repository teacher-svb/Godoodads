---
id: "clp-idea-content-timed-video-2026-12-18"
status: "backlog"
priority: "low"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T20:20:00.000Z"
modified: "2026-12-18T20:20:00.000Z"
completedAt: null
labels: ["v2.0.0", "runtime", "core", "idea"]
order: "cD"
---
# CLP Idea: content-timed video for tighter sync

From `clp-m1-sync-check` (2026-12-18). The writer stamps frames by clock tick, so a picture can sit up to ~100 ms from its real time (readback request phase + tick quantisation + readback latency). The video onsets of the sync test scatter by sd 30–43 ms.

Idea: align readback requests to the tick grid, and let the writer run a fixed ~150 ms behind, choosing for each tick the picture requested in that tick (a short queue in place of the single slot). Expected video error: at most one game frame. The board chose a looser sync target in place of this for 1.0.0.
