# Changelog

All notable changes to godooclip are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [1.0.0] - Unreleased

First release. godooclip is a **runtime** addon for playtest builds: its `Godooclip` autoload ships in your game.

### Added
- **Recorder:**
  - Keeps the last 30 s of gameplay in memory: a downscaled copy of the game's picture, encoded to JPEG frames by Godot's own encoder on a background thread.
  - Saves `.avi` files (MJPEG with 16-bit PCM sound) that VLC plays. Recording needs no ffmpeg.
  - It needs the Forward+ or Mobile renderer.
- **Sound:**
  - The Master bus is recorded into the clip, in sync with the picture within a frame on average.
  - Audio Seconds keeps sound for only the clip's last seconds.
- **Reports:**
  - `Report()` saves the clip into its own folder and opens a popup for the tester's message. `SendReport(message)` does the same for your own UI.
  - The folder holds `clip.avi` and `message.txt`, with time, project, version, OS and Godot version.
  - Extra files and lines can be added through `ReportCollecting` and `SetReportText`.
- **Popup:** works with keyboard and controller, while the tree is paused, and with the on-screen keyboard.
- **Recording is off by default.** Turn on Enabled, or call `StartRecording()`.
- **A failed recorder** (for example, the encoder stopped) turns `IsRecording` off and emits `RecordingFailed`. Reports still save what it recorded before and name the failure in `message.txt`, and `StartRecording()` starts a new one.
- **Playtest exports:**
  - Presets with the `playtest` feature tag get ffmpeg, its licence and a notice next to the executable.
  - Other exports get none of these files and record nothing.
- **`tools/fetch_ffmpeg.py`:** downloads godooclip's own minimal ffmpeg for Windows and Linux x86_64 (about 6 MB each, LGPL v3, with openh264), checked by sha256, with every licence it needs.
- **`tools/ffmpeg-build/`:** builds that ffmpeg reproducibly in Docker.
- **Settings:** Enabled, Clip Size, Fps, Clip Seconds, Record Audio, Audio Seconds, Report Folder, Jpeg Quality, Ffmpeg Path, Feature Tag.
