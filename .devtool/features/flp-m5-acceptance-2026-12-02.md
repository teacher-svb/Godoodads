---
id: "flp-m5-acceptance-2026-12-02"
status: "in-progress"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:41:07.000Z"
modified: "2026-12-02T13:41:07.000Z"
completedAt: null
labels: ["v1.0.0", "m5", "acceptance"]
order: "f1"
---
# FLP M5: Acceptance pass

Brief §8, criterion by criterion, each tied to the test or check that proves it; gaps get a test. Then the release dry run: `tools/package_addon.sh godooflip 1.0.0` and `tools/smoke_test_addon.sh` on the zip (clean C# project, headless editor load), after the version card.
