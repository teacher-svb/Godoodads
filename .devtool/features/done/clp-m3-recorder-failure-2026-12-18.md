---
id: "clp-m3-recorder-failure-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T21:51:39.000Z"
modified: "2026-12-18T23:14:00.000Z"
completedAt: "2026-12-18T23:14:00.000Z"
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

## Plan (approved 2026-12-19)
**Reuse:** `ClipRecorder.Fail` (it stops ffmpeg and keeps the rings), `StopRecording`'s remove-and-free, the pattern of `ReportFlow.ClipField`, the M2 reporter tests and the nested-kwin runner.
- **Recorder:**
  - `FailureMessage` (null until it fails).
  - Signal `RecorderFailed(message)`, emitted deferred.
  - `Fail` becomes `internal`, for tests.
- **Reporter:**
  - `IsRecording` = a recorder exists and hasn't failed.
  - Signal `RecordingFailed(message)`, forwarded.
  - A report remembers the failure at the call.
- **`message.txt`:** `recorder: stopped (<first line, max 200 chars>)`, built by `ReportFlow.RecorderField`.
- **`StartRecording()` after a failure:** it replaces the failed recorder. While a report is pending, it does nothing.
- **Tests:**
  - Core: `RecorderField`.
  - gdUnit4: failing, the signal, Unavailable on an empty ring, the restart.
  - Nested kwin: the runner kills only the demo's own ffmpeg (`pkill -P`) at 12 s, and the demo reports at 15 s.
- **Docs:** README, brief §4.4, CHANGELOG.

## Result
**Built** (as planned):
- **`ClipRecorder`:**
  - `FailureMessage`, with the stderr tail when there is one.
  - Signal `RecorderFailed`, emitted deferred.
  - `Fail` is now internal.
- **`ClipReporter`:**
  - `IsRecording` = a recorder exists and hasn't failed.
  - Signal `RecordingFailed`, forwarded.
  - `StartRecording()` replaces a failed recorder, but not while a report is pending.
  - A report passes `Recorder.FailureMessage` to `ReportFlow.Begin`.
- **Core `ReportFlow`:**
  - `Finished.RecorderFailure`, kept on the quit path too.
  - `RecorderField`: the first line, cut at 200 characters with "…"; no line when the recorder ran.
- **Found by the real run and fixed:** after a failure, quitting didn't wait for a save that a report had started after the failure.
  - `Stop()` had already run in `Fail`, so it returned at once, and `message.txt` said `clip: missing` although `clip.mp4` was being written.
  - `ClipRecorder._ExitTree` now also waits for `_saving`.
- **Docs:** README API table, brief §4.4, CHANGELOG.

**Checks:**
- Core **751** (7 new: the failure travels with the report, including on the quit path; the field's first line, blank input, CRLF and the cut).
- gdUnit4 `~Clip` **12**. The new `AFailedRecorderIsReportedAndReplaced` checks:
  - `IsRecording` turns false, `FailureMessage` is set and `RecordingFailed` fires once;
  - the failed recorder is kept; `Report()` returns Unavailable on its empty ring;
  - `StartRecording()` gives a new recorder, and the old one is freed.
  - **Mutation check:** with the old `IsRecording => Recorder != null`, the test fails.
- Build without warnings.
- **Nested kwin, the real case:**
  - The runner killed only the demo's own ffmpeg child (`pkill -P <godot pid> -x ffmpeg`) at 12 s. The log shows "ffmpeg stopped unexpectedly".
  - The demo's report at 15 s: `clip.mp4` with h264 11.0 s and aac 11.0 s from before the kill.
  - `message.txt` ends with `clip: clip.mp4 (finished while the game quit)` and `recorder: stopped (godooclip: ffmpeg stopped unexpectedly; not recording.)`.

**Not verified:** the same on Windows.
