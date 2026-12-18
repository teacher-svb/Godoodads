---
id: "clp-idea-separate-render-thread-2026-12-18"
status: "backlog"
priority: "low"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:20:00.000Z"
modified: "2026-12-18T16:20:00.000Z"
completedAt: null
labels: ["v2.0.0", "runtime", "idea"]
order: "c9"
---
# CLP Idea: record under the separate rendering thread

Found in `clp-m0-measure`. With `rendering/driver/threads/thread_model` = Separate (experimental in Godot 4.7), `TextureGetFormat`, `TextureGetRdTexture` and `TextureGetDataAsync` may only run on the render thread ("can only be called from the render thread"). The recorder now turns itself off with one warning (`RenderingServer.IsOnRenderThread()` is false on the main thread).

To support it: issue the readback through `RenderingServer.CallOnRenderThread`. The callback then arrives on the render thread, so `_inFlight`, `Fail` and the frame slot must become thread-safe. Worth it only once Godot calls the mode stable.
