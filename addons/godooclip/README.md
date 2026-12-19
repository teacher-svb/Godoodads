# godooclip

Playtest builds that keep the last ~30 seconds of gameplay in memory. When a tester presses a key, the clip is saved with its sound, and a small popup asks what happened. You get a folder with `clip.avi` and `message.txt`, ready to attach to a bug report.

godooclip is a **runtime** addon: the `Godooclip` autoload ships in your game. The game encodes the clip itself, as JPEG frames with Godot's own encoder, on a thread of its own. It records only in exports with the `playtest` feature tag; a release export records nothing.

**Requirements:**
- Godot 4.7 or later, the **.NET** edition, and the [.NET SDK](https://dotnet.microsoft.com/download) 8.0 or later.
- The **Forward+** or **Mobile** renderer, on a desktop platform. Tested on Linux; Windows and macOS should work but are not tested yet.
- Nothing else: no ffmpeg or other program is bundled or needed.

## Install

1. **Download** `godooclip-<version>.zip` from the [Releases page](https://github.com/teacher-svb/Godoodads/releases) and **extract it into your project's root folder**, next to `project.godot`.
2. **Create a C# solution** if your project has none: *Project → Tools → C# → Create C# solution*.
3. **Build** the project (the hammer icon, or `dotnet build`).
4. **Enable** **godooclip** in *Project → Project Settings → Plugins*. This adds the `Godooclip` autoload.
## Usage

1. **Start recording.** Recording is off by default. Either turn on *Project Settings → Godooclip → Enabled*, or call `StartRecording()` from your own code, for example a debug menu.
2. **Report.** Bind a key or button to `Report()`. The clip is cut at that moment, and the popup asks for a message:

```csharp
public override void _UnhandledInput(InputEvent e)
{
    if (e is InputEventKey { Pressed: true, Keycode: Key.F9 })
        ClipReporter.Instance.Report();
}
```

From GDScript, use the autoload name, with the C# method names: `Godooclip.Report()`.

### The report folder

Each report gets its own folder: `user://playtest/<yyyyMMdd_HHmmss>/`. It holds:
- `clip.avi`: MJPEG video and 16-bit PCM sound. VLC plays it.
- `message.txt`: the tester's message, then the time, project, version, OS and Godot version.

### API

`ClipReporter.Instance` in C#, or `Godooclip` in GDScript:

| Member | What it does |
|---|---|
| `StartRecording()`, `StopRecording()` | Start or stop the recorder. `StopRecording` returns Busy while a report is still saving. |
| `IsRecording`, `IsReporting` | State. `IsRecording` turns false when the recorder fails (for example when the encoder stops). |
| `Report()` | Save the clip and open the popup. Returns Unavailable while nothing records, Busy during a report. |
| `SendReport(message)` | Save the clip with your own message, without the popup (for your own UI). |
| `SetReportText(key, value)` | Add a `key: value` line to every `message.txt` (level, player position, build). An empty value removes it. |
| `PauseTree` | When on, the popup pauses the tree while it is open. |
| `ReportCollecting(folder)` | Signal: write extra files into the folder (a save game, a log) before `message.txt`. |
| `ReportSaved(folder, error)` | Signal: the report is complete. |
| `PopupOpened`, `PopupClosed` | Signals, for your own pause handling. |
| `RecordingFailed(message)` | Signal: the recorder stopped by itself. A report still saves what it recorded before, and `message.txt` gets a `recorder: stopped (…)` line. `StartRecording()` starts a new recorder. |

### The popup

- It works with keyboard and controller.
  - Ctrl+Enter sends the message.
  - Escape or B sends without a message; the clip is kept.
  - Down (or the d-pad) moves from the text box to the buttons.
- It runs while the tree is paused, and it uses the on-screen keyboard where the platform has one.

### Settings

All settings are under *Project Settings → Godooclip*:

| Setting | Default | |
|---|---|---|
| Enabled | off | Record from the start. Otherwise the game calls `StartRecording()`. |
| Clip Size | 854 × 480 | The video's size; the game is scaled down to it. |
| Fps | 20 | |
| Clip Seconds | 30 | |
| Record Audio | on | The Master bus. |
| Audio Seconds | −1 | −1: sound for the whole clip. N: only the last N seconds have sound. 0: no sound. |
| Report Folder | `user://playtest` | |
| Jpeg Quality | 0.75 | 0.1–1. Higher is sharper and bigger: about 11, 13.5 and 18 MB per 30 s at 0.6, 0.75 and 0.9. |
| Feature Tag | `playtest` | Only exports with this tag record. |

## Exporting a playtest build

1. In *Project → Export*, add a preset, or duplicate your release preset.
2. On its *Features* tab, set *Custom* to `playtest`.
3. Export. Nothing extra is copied: the recorder is part of the game's code.

- A preset without the tag records nothing: `StartRecording()` and *Enabled* do nothing there. Use it for release builds.
- Runs from the editor always may record.

## Licences

godooclip has no third-party code or programs. The JPEG encoder is part of Godot (libjpeg-turbo, under Godot's own licences), and saving JPEG frames in AVI with PCM sound needs no patent licence: the baseline JPEG patents have long expired.

## Demo

`demo/godooclip/clip_demo.tscn` in the Godoodads repository records from the start. Press F9 or the controller's Select button to report.

## Good to know

- **Cost:** about 0.1 ms per frame on the game's main thread. The JPEG encoder thread uses about 0.07 of a CPU core.
- **Memory and size:** the last 30 s take about 24 MB in memory: 12 MB of picture and 12 MB of sound (32 s of float stereo at 48 kHz). A save briefly needs another 12 MB. A 30 s clip at the default settings is about 18 MB: 12–13 MB of picture and 5 MB of sound.
- **Saving:** the clip is saved in the background, in well under 0.1 s.
- **Compatibility renderer:** recording turns itself off there, with a warning.
- **Master bus effects:** changing an effect on the Master bus while recording can shift the later sound by a few tens of milliseconds.
- **A crash loses the clip:** it is kept only in memory.
- **Bluetooth headphones:** the clip's sound is timed by when the player hears it, so with Bluetooth (about 150–200 ms of delay) it comes that much later than the picture, as it did for the player.
