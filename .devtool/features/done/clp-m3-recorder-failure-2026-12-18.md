---
id: "clp-m3-recorder-failure-2026-12-18"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T21:51:39.000Z"
modified: "2026-12-18T21:51:39.000Z"
completedAt: null
labels: ["v1.0.0", "m3", "runtime", "bug"]
order: "c65"
---
# CLP M3: report a failed recorder

The recorder can fail, for example when ffmpeg dies. After that, the `Godooclip` autoload still reports `IsRecording` = true. This was found in the M2 review, but it predates M2. The board decided on 2026-12-18 to fix it in M3.

**Scope:**
- `IsRecording` turns false after the recorder fails.
- `Report()` still saves the clip that was in memory before the failure.
- `message.txt` notes the failure.
- `StartRecording()` after a failure starts a new recorder.

**Acceptance:** a test with a failed recorder shows `IsRecording` false, a report with the old clip, and a `message.txt` that names the failure.
