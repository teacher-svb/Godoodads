---
id: "clp-idea-ffmpeg-run-capture-2026-12-18"
status: "done"
priority: "low"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T18:20:00.000Z"
modified: "2026-12-19T00:50:43.000Z"
completedAt: "2026-12-19T00:50:43.000Z"
labels: ["v1.0.0", "core", "refactor", "idea"]
order: "cC"
---
# CLP Idea: one helper for one-shot ffmpeg runs

From the review of `clp-m1-audio-mux`: `FfmpegPipe.ProbeEncoders` and `FfmpegRun.Run` both start a process, drain its pipes and enforce a timeout. A variant of `FfmpegRun` that also returns stdout would cover the probe, so a fix to that logic is made once.

**Closed 2026-12-19 (board):** obsolete. `FfmpegPipe` and `FfmpegRun` were deleted with ffmpeg in `clp-m3-remove-ffmpeg` (godooclip 1.0.0).
