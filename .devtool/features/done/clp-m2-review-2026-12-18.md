---
id: "clp-m2-review-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:30:00.000Z"
modified: "2026-12-18T21:52:10.000Z"
completedAt: "2026-12-18T21:52:10.000Z"
labels: ["v1.0.0", "m2", "review"]
order: "c5"
---
# CLP M2: review

Board review of M2 (`clp-m2-save-popup`).
The board tries a report in the demo and moves this card to `done`. *(Scope grew: M2 also holds the `godooclip/enabled` switch, added on board request.)*

## Review checklist for the board
1. **Settings:** Project Settings → General → Godooclip shows Enabled (off) and Report Folder (`user://playtest`), next to the M0/M1 settings.
2. **Off by default:** run another demo of this project. No ffmpeg process starts, and `Godooclip.Report()` returns Unavailable.
3. **Report:** open `demo/godooclip/clip_demo.tscn`, press **F6**, wait 10 s or more, then press **F9** or controller Select. The popup opens with the cursor in the text box; send a message.
4. **Folder:** `~/.local/share/godot/app_userdata/Godoodads/playtest/<time>/` holds `clip.mp4` and `message.txt`.
5. **Keys:** Ctrl+Enter sends, Escape/B sends without a message, the d-pad leaves the text box.
6. Optional, Windows: steps 3–4.
7. **Decide:** the open points below, before M3 starts.

Steps 3–5 were tested by the board on 2026-12-18 (`clp-m2-save-popup`, manual check).

## Summary
- **Cards:** `clp-m2-save-popup` (done), with the added switch `godooclip/enabled`.
- **Built:**
  - The autoload `Godooclip` (`ClipReporter`): `Report()`, `SendReport(message)`, `SetReportText(key, value)`, `StartRecording()`/`StopRecording()`, `IsRecording`, `IsReporting`, `PauseTree`.
  - Signals `ReportCollecting(folder)` (the extra-file hook), `ReportSaved(folder, error)`, `PopupOpened`, `PopupClosed`.
  - `ClipReportPopup`: a code-built CanvasLayer that works with keyboard and controller, and uses the virtual keyboard where the platform has one.
  - Core `ReportFolder`, `ReportText`, `ReportFlow`; settings `enabled` (default off) and `report_folder`.
  - The plugin adds and removes the autoload.
  - The demo uses the autoload: F9 or Select opens the popup; new args `--report-after`, `--report-message`, `--quit-on-report` and `--screenshot`.
- **Acceptance (brief §8, M2):** "One call gives a report folder with the `.mp4` and the message; the popup works with keyboard and controller."
  - **Met:** a nested-kwin run saved `clip.mp4` (h264 11.85 s + aac 11.84 s) and `message.txt` 0.09 s after the call.
  - The board checked keyboard and controller by hand.
- **Review:** stern-reviewer, changes requested; two major findings and three minor, all fixed:
  - `report_folder` roots were broken.
  - The report state machine had no tests; it moved to Core `ReportFlow`, with tests.
  - A close timer could close the next report's popup.
  - The message was lost when the game quit mid-save.
  - The demo printed a duplicate line.
- **Tests (2026-12-18):** Core **733**, gdUnit4 `~Clip` **8**, build without warnings.

## Open points for the board
- **Recorder failure (decided 2026-12-18: fix in M3, card `clp-m3-recorder-failure`):** this predates M2. After ffmpeg dies, `IsRecording` stays true, and `Report()` saves the clip left in the ring.
- **Not verified:** `PauseTree`, the virtual keyboard, Windows.
- **README section:** planned for M3's release card.
- **Still open from M0/M1:**
  - H.264 patents (needed by M3).
  - GC p99 cost (`clp-idea-readback-gc`).
  - Repeated frames (`clp-idea-capture-phase`).
  - openh264 untested.
  - WASAPI and speaker latency unmeasured.
  - Master-bus effect skew (`clp-idea-audio-gap-fill`).

- Board approved M2 on 2026-12-18.
