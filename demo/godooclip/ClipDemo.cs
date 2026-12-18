using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Godoodads.Clip;

namespace Godoodads.Demo.Clip;

/// <summary>
/// godooclip demo (brief godooclip §4.1, §8): moving shapes, a large timer to compare a clip's span with
/// real time, and the recorder's stats. The recorder is the <c>Godooclip</c> autoload's. F9 or the
/// controller's Select opens the report popup (brief §4.4), F2 switches <c>Engine.MaxFps</c> between 20 and
/// unlimited.
/// </summary>
/// <remarks>
/// For unattended checks, user arguments after <c>--</c>:
/// <c>--max-fps=N</c>; <c>--save-after=S</c> (save a clip to <c>user://clips/</c> once after S seconds) and
/// <c>--quit</c> (quit after that save or report); <c>--report-after=S</c> with <c>--report-message=M</c>
/// (a report without the popup) or without it (the popup opens); <c>--screenshot=S,PATH</c> (save the
/// window as PNG after S seconds); <c>--quit-on-report</c> (quit in the frame of the report, mid-save); <c>--load=N</c> (N extra spinning cubes, as in the research of brief §10); <c>--no-recorder</c>
/// (do not start the recorder, for the baseline); <c>--measure=W,S</c> (vsync off, then after W seconds of warm-up
/// collect S seconds of frame times and print one <c>godooclip measure:</c> line; quits afterwards unless a
/// later save is pending). The saved path is printed.
/// </remarks>
public partial class ClipDemo : Node3D
{
    public ClipRecorder Recorder { get; set; }
    ClipReporter _reporter;
    double _reportAfter = -1;
    string _ownSavePath;
    bool _quitOnReport; // quit in the frame of the report, while its clip is still being saved // the save --save-after started (reports save through the reporter)
    double _screenshotAt = -1;
    string _screenshotPath;
    string _reportMessage;
    [Export] public Label TimerLabel { get; set; }
    [Export] public Label StatsLabel { get; set; }

    ulong _startUsec;
    AudioStreamPlayer _tick;
    long _lastTickSecond = -1;

    // --sync-test: a white flash and a 1 kHz beep start in the same frame every SyncPeriod seconds.
    const double SyncPeriod = 1.5, SyncLength = 0.1;
    bool _syncTest;
    long _lastSyncEvent = -1;
    ColorRect _flash;
    AudioStreamPlayer _beep;
    double _busChurnAt = -1;
    ulong _lastFrameUsec;
    double _saveAfter = -1;
    bool _quitAfterSave;
    double _frameMsAverage;
    Node3D _load;
    readonly List<Node3D> _cubes = new(); // cached: GetChildren() each frame would allocate and skew the GC numbers

    double _measureFrom = -1, _measureTo = -1;
    readonly List<double> _frameMs = new();
    double _renderCpuMsSum, _renderGpuMsSum;
    int[] _gcAtStart;
    TimeSpan _gcPauseAtStart;
    double _ffmpegCpuAtStart;

    public override void _Ready()
    {
        _startUsec = Time.GetTicksUsec();
        _tick = new AudioStreamPlayer { Stream = MakeTick(), VolumeDb = -6 };
        AddChild(_tick);
        _reporter = ClipReporter.Instance;
        bool record = !OS.GetCmdlineUserArgs().Contains("--no-recorder");
        // godooclip/enabled is off in this project (the other demos record nothing): the demo starts it.
        if (record) _reporter?.StartRecording();
        Recorder = _reporter?.Recorder;
        if (_reporter == null) GD.PushWarning("godooclip demo: the Godooclip autoload is missing (enable the plugin).");
        Recorder?.Connect(ClipRecorder.SignalName.ClipSaved, Callable.From<string, Error>(OnClipSaved));
        _reporter?.Connect(ClipReporter.SignalName.ReportSaved, Callable.From<string, Error>(OnReportSaved));
        _lastFrameUsec = _startUsec;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--max-fps=")) Engine.MaxFps = arg["--max-fps=".Length..].ToInt();
            else if (arg == "--sync-test") StartSyncTest();
            else if (arg == "--quiet-output")
                // The capture effect runs before the bus volume: recorded at full level, silent speakers.
                AudioServer.SetBusVolumeDb(0, -80);
            else if (arg.StartsWith("--bus-churn=")) _busChurnAt = arg["--bus-churn=".Length..].ToFloat();
            else if (arg.StartsWith("--save-after=")) _saveAfter = arg["--save-after=".Length..].ToFloat();
            else if (arg == "--quit") _quitAfterSave = true;
            else if (arg.StartsWith("--report-after=")) _reportAfter = arg["--report-after=".Length..].ToFloat();
            else if (arg.StartsWith("--report-message=")) _reportMessage = arg["--report-message=".Length..];
            else if (arg == "--quit-on-report") _quitOnReport = true;
            else if (arg.StartsWith("--screenshot="))
            {
                // --screenshot=S,PATH: saves the window as PNG after S seconds (popup checks in a nested KWin).
                var parts = arg["--screenshot=".Length..].Split(',', 2);
                _screenshotAt = parts[0].ToFloat();
                _screenshotPath = parts[1];
            }
            else if (arg.StartsWith("--load=")) AddLoad(arg["--load=".Length..].ToInt());
            else if (arg == "--no-recorder")
            {
                // Never started (the baseline of brief §8): no capture, no ffmpeg.
                Recorder = null;
            }
            else if (arg.StartsWith("--measure="))
            {
                var parts = arg["--measure=".Length..].Split(',');
                _measureFrom = parts[0].ToFloat();
                _measureTo = _measureFrom + parts[1].ToFloat();
                DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
            }
        }
    }

    // Spinning cubes in a grid, each its own MeshInstance3D (one draw call each), as in the research.
    void AddLoad(int count)
    {
        _load = new Node3D { Name = "Load", Position = new Vector3(0, -1.5f, -6) };
        AddChild(_load);
        var mesh = new BoxMesh { Size = Vector3.One * 0.12f };
        int side = (int)Math.Ceiling(Math.Sqrt(count));
        for (int i = 0; i < count; i++)
        {
            var cube = new MeshInstance3D
            {
                Mesh = mesh,
                Position = new Vector3((i % side - side / 2f) * 0.25f, 0, (i / side - side / 2f) * 0.25f),
            };
            _load.AddChild(cube);
            _cubes.Add(cube);
        }
    }

    public override void _Process(double delta)
    {
        ulong nowUsec = Time.GetTicksUsec();
        double seconds = (nowUsec - _startUsec) / 1e6;
        double frameMs = (nowUsec - _lastFrameUsec) / 1000.0;
        _lastFrameUsec = nowUsec;
        TimerLabel.Text = seconds.ToString("0.00");
        if (_syncTest)
            SyncTest(seconds);
        if (_busChurnAt >= 0 && seconds >= _busChurnAt)
        {
            // The game adds and removes an effect on Master: the recorder's capture must keep its timing.
            _busChurnAt = -1;
            AudioServer.AddBusEffect(0, new AudioEffectAmplify());
            AudioServer.RemoveBusEffect(0, AudioServer.GetBusEffectCount(0) - 1);
            GD.Print($"godooclip demo: bus churn at {seconds:0.00} s");
        }
        if (!_syncTest && (long)seconds != _lastTickSecond)
        {
            _lastTickSecond = (long)seconds;
            _tick.Play();
        }
        _frameMsAverage = _frameMsAverage * 0.95 + delta * 1000 * 0.05;

        foreach (var child in GetNode("Shapes").GetChildren())
            if (child is Node3D shape)
                shape.Rotation = new Vector3((float)seconds * 0.7f, (float)seconds * (1 + shape.GetIndex() * 0.3f), 0);
        if (_load != null)
        {
            _load.Rotation = new Vector3(0, (float)seconds * 0.2f, 0);
            foreach (var cube in _cubes)
                cube.RotateY((float)delta);
        }

        Measure(seconds, frameMs);

        var r = Recorder;
        StatsLabel.Text = r == null ? "recorder off" :
            $"recording {r.IsRecording}  {r.Encoder} {r.PixelFormat}  {r.ClipSize.X}x{r.ClipSize.Y}@{r.Fps}\n" +
            $"buffered {r.BufferedSeconds:0.0} s  sent {r.FramesSent}  repeated {r.FramesRepeated}  " +
            $"replaced {r.FramesReplaced}  skipped {r.FramesSkipped}\n" +
            $"readbacks {r.Readbacks} dropped {r.ReadbacksDropped}  request {r.MeanRequestMs:0.000} ms  " +
            $"frame {_frameMsAverage:0.0} ms  max fps {Engine.MaxFps}\n" +
            "F9 / Select report   F2 max fps 20 / unlimited";

        if (_saveAfter >= 0 && seconds >= _saveAfter)
        {
            _saveAfter = -1;
            Save();
            // Quits when ClipSaved arrives (OnClipSaved), so the save can finish.
        }
        if (_screenshotAt >= 0 && seconds >= _screenshotAt)
        {
            _screenshotAt = -1;
            var err = GetViewport().GetTexture().GetImage().SavePng(_screenshotPath);
            GD.Print($"godooclip demo: screenshot -> {_screenshotPath}: {err}");
            if (_quitAfterSave && _reportAfter < 0 && _saveAfter < 0) GetTree().Quit();
        }
        if (_reportAfter >= 0 && seconds >= _reportAfter)
        {
            _reportAfter = -1;
            Report(_reportMessage);
        }
    }

    void Measure(double seconds, double frameMs)
    {
        if (_measureFrom < 0 || seconds < _measureFrom) return;
        if (_gcAtStart == null)
        {
            _gcAtStart = new[] { GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2) };
            _gcPauseAtStart = GC.GetTotalPauseDuration();
            _ffmpegCpuAtStart = Recorder?.FfmpegCpuSeconds ?? 0;
            return; // the first frame's interval started before the window
        }
        if (seconds < _measureTo)
        {
            _frameMs.Add(frameMs);
            var vp = GetViewport().GetViewportRid();
            _renderCpuMsSum += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp);
            _renderGpuMsSum += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp);
            return;
        }

        double window = seconds - _measureFrom;
        int n = _frameMs.Count;
        _frameMs.Sort();
        double P(double q) => _frameMs[Math.Min(n - 1, (int)Math.Floor(q * (n - 1) + 0.5))];
        var r = Recorder;
        double ffmpegCpu = r == null ? 0 : (r.FfmpegCpuSeconds - _ffmpegCpuAtStart) / window;
        var inv = CultureInfo.InvariantCulture;
        GD.Print(string.Format(inv,
            "godooclip measure: recorder={0} load={1} frames={2} median={3:0.00} p95={4:0.00} p99={5:0.00} max={6:0.00} " +
            "render_cpu={7:0.00} render_gpu={8:0.00} gc0={9} gc1={10} gc2={11} gc_pause_ms={12:0.0} " +
            "ffmpeg_cores={13:0.000} ffmpeg_peak_mb={14:0} sent={15} repeated={16} replaced={17} dropped={18} request_ms={19:0.000}",
            r != null, _cubes.Count, n, P(0.5), P(0.95), P(0.99), _frameMs[n - 1],
            _renderCpuMsSum / n, _renderGpuMsSum / n,
            GC.CollectionCount(0) - _gcAtStart[0], GC.CollectionCount(1) - _gcAtStart[1],
            GC.CollectionCount(2) - _gcAtStart[2], (GC.GetTotalPauseDuration() - _gcPauseAtStart).TotalMilliseconds,
            ffmpegCpu, (r?.FfmpegPeakMemoryBytes ?? 0) / 1048576.0,
            r?.FramesSent ?? 0, r?.FramesRepeated ?? 0, r?.FramesReplaced ?? 0, r?.ReadbacksDropped ?? 0,
            r?.MeanRequestMs ?? 0));
        _measureFrom = -1;
        if (_saveAfter < 0) GetTree().Quit();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Back })
            Report(null);
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F9) Report(null);
        else if (key.Keycode == Key.F2) Engine.MaxFps = Engine.MaxFps == 20 ? 0 : 20;
    }

    void Save()
    {
        if (Recorder == null) return;
        string path = $"user://clips/clip_{DateTime.Now:yyyyMMdd_HHmmss}.mp4";
        var err = Recorder.SaveClip(path);
        _ownSavePath = err == Error.Ok ? path : null;
        double seconds = (Time.GetTicksUsec() - _startUsec) / 1e6;
        GD.Print($"godooclip demo: save at {seconds:0.00} s -> {ProjectSettings.GlobalizePath(path)}: {err}; " +
            $"sent {Recorder.FramesSent} repeated {Recorder.FramesRepeated} replaced {Recorder.FramesReplaced} " +
            $"skipped {Recorder.FramesSkipped} readbacks {Recorder.Readbacks} dropped {Recorder.ReadbacksDropped} " +
            $"request {Recorder.MeanRequestMs:0.000} ms frame {_frameMsAverage:0.0} ms");
        if (err != Error.Ok && _quitAfterSave) GetTree().Quit();
    }

    void Report(string message)
    {
        if (_reporter == null) return;
        var err = message == null ? _reporter.Report() : _reporter.SendReport(message);
        double seconds = (Time.GetTicksUsec() - _startUsec) / 1e6;
        GD.Print($"godooclip demo: report at {seconds:0.00} s: {err}");
        if (_quitOnReport) GetTree().Quit();
        if (err != Error.Ok && _quitAfterSave) GetTree().Quit();
    }

    void OnReportSaved(string folder, Error error)
    {
        double seconds = (Time.GetTicksUsec() - _startUsec) / 1e6;
        GD.Print($"godooclip demo: report saved at {seconds:0.00} s -> {ProjectSettings.GlobalizePath(folder)}: {error}");
        if (_quitAfterSave) GetTree().Quit();
    }

    void OnClipSaved(string path, Error error)
    {
        if (path != _ownSavePath) return; // a report's clip: OnReportSaved follows
        _ownSavePath = null;
        double seconds = (Time.GetTicksUsec() - _startUsec) / 1e6;
        GD.Print($"godooclip demo: saved at {seconds:0.00} s -> {ProjectSettings.GlobalizePath(path)}: {error}");
        if (_quitAfterSave) GetTree().Quit();
    }

    void StartSyncTest()
    {
        _syncTest = true;
        var layer = new CanvasLayer { Layer = 10 };
        AddChild(layer);
        _flash = new ColorRect { Color = Colors.White, Visible = false };
        _flash.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_flash);
        _beep = new AudioStreamPlayer { Stream = MakeTone(1000, SyncLength) };
        AddChild(_beep);
    }

    // Event k starts at 1 s + k · SyncPeriod: the flash shows from this frame on and the beep is started in
    // the same frame, as a game would with a hit effect and its sound.
    void SyncTest(double seconds)
    {
        long k = (long)Math.Floor((seconds - 1) / SyncPeriod);
        if (k >= 0 && k != _lastSyncEvent)
        {
            _lastSyncEvent = k;
            _flash.Visible = true;
            _beep.Play();
        }
        if (k >= 0 && seconds - 1 - k * SyncPeriod >= SyncLength)
            _flash.Visible = false;
    }

    static AudioStreamWav MakeTone(double hz, double length)
    {
        const int rate = 44100;
        int n = (int)(rate * length);
        var data = new byte[n * 2];
        for (int i = 0; i < n; i++)
        {
            short v = (short)(Math.Sin(2 * Math.PI * hz * i / rate) * 0.5 * short.MaxValue);
            data[2 * i] = (byte)v;
            data[2 * i + 1] = (byte)(v >> 8);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
    }

    // A 25 ms click at 1.5 kHz, played on every whole second of the timer: a saved clip can be checked by
    // ear against the timer.
    static AudioStreamWav MakeTick()
    {
        const int rate = 44100;
        int n = rate * 25 / 1000;
        var data = new byte[n * 2];
        for (int i = 0; i < n; i++)
        {
            double envelope = 1 - i / (double)n;
            short v = (short)(Math.Sin(2 * Math.PI * 1500 * i / rate) * envelope * 0.6 * short.MaxValue);
            data[2 * i] = (byte)v;
            data[2 * i + 1] = (byte)(v >> 8);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
    }
}
