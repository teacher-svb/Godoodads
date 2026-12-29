---
id: "scb-m0-skeleton-2026-12-29"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T10:07:21.000Z"
completedAt: "2026-12-29T10:07:21.000Z"
labels: ["v1.0.0", "m0", "runtime", "infra"]
order: "a2"
---
# SCB M0: Addon skeleton

Spec: `docs/briefs/godooscribe.md` §3.

- `addons/godooscribe/`: `plugin.cfg` 0.1.0, README and CHANGELOG stubs, `Core/`, `Resources/`, `Runtime/`, `Editor/` with an empty plugin; `tests/godooscribe/`, `demo/godooscribe/`.
- Enabled in `project.godot`; a row in the root README; sub-project 7 in CLAUDE.md; the epic in CONVENTIONS.md.

**Acceptance:** build without warnings, Core and engine tests pass, headless editor load without new errors, the package script builds a zip and its smoke test passes.

## Result (2026-12-29, not committed)
Addon 0.1.0 with an empty plugin, enabled in `project.godot`; docs updated. Build without warnings, Core 731 passed, engine 212 passed, headless editor load clean (only the existing `godot_mcp` warning). The zip builds and passes the smoke test on 4.7.2 and 4.8. Packaging was tested on a scratch copy with its own commit, because the script reads from HEAD.
