---
id: "clp-m3-release-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-19T00:50:07.000Z"
completedAt: "2026-12-19T00:50:07.000Z"
labels: ["v1.0.0", "m3", "release", "review"]
order: "c7"
---
# CLP M3: release review

Board review of godooclip 1.0.0, then the tag `godooclip-v1.0.0` on the merge commit.

## Result
This card is trivial (a release checklist), so it has no plan.

**Release prep (uncommitted):**
- Root README: a godooclip row, "1.0.0, see its README".
- CHANGELOG: `[1.0.0] - 2026-12-19`.
- CLAUDE.md: the godooclip line says "1.0.0 after milestones M0–M3 on 2026-12-19, in release review".
- `plugin.cfg` was already at 1.0.0.

**Release workflow, run locally on this tree:**
- `package_addon.sh godooclip 1.0.0` gives a 68 KB zip with 73 files: `addons/godooclip` and `addons/editor_tools_common`. The release notes come from the CHANGELOG's 1.0.0 entry.
- `smoke_test_addon.sh` in a clean project with Godot 4.7.2: "godooclip loaded cleanly".
- The workflow's Core step (`Category!=Performance`) passes 714 tests.

**Evidence from the M3 cards:**
- The stern review of the whole switch approved it.
- Frame cost: median +0.08 ms with the recorder; the encoder uses 0.08 cores.
- Sync on the wired output: means +4.5 to +12.9 ms, every pair within 70 ms.
- An encoder failure still gives a report.
- The 4.8 playtest export reports and the release export records nothing.
- Board decision: Bluetooth output latency stays in the timing, as designed.

**After board approval:** merge `godooclip-m0` into main, push the tag `godooclip-v1.0.0` on the merge commit, and watch the *Release addon* run.

**Released 2026-12-19** (board approval):
- `origin/main` was fast-forwarded first, then `godooclip-m0` was merged with `--no-ff`: merge commit `d52bdce`. Core passed 714 tests on main.
- `main` and the tag `godooclip-v1.0.0` were pushed to origin.
- The GitHub mirror's *Release addon* run 50420788540 passed every step: Core tests, package, smoke test and publish.
- Release "godooclip 1.0.0", with `godooclip-1.0.0.zip`.
