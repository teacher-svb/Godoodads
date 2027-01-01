---
id: "scb-m4-release-2026-12-29"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2027-01-01T13:00:00.000Z"
completedAt: "2027-01-01T13:00:00.000Z"
labels: ["v1.0.0", "m4", "release", "review"]
order: "e3"
---
# SCB M4: Release review

Board review of the release. After the merge to main and the board's go-ahead: push the tag `godooscribe-v1.0.0` on the merge commit and nothing else; the *Release addon* workflow publishes.

## Review checklist for the board
1. Run the demo (`scb-m4-demo-2026-12-29`) and read the README.
2. The independent review of the whole addon (`scb-m4-acceptance-2026-12-29`).
3. The branch also holds the upgrade of the repo to Godot 4.8 (`gdd-godot-4-8`), which has its own manual checks. Its change to the release workflow has not run on GitHub yet; this release would be the first.

## Outcome
Approved by the board on 2027-01-01, with the go-ahead to merge to main and release once the review was fixed.
