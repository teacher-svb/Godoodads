---
id: "flp-m5-release-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:41:07.000Z"
modified: "2026-12-19T00:56:35.000Z"
completedAt: "2026-12-19T00:56:35.000Z"
labels: ["v1.0.0", "m5", "release", "review"]
order: "f4"
---
# FLP M5: Release review

Board review of the release. The board merges PR #36 and approves; then the tag `godooflip-v1.0.0` is pushed on the merge commit (and nothing else), and the *Release addon* workflow on the GitHub mirror packages, smoke-tests and publishes it. Do not run `gh release create`.

## For the board
1. Read `addons/godooflip/README.md` (with its screenshots) and the CHANGELOG 1.0.0 entry.
2. Merge PR #36 into main.
3. Then the tag: `godooflip-v1.0.0` on the merge commit, pushed to origin (it reaches the GitHub mirror, where the *Release addon* workflow packages, smoke-tests and publishes). Nothing else.

## Done in M5
- Acceptance pass against §8 (one gap filled: the no-wasted-redraws test). README with screenshots, CHANGELOG 1.0.0, version 1.0.0, repo docs.
- The release dry run found a packaging bug that would have failed the workflow (shared gizmo needing the WFC solver); fixed in `tools/package_addon.sh` (card gdd-package-wfc-dependents); smoke test passes.

**Approved by the board 2026-12-19** and moved to done.
