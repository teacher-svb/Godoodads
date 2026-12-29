---
id: "repo-sdk-version-rewrite-2026-12-02"
status: "backlog"
priority: "low"
assignee: "claude"
epic: "Godoodads"
dueDate: null
created: "2026-12-02T10:17:28.000Z"
modified: "2026-12-29T10:07:21.000Z"
completedAt: null
labels: ["v2.0.0", "infra", "bug"]
order: "a0"
---
# Repo: Godot rewrites the csproj SDK version

Since 4918c1a set `Godot.NET.Sdk/4.7.2`, every headless editor run and every `dotnet test Godoodads.csproj` (gdUnit4 starts Godot) rewrites it to `Godot.NET.Sdk/4.7.0` and leaves `Godoodads.csproj.old`. The local binary is 4.7.0 (`Godot_v4.7-stable`).

Options: update the local binary to 4.7.2 (and CLAUDE.md's path), or pin the csproj back to 4.7.0. The board decides.

**2026-12-29:** with the repo on Godot 4.8 (`gdd-godot-4-8`), editor and test runs no longer rewrite the csproj. The board can close this; the tracked `Godoodads.csproj.old` can then be deleted.
