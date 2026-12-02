---
id: "flp-m1-bend-curve-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T10:23:00.000Z"
modified: "2026-12-02T10:27:22.000Z"
completedAt: "2026-12-02T10:27:22.000Z"
labels: ["v1.0.0", "m1", "core"]
order: "a1"
---
# FLP M1: Bend curve

Core math for the turning page (brief §4.2): the page's points for an angle θ₀ and bend k without a jump as k → 0, cos φ for the face, the turn profile (θ₀ and k from progress, mirrored for backward turns), the per-row delay with Top First, Bottom First and Straight, and the screen projection with lift. The M2 shader copies this math; Core is the reference its tests check.

## Done when
- Arc length from the spine to the edge is W within 0.1 % for any θ₀ and k (§8).
- k → 0 matches the straight page with no jump.
- p = 0 flat on the right, p = 1 flat on the left mirrored, within one pixel at 1080p (§8); the same for backward turns.
- During a forward turn the outer edge lags (φ at the edge < θ₀); backward it lags the other way.
- Row delay: the leading row reaches each angle first, all rows start at p = 0 and land at p = 1.

## Result (2026-12-02, not committed)
- `Core/PageBend.cs`: `Point` (written with sin(b)/b and (1 − cos b)/b, so no division by k), `Angle`, `RowProgress`, `Pose` (forward and backward, bend sign so the edge trails), `Project` (screen point with lift, and cos φ). `TurnShape` (peak bend, row delay ≤ 0.9, curl, lift; `Default`, `Rigid`).
- `tests/Core.Tests/FlipBendTests.cs`, 17 tests: arc length is W within 0.1 % for six θ₀/k pairs, matches the closed formula, no jump across k → 0 or the series threshold, flat within 1 px at both ends in both directions (480 × 680 px page), front/back at rest, edge trails both ways, rigid has k = 0, row delay leads/lands correctly, lift.
- Bug found by the tests and fixed: Straight curl still divided by (1 − delay), so rows landed at p = 0.7. Straight now ignores the delay (brief §4.2).
- Brief §4.2 updated: backward turns mirror the bend sign; Straight ignores the delay; `PageBend` is the shader's reference.
