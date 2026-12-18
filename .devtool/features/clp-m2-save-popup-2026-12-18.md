---
id: "clp-m2-save-popup-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-18T16:30:00.000Z"
completedAt: null
labels: ["v1.0.0", "m2", "ui"]
order: "c4"
---
# CLP M2: save flow and message popup

One autoload with `SaveClip()`, a `ClipSaved` signal and a hook for extra files and text. Default popup on its own CanvasLayer asks for a message and shows the report folder (`user://playtest/<timestamp>/`: clip, `message.txt`, extra files).

**Acceptance:** one call gives a report folder with the `.mp4` and the message; the popup works with keyboard and controller.
