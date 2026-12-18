---
id: "clp-m3-mjpeg-review-2026-12-19"
status: "todo"
priority: "high"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T23:25:27.000Z"
modified: "2026-12-18T23:25:27.000Z"
completedAt: null
labels: ["v1.0.0", "m3", "runtime", "review"]
order: "c6a"
---
# CLP M3: checks and stern review of the MJPEG recorder

- Measure: frame cost with and without the recorder (`measure.sh`, adapted), clip size per 30 s.
- The sync check on a real clip.
- The nested-KWin report run, plus the recorder failure case (the encoder thread stopped).
- A stern-reviewer pass over the whole switch, with every finding fixed or explained.

**Acceptance:** numbers in this card, and the reviewer's findings handled.
