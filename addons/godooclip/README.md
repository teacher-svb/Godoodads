# godooclip

Playtest builds that keep the last ~30 seconds of gameplay in memory. When a tester presses a key, the clip is saved with its sound, and a small popup asks what happened. You get a folder with `clip.mp4` and `message.txt`, ready to attach to a bug report.

godooclip is a **runtime** addon: the `Godooclip` autoload ships in your game. A bundled ffmpeg program encodes the video, and it is copied only into exports with the `playtest` feature tag. A release export holds no ffmpeg and records nothing.

**Requirements:**
- Godot 4.7 or later, the **.NET** edition, and the [.NET SDK](https://dotnet.microsoft.com/download) 8.0 or later.
- The **Forward+** or **Mobile** renderer.
- Windows or Linux x86_64 for the bundled ffmpeg.
- Python 3.8 or later, once, to fetch ffmpeg.

## Install

1. **Download** `godooclip-<version>.zip` from the [Releases page](https://github.com/teacher-svb/Godoodads/releases) and **extract it into your project's root folder**, next to `project.godot`.
2. **Create a C# solution** if your project has none: *Project → Tools → C# → Create C# solution*.
3. **Build** the project (the hammer icon, or `dotnet build`).
4. **Enable** **godooclip** in *Project → Project Settings → Plugins*. This adds the `Godooclip` autoload.
5. **Fetch ffmpeg** in a terminal, in the project folder:

   ```bash
   python3 addons/godooclip/tools/fetch_ffmpeg.py
   ```

   - It downloads godooclip's own ffmpeg builds for Windows and Linux x86_64 and checks their checksums. Each is about 2 MB to download and about 6 MB unpacked.
   - The builds hold only the parts of FFmpeg that godooclip uses, plus the openh264 encoder. `addons/godooclip/tools/ffmpeg-build/` builds them; `--build` runs that build on your machine with Docker instead of downloading.
   - It unpacks them into `addons/godooclip/ffmpeg/`. That folder holds a `.gdignore` and a `.gitignore`, so Godot doesn't import it and git doesn't commit it.
   - `python3 addons/godooclip/tools/fetch_ffmpeg.py linux64` fetches only one platform.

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
- `clip.mp4`: H.264 video and AAC sound.
- `message.txt`: the tester's message, then the time, project, version, OS and Godot version.

### API

`ClipReporter.Instance` in C#, or `Godooclip` in GDScript:

| Member | What it does |
|---|---|
| `StartRecording()`, `StopRecording()` | Start or stop the recorder. `StopRecording` returns Busy while a report is still saving. |
| `IsRecording`, `IsReporting` | State. `IsRecording` turns false when the recorder fails (for example when ffmpeg ends). |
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
| Ffmpeg Path | empty | Empty: next to the executable, then PATH. |
| Feature Tag | `playtest` | Exports with this tag get ffmpeg and record. |

## Exporting a playtest build

1. In *Project → Export*, add a preset for Windows or Linux, or duplicate your release preset.
2. On its *Features* tab, set *Custom* to `playtest`.
3. Export. Next to the executable you get `ffmpeg` (or `ffmpeg.exe`), `ffmpeg-LICENSE.txt` and `ffmpeg-NOTICE.txt`.

**Other presets:**
- A preset without the tag gets none of these files, and the build records nothing: `StartRecording()` and *Enabled* do nothing there.
- If ffmpeg wasn't fetched, the export log shows an error with the fetch command.
- A Linux build exported from Windows loses ffmpeg's execute bit. Run `chmod +x ffmpeg` on the Linux machine.

**In the editor:**
- Runs from the editor always may record. They use the ffmpeg on your PATH.
- To try the bundled build, set *Ffmpeg Path* to `res://addons/godooclip/ffmpeg/linux64/ffmpeg` (or `win64/ffmpeg.exe`).
- Clear it again before exporting. An exported build doesn't find that path, so it warns and then uses the copy next to its executable.

## Licences and patents

- ffmpeg is LGPL v3 and runs as a separate program; godooclip doesn't link to it.
  - `ffmpeg-LICENSE.txt` holds the licences of everything built into it: FFmpeg (LGPL v3 and GPL v3, plus the headers of its files under other terms), openh264 (BSD-2) and the compiler runtimes.
  - `ffmpeg-NOTICE.txt` names the versions and links to the source code.
  - Keep both files next to the executable when you hand out a build.
- **H.264 patents:**
  - The bundled build compiles the openh264 encoder from source. Cisco's patent licence covers only the openh264 binaries Cisco distributes itself, so it doesn't cover this build.
  - Use playtest builds for a small group of testers, never for a public release.
- Windows SmartScreen or an antivirus may warn about an unsigned `ffmpeg.exe` that comes with a game.

## Demo

`demo/godooclip/clip_demo.tscn` in the Godoodads repository records from the start. Press F9 or the controller's Select button to report.

## Good to know

- **Cost:** about 0.05 ms per frame on the game's side. ffmpeg runs as its own process, on its own CPU core. A 30 s clip at the default settings is about 3 MB.
- **Saving:** the clip is saved in the background, in about 0.1 s.
- **Compatibility renderer:** recording turns itself off there, with a warning.
- **Master bus effects:** changing an effect on the Master bus while recording can shift the later sound by a few tens of milliseconds.
- **A crash loses the clip:** it is kept only in memory.
