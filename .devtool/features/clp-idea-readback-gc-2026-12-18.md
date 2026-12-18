---
id: "clp-idea-readback-gc-2026-12-18"
status: "backlog"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:20:00.000Z"
modified: "2026-12-18T16:20:00.000Z"
completedAt: null
labels: ["v1.0.0", "runtime", "performance", "idea"]
order: "cA"
---
# CLP Idea: why the recorder causes full GCs

Found in `clp-m0-measure` (Godot 4.7.2, 1500 cubes, uncapped ~1200 fps). With the recorder, the demo sees about 85 GCs in 20 s, and each one counts in gen0, gen1 and gen2 (full collections). The GC pause total rises by ~35 ms per 20 s, and the frame-time p99 by ~1.1 ms. The median cost is fine (+0.13 ms).

Leads:
- Every readback is a new `byte[]` (2 MB at 960×540) made by Godot's marshaller. Our code cannot pool it: `Callable.From<byte[]>` always allocates.
- Raising `System.GC.LOHThreshold` to 8 MB in the csproj had no effect (85 gen2). Either Godot's host ignores it, or the trigger is something else: GC memory pressure from the marshalling, or `TsClipRing`'s GOP buffers (~340 KB, LOH, one per second, grown by doubling).
- Check `AppContext.GetData("GCLOHThreshold")` at runtime, count the allocations per source (dotnet-counters / `GC.GetAllocatedBytesForCurrentThread`), and try a pooled GOP buffer in the ring.

Decide before 1.0.0 whether the p99 cost needs work; it is within the brief's ~1 ms median budget either way.
