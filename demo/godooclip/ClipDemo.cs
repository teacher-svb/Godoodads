using System;
using Godot;
using Godoodads.Clip;

namespace Godoodads.Demo.Clip;

/// <summary>
/// godooclip demo (brief godooclip §4.1, §8): moving shapes, a large timer to compare a clip's span with
/// real time, and the recorder's stats. F9 saves a clip to <c>user://clips/</c>, F2 switches
/// <c>Engine.MaxFps</c> between 20 and unlimited.
/// </summary>
/// <remarks>
/// For unattended checks, user arguments after <c>--</c>: <c>--max-fps=N</c>, <c>--save-after=S</c>
/// (save once after S seconds) and <c>--quit</c> (quit after that save). The saved path is printed.
/// </remarks>
public partial class ClipDemo : Node3D
{
    [Export] public ClipRecorder Recorder { get; set; }
    [Export] public Label TimerLabel { get; set; }
    [Export] public Label StatsLabel { get; set; }

    ulong _startUsec;
    double _saveAfter = -1;
    bool _quitAfterSave;
    double _frameMsAverage;

    public override void _Ready()
    {
        _startUsec = Time.GetTicksUsec();
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--max-fps=")) Engine.MaxFps = arg["--max-fps=".Length..].ToInt();
            else if (arg.StartsWith("--save-after=")) _saveAfter = arg["--save-after=".Length..].ToFloat();
            else if (arg == "--quit") _quitAfterSave = true;
        }
    }

    public override void _Process(double delta)
    {
        double seconds = (Time.GetTicksUsec() - _startUsec) / 1e6;
        TimerLabel.Text = seconds.ToString("0.00");
        _frameMsAverage = _frameMsAverage * 0.95 + delta * 1000 * 0.05;

        foreach (var child in GetNode("Shapes").GetChildren())
            if (child is Node3D shape)
                shape.Rotation = new Vector3((float)seconds * 0.7f, (float)seconds * (1 + shape.GetIndex() * 0.3f), 0);

        var r = Recorder;
        StatsLabel.Text = r == null ? "" :
            $"recording {r.IsRecording}  {r.Encoder} {r.PixelFormat}  {r.ClipSize.X}x{r.ClipSize.Y}@{r.Fps}\n" +
            $"buffered {r.BufferedSeconds:0.0} s  sent {r.FramesSent}  repeated {r.FramesRepeated}  " +
            $"replaced {r.FramesReplaced}  skipped {r.FramesSkipped}\n" +
            $"readbacks {r.Readbacks} dropped {r.ReadbacksDropped}  request {r.MeanRequestMs:0.000} ms  " +
            $"frame {_frameMsAverage:0.0} ms  max fps {Engine.MaxFps}\n" +
            "F9 save clip   F2 max fps 20 / unlimited";

        if (_saveAfter >= 0 && seconds >= _saveAfter)
        {
            _saveAfter = -1;
            Save();
            if (_quitAfterSave) GetTree().Quit();
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F9) Save();
        else if (key.Keycode == Key.F2) Engine.MaxFps = Engine.MaxFps == 20 ? 0 : 20;
    }

    void Save()
    {
        string path = $"user://clips/clip_{DateTime.Now:yyyyMMdd_HHmmss}.ts";
        var err = Recorder.SaveClip(path);
        double seconds = (Time.GetTicksUsec() - _startUsec) / 1e6;
        GD.Print($"godooclip demo: save at {seconds:0.00} s -> {ProjectSettings.GlobalizePath(path)}: {err}; " +
            $"sent {Recorder.FramesSent} repeated {Recorder.FramesRepeated} replaced {Recorder.FramesReplaced} " +
            $"skipped {Recorder.FramesSkipped} readbacks {Recorder.Readbacks} dropped {Recorder.ReadbacksDropped} " +
            $"request {Recorder.MeanRequestMs:0.000} ms frame {_frameMsAverage:0.0} ms");
    }
}
