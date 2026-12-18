---
id: "clp-m2-save-popup-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-18T21:49:32.000Z"
completedAt: "2026-12-18T21:49:32.000Z"
labels: ["v1.0.0", "m2", "ui"]
order: "c4"
---
# CLP M2: save flow and message popup

One autoload with `SaveClip()`, a `ClipSaved` signal and a hook for extra files and text. Default popup on its own CanvasLayer asks for a message and shows the report folder (`user://playtest/<timestamp>/`: clip, `message.txt`, extra files).

## Plan (approved 2026-12-18)
**Reuse:** `ClipRecorder.SaveClip`/`ClipSaved`, `ClipSettings`, `GodooclipPlugin`; `TextEdit.TabInputMode`. No runtime popup exists in the repo.
- **Autoload `Godooclip`** (class `ClipReporter`; not a GlobalClass, so GDScript sees the autoload name) owns the `ClipRecorder`.
  - `Report()` cuts the clip at once into `user://playtest/<yyyyMMdd_HHmmss>/` and opens the popup.
  - `Report(message)` does the same without the popup.
  - Hooks: signal `ReportCollecting(folder)` for extra files, and `AddReportText(key, value)`.
  - Signal `ReportSaved(folder, error)`.
- **Core:** `ReportFolder` (unique name) and `ReportText` (`message.txt`).
- **Popup:** `ClipReportPopup`, a CanvasLayer built in code.
  - A TextEdit with Tab focus, and the buttons Send / No message.
  - Ctrl+Enter sends; Escape or B = No message (the clip is kept).
  - `ui_*` focus works for controllers; the virtual keyboard is used where available.
  - `PopupOpened`/`PopupClosed` signals and an optional `PauseTree`.
- **Plugin:** adds and removes the autoload; setting `godooclip/report_folder`.
- **Demo:** F9 and controller Select, and `--report-after`/`--report-message`.
- **Tests:** Core, gdUnit4 focus and keys, a nested-kwin folder check and a screenshot. Brief §4.4/§5.

**Acceptance:** one call gives a report folder with the `.mp4` and the message; the popup works with keyboard and controller.

## Result
**Built** (as in the plan; changes from it marked):
- **Core:** `ReportFolder` (time name, `_2`… suffix), `ReportText` (`message.txt`: message, `---`, `key: value` lines; keys lose colons and breaks, continuation lines are indented). `ClipSettings.ReportFolderKey` with `SanitizeReportFolder`.
- **Runtime:**
  - `ClipReporter`, the autoload `Godooclip`: `Report()`, `SendReport(message)`, `SetReportText(key, value)` *(renamed from `AddReportText`: it also replaces and removes)*, signals `ReportCollecting`, `ReportSaved`, `PopupOpened`, `PopupClosed`, `PauseTree`.
  - `ClipReportPopup`: built in code on a dim backdrop *(added after the first screenshot: the game showed through the text box)*.
  - `message.txt` fields: time, project, version (left out when empty), os (*Linux: the distribution, since the version alias is the kernel build string*), godot, clip. *(The clip length was dropped: the ring's buffered seconds read 0.85 s under the real length.)*
- **Popup, controller:** *found by the engine test:* a d-pad down sends `ui_down`, which the text box ignores, so down now always leaves the text box for the buttons, and the keyboard's Down only from the last line.
- **Recorder:** no "needs Forward+" warning in headless runs (tests, servers), now that the autoload runs in every run of the project.
- **Plugin:** adds and removes the autoload in `_EnablePlugin` / `_DisablePlugin` and registers `report_folder`. `project.godot` holds the autoload, since the plugin was already enabled.
- **Demo:**
  - The scene's own `ClipRecorder` node is gone; the demo uses the autoload's.
  - F9 or controller Select opens the report popup.
  - New args `--report-after=S`, `--report-message=M` and `--screenshot=S,PATH`. `--save-after` still saves to `user://clips/`, so `measure.sh` and `sync_check.sh` keep working.
- **Brief:** §4.4 (as built) and §5.

**Checks:**
- Core **724 passed** (7 new); gdUnit4 `~Clip` **6 passed**; build without warnings; headless editor load clean.
- **gdUnit4 popup tests:**
  - Focus starts in the text box; Tab and Shift+Tab move focus and type nothing.
  - Ctrl+Enter sends the text, and Escape then closes.
  - `ui_cancel` sends without a message and keeps the popup.
  - Keyboard Down: next line, then the buttons. Controller `ui_down` leaves at once, `ui_up` goes back, and `ui_accept` sends.
  - Reporter without a clip: Unavailable for both calls, no popup, no folder.
- **Nested KWin, Dummy audio:**
  - `--report-after=12 --report-message=…` gives `playtest/20261218_212539/` with `clip.mp4` (h264 11.85 s + aac 11.84 s) and `message.txt`; the report was saved 0.09 s after the call.
  - A screenshot of the open popup checked the layout, the focus and "Clip saved.".

**Not verified (board):**
- A real keyboard and controller in the editor run (F6 → F9 / Select), and the virtual keyboard.
- Behaviour with `PauseTree`.
- Running other demos in this project now also starts the recorder (the autoload); M3's feature tag limits it to playtest builds.
- The README section is left for M3's release card.

## Added on board request (2026-12-19): recording off by default
The board asked for a switch so that enabling the addon does not start recording.
- **Setting:** `godooclip/enabled`, default **off**. When it is off, the autoload starts no recorder or ffmpeg, and `Report()` returns Unavailable.
- **Runtime:** `StartRecording()`, `StopRecording()` (Busy while a report is in progress) and `IsRecording`; `Recorder` is null while not recording.
- **Demo:** calls `StartRecording()` itself unless `--no-recorder` is given, so the other demos in this project record nothing.
- **Brief:** §4.4 and §5 updated.

**Checks:**
- gdUnit4 `RecordsOnlyWhenEnabledOrStarted`: off by default, no recorder, Unavailable; start twice gives one recorder; stop removes it.
- Engine **7 passed**, Core 724.
- A demo report run gives the folder with the clip, saved 0.09 s after the call.

## Review (stern-reviewer, 2026-12-19)
**Verdict: changes requested.** Two major and three minor findings, all fixed:
1. **Major, root folders:** `report_folder = "user://"` sanitised to `user:`, so reports went to `<cwd>/user:/` (and failed on Windows).
   - `SanitizeReportFolder` now keeps the slashes of a root (`user://`, `res://`, `/`, `C:/`) and turns `\` into `/`.
   - `ReportFolder.Unique` no longer doubles or drops a slash.
   - 6 new test cases.
2. **Major, untested state machine:** the report flow's decisions moved into Core `ReportFlow`: Begin, OnMessage, OnClipSaved, Abandon and ClipField. Tests cover both arrival orders, a foreign save path, one report at a time, only the first message counting, a failed clip, and abandoning with and without a message.
3. **Minor, close timer:** an earlier report's 2 s close timer could close a popup opened again for the next report. The popup now counts its `Open()` calls, and the timer closes only the popup it was started for.
   - gdUnit test `AnEarlierCloseTimerLeavesAReopenedPopupOpen`. With the guard removed, it fails (mutation checked).
4. **Minor, quit mid-save:** a message sent before the clip's save reported back was lost when the game quit. `ClipReporter._ExitTree` now writes it. The recorder child has left the tree first and waited for its save, so the `clip` line says whether the file got finished.
   - Demo `--quit-on-report`: the folder holds `clip.mp4` and `message.txt`, with `clip: clip.mp4 (finished while the game quit)`.
5. **Minor, demo:** the demo printed a second "saved at … clip.mp4" line for a report's clip and quit twice. It now ignores `ClipSaved` for paths it did not save itself. The report run prints one line.

**Pre-existing, not fixed:** after the recorder fails (ffmpeg died), the reporter still counts it as recording, and `Report()` saves the clip left in the ring. That clip is still useful (the last seconds before the failure). M3's playtest checks may want `IsRecording` to reflect the failure.

After the fixes: Core **733 passed**, gdUnit4 `~Clip` **8 passed**, build without warnings.

## Manual check
The user tested it in the demo on 2026-12-18, with keyboard and controller: everything works.
