using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Godoodads.Clip.Core;

namespace Godoodads.Clip;

/// <summary>
/// Keeps the last seconds of gameplay in memory and saves them on request (brief godooclip §4.1, §4.2).
/// Recording runs from <see cref="Node._Ready"/> until the node leaves the tree, also while the tree is
/// paused.
/// </summary>
/// <remarks>
/// A SubViewport at the clip size shows the root viewport's texture, so the GPU downscales and the HUD is
/// included. Its texture is read back asynchronously, paced by time at the fps setting, into a slot that keeps
/// only the newest frame. <see cref="FfmpegPipe"/> sends one frame per 1/fps tick of a monotonic clock to
/// ffmpeg's stdin (the newest frame, or the last one again), so video time follows real time, and keeps
/// ffmpeg's MPEG-TS output in a <see cref="TsClipRing"/>. The encoder probe and the ffmpeg start run on a
/// background task, so the game never waits for them. Under the Compatibility renderer there is no
/// RenderingDevice and the recorder turns itself off with one warning. In an exported build without the
/// feature tag <c>godooclip/feature_tag</c> (a release export) it starts nothing.
/// </remarks>
[GlobalClass]
public partial class ClipRecorder : Node
{
    const int MaxReadbacksInFlight = 4;

    sealed record StartResult(FfmpegPipe Pipe, ClipEncoder Encoder, string Error);

    /// <summary>
    /// A save started by <see cref="SaveClip"/> finished: <paramref name="error"/> is Ok, or why it failed
    /// (ffmpeg's messages go to the error log).
    /// </summary>
    [Signal]
    public delegate void ClipSavedEventHandler(string path, Error error);

    /// <summary>The recorder stopped by itself; <paramref name="message"/> says why (also <see cref="FailureMessage"/>).</summary>
    [Signal]
    public delegate void RecorderFailedEventHandler(string message);

    const int SaveTimeoutMs = 30000;

    SubViewport _viewport;
    RenderingDevice _rd;
    Rid _rdTexture;
    int _frameBytes;
    string _pixFmt;
    Callable _onData;

    string _ffmpegPath;
    ClipEncoder _encoder;
    Task<StartResult> _starting;
    FfmpegPipe _pipe;
    FrameSlot<CapturedFrame> _slot;
    // Request times of the readbacks in flight; callbacks arrive in request order.
    readonly System.Collections.Generic.Queue<double> _requestTimes = new();
    double _lastProcess = double.NaN;
    TsClipRing _ring;

    AudioEffectCapture _capture;
    PcmRing _audio;
    AudioClock _audioClock;
    AudioPull _pull;
    Task _saving;

    bool _failed;
    bool _stopped;
    double _nextRequestSeconds;
    int _inFlight;
    long _readbacks, _readbacksDropped, _requestTicks;

    /// <summary>The clip size in pixels, from <c>godooclip/clip_size</c>.</summary>
    public Vector2I ClipSize { get; private set; }
    /// <summary>Frames per second of the clip, from <c>godooclip/fps</c>.</summary>
    public int Fps { get; private set; }
    /// <summary>Clip length in seconds, from <c>godooclip/clip_seconds</c>.</summary>
    public double ClipSeconds { get; private set; }

    /// <summary>Seconds of audio at the end of a clip (<c>godooclip/audio_seconds</c>, capped at the clip length).</summary>
    public double AudioSeconds { get; private set; }

    /// <summary>
    /// Why the recorder stopped by itself (ffmpeg missing or ended, an unusable texture), or null. Once set,
    /// the recorder stays stopped; <see cref="SaveClip"/> still saves what it recorded before.
    /// </summary>
    public string FailureMessage { get; private set; }

    /// <summary>True while ffmpeg runs and frames are captured.</summary>
    public bool IsRecording => _pipe != null && !_stopped && !_failed;
    /// <summary>The ffmpeg encoder in use, or None.</summary>
    public ClipEncoder Encoder => _encoder;
    /// <summary>The rawvideo pix_fmt read from the captured texture, or null before the first frame.</summary>
    public string PixelFormat => _pixFmt;

    /// <summary>Seconds of video in the ring now.</summary>
    public double BufferedSeconds => _ring?.BufferedSeconds ?? 0;
    /// <summary>Frames written to ffmpeg, fresh and repeated.</summary>
    public long FramesSent => _pipe?.FramesSent ?? 0;
    /// <summary>Frames sent again because no new capture arrived in time (game below the fps setting).</summary>
    public long FramesRepeated => _pipe?.FramesRepeated ?? 0;
    /// <summary>Frames dropped after a stall longer than the clip (the pacer's catch-up cap).</summary>
    public long FramesSkipped => _pipe?.FramesSkipped ?? 0;
    /// <summary>CPU seconds ffmpeg has used so far (all cores; for measurements).</summary>
    public double FfmpegCpuSeconds => _pipe?.ProcessorTime.TotalSeconds ?? 0;
    /// <summary>ffmpeg's peak resident memory in bytes (for measurements).</summary>
    public long FfmpegPeakMemoryBytes => _pipe?.PeakMemoryBytes ?? 0;
    /// <summary>Captured frames that a newer one replaced before the writer sent them.</summary>
    public long FramesReplaced => _slot?.Replaced ?? 0;
    /// <summary>Readbacks requested.</summary>
    public long Readbacks => _readbacks;
    /// <summary>Readbacks not requested because <see cref="MaxReadbacksInFlight"/> were still pending.</summary>
    public long ReadbacksDropped => _readbacksDropped;
    /// <summary>True while audio from the Master bus is recorded (<c>godooclip/record_audio</c>).</summary>
    public bool IsRecordingAudio => _capture != null && !_stopped && !_failed;
    /// <summary>True while a save started by <see cref="SaveClip"/> runs.</summary>
    public bool IsSaving => _saving != null; // cleared when ClipSaved is emitted
    /// <summary>Mean main-thread time of one readback request, in milliseconds.</summary>
    public double MeanRequestMs => _readbacks == 0 ? 0 : _requestTicks * 1000.0 / Stopwatch.Frequency / _readbacks;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        // An exported build without the feature tag (a release export) records nothing, however the
        // recorder was added: the autoload or a node in a scene (brief godooclip §4.5).
        string tag = ProjectSettings.GetSetting(ClipSettings.FeatureTagKey, ClipSettings.DefaultFeatureTag).AsString();
        if (!ExportChoice.MayRecord(OS.HasFeature("editor"), tag, OS.HasFeature))
        {
            SetProcess(false);
            return;
        }
        _rd = RenderingServer.GetRenderingDevice();
        if (_rd == null)
        {
            // Headless runs (tests, servers) have no renderer to record: no warning there.
            if (DisplayServer.GetName() != "headless")
                GD.PushWarning("godooclip: ClipRecorder needs the Forward+ or Mobile renderer; " +
                    "it does not record under Compatibility.");
            SetProcess(false);
            return;
        }
        if (!RenderingServer.IsOnRenderThread())
        {
            // thread_model Separate (experimental in Godot): the texture calls work only on the render thread.
            GD.PushWarning("godooclip: ClipRecorder does not support the separate rendering thread " +
                "(rendering/driver/threads/thread_model); it does not record.");
            SetProcess(false);
            return;
        }

        ClipSize = ClipSettings.SanitizeSize(
            ProjectSettings.GetSetting(ClipSettings.ClipSizeKey, ClipSettings.DefaultClipSize).AsVector2I());
        Fps = ClipSettings.SanitizeFps(ProjectSettings.GetSetting(ClipSettings.FpsKey, ClipSettings.DefaultFps).AsInt32());
        ClipSeconds = ClipSettings.SanitizeSeconds(
            ProjectSettings.GetSetting(ClipSettings.ClipSecondsKey, ClipSettings.DefaultClipSeconds).AsDouble());

        string setting = ProjectSettings.GetSetting(ClipSettings.FfmpegPathKey, ClipSettings.DefaultFfmpegPath).AsString();
        if (setting.StartsWith("res://") || setting.StartsWith("user://"))
            setting = ProjectSettings.GlobalizePath(setting);
        _ffmpegPath = FfmpegArgs.Locate(setting, OS.GetExecutablePath().GetBaseDir(),
            System.Environment.GetEnvironmentVariable("PATH"), OS.GetName() == "Windows", File.Exists,
            out bool settingMissing);
        if (settingMissing && _ffmpegPath != null)
            GD.PushWarning($"godooclip: ffmpeg not found at '{setting}' ({ClipSettings.FfmpegPathKey}); " +
                $"using '{_ffmpegPath}'.");
        if (_ffmpegPath == null)
        {
            Fail(settingMissing
                ? $"godooclip: ffmpeg not found at '{setting}' ({ClipSettings.FfmpegPathKey}), next to the executable or on PATH; not recording."
                : "godooclip: ffmpeg was not found next to the executable or on PATH; not recording.");
            return;
        }

        _viewport = new SubViewport
        {
            Size = ClipSize,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        _viewport.AddChild(new TextureRect
        {
            Texture = GetTree().Root.GetTexture(),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Size = ClipSize,
        });
        AddChild(_viewport, false, InternalMode.Front);
        _onData = Callable.From<byte[]>(OnData);

        AudioSeconds = ClipSettings.SanitizeAudioSeconds(
            ProjectSettings.GetSetting(ClipSettings.AudioSecondsKey, ClipSettings.DefaultAudioSeconds).AsDouble(),
            ClipSeconds);
        if (AudioSeconds > 0
            && ProjectSettings.GetSetting(ClipSettings.RecordAudioKey, ClipSettings.DefaultRecordAudio).AsBool())
            StartAudio();
    }

    public override void _Process(double delta)
    {
        if (_failed || _stopped || _viewport == null) return;
        // The copy SubViewport renders before the root viewport, so it holds the picture the previous
        // frame's processing produced: that frame's time is the picture's time.
        double previousProcess = _lastProcess;
        _lastProcess = ClipClock.Now;
        if (double.IsNaN(previousProcess)) previousProcess = _lastProcess;
        PullAudio();

        if (_pipe == null)
        {
            if (_starting == null)
            {
                // The texture's format is known once the viewport has a render target; start ffmpeg then.
                TryBeginStart();
                return;
            }
            if (!_starting.IsCompleted) return;
            var result = _starting.Result;
            _starting = null;
            _encoder = result.Encoder;
            if (result.Error != null)
            {
                Fail(result.Error);
                return;
            }
            _pipe = result.Pipe;
            _nextRequestSeconds = 0;
        }

        if (_pipe.HasEnded)
        {
            Fail("godooclip: ffmpeg stopped unexpectedly; not recording.", withStderr: true);
            return;
        }

        double now = Time.GetTicksUsec() / 1e6;
        if (now < _nextRequestSeconds) return;
        double period = 1.0 / Fps;
        // Next request one period on; after a slow frame, one period from now (no burst to catch up:
        // the writer repeats frames to keep the count tied to time).
        _nextRequestSeconds += period;
        if (_nextRequestSeconds <= now) _nextRequestSeconds = now + period;
        if (_inFlight >= MaxReadbacksInFlight)
        {
            _readbacksDropped++;
            return;
        }
        long start = Stopwatch.GetTimestamp();
        _requestTimes.Enqueue(previousProcess);
        var err = _rd.TextureGetDataAsync(_rdTexture, 0, _onData);
        _requestTicks += Stopwatch.GetTimestamp() - start;
        if (err != Error.Ok)
        {
            Fail($"godooclip: texture readback failed ({err}); not recording.");
            return;
        }
        _inFlight++;
        _readbacks++;
    }

    public override void _ExitTree()
    {
        Stop();
        // Stop waits for a save only the first time it runs. After a failure it already ran, but a report
        // may have started a save since then (the rings stay): wait for that one too, so the reporter's
        // quit path sees the finished file (clp-m3-recorder-failure).
        _saving?.Wait(SaveTimeoutMs + 2000);
    }

    /// <summary>
    /// Starts saving the buffered clip to <paramref name="path"/> (res://, user:// or absolute; folders are
    /// created) and returns at once: <c>.mp4</c> gets the video and the Master bus audio, <c>.ts</c> the video
    /// only. <see cref="ClipSaved"/> follows on the main thread when the file is written.
    /// Returns <see cref="Error.Busy"/> while another save runs, <see cref="Error.Unavailable"/> while
    /// nothing is buffered and <see cref="Error.InvalidParameter"/> for any other extension; then no signal
    /// follows.
    /// </summary>
    public Error SaveClip(string path)
    {
        if (IsSaving) return Error.Busy;
        if (_ring == null || _ring.GopCount == 0) return Error.Unavailable;
        string target = ProjectSettings.GlobalizePath(path);
        string dir = target.GetBaseDir();
        if (!string.IsNullOrEmpty(dir))
        {
            var mk = DirAccess.MakeDirRecursiveAbsolute(dir);
            if (mk != Error.Ok && mk != Error.AlreadyExists) return mk;
        }
        bool mp4 = target.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);
        if (!mp4 && !target.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)) return Error.InvalidParameter;
        var job = new SaveJob(target, mp4, _ffmpegPath, _ring, _pipe, Fps, _audio, _audioClock);
        _saving = Task.Run(() =>
        {
            Error error;
            string log;
            try
            {
                error = job.Run(out log);
            }
            catch (Exception e)
            {
                error = Error.Failed;
                log = e.Message;
            }
            Callable.From(() => FinishSave(path, error, log)).CallDeferred();
        });
        return Error.Ok;
    }

    void FinishSave(string path, Error error, string log)
    {
        // Cleared before the signal, so a ClipSaved handler can start the next save at once.
        _saving = null;
        if (error != Error.Ok)
            GD.PushError($"godooclip: saving '{path}' failed ({error}). {log}");
        if (IsInstanceValid(this))
            EmitSignal(SignalName.ClipSaved, path, (int)error);
    }

    /// <summary>
    /// One save, on a background task. It reads the rings and the pipe's timing one after another, not as an
    /// atomic snapshot; the values it combines change by at most a frame in between.
    /// </summary>
    sealed record SaveJob(string Target, bool Mp4, string Ffmpeg, TsClipRing Ring, FfmpegPipe Pipe, int Fps,
        PcmRing Audio, AudioClock AudioClock)
    {
        public Error Run(out string log)
        {
            log = "";
            var video = Ring.Snapshot(out long startPts);
            if (video.Length == 0) return Error.Unavailable;
            if (!Mp4)
            {
                File.WriteAllBytes(Target, video);
                return Error.Ok;
            }
            string temp = Path.Combine(Path.GetTempPath(), $"godooclip-{Guid.NewGuid():N}.ts");
            try
            {
                File.WriteAllBytes(temp, video);
                byte[] pcm = Array.Empty<byte>();
                List<string> args;
                double start = double.NaN;
                if (Audio != null && AudioClock.HasAnchors && Pipe != null && !double.IsNaN(Pipe.StartSeconds))
                {
                    long first = ClipClock.FrameOfPts(Ring.FirstPts, startPts, Fps);
                    double delay = Pipe.MeanContentDelay(first, long.MaxValue);
                    if (double.IsNaN(delay)) delay = 0;
                    start = ClipClock.ShownAt(Pipe.StartSeconds, Pipe.TickOfFrame(first), Fps, delay);
                }
                if (!double.IsNaN(start))
                {
                    long from = AudioClock.IndexAt(start);
                    long count = Math.Max(0, Audio.TotalFrames - from);
                    var samples = Audio.Read(from, (int)Math.Min(count, int.MaxValue / 2));
                    pcm = System.Runtime.InteropServices.MemoryMarshal.AsBytes(samples.AsSpan()).ToArray();
                    args = FfmpegArgs.BuildMux(temp, Audio.SampleRate, Target);
                }
                else
                {
                    args = FfmpegArgs.BuildRemux(temp, Target);
                }
                int code = FfmpegRun.Run(Ffmpeg, args, pcm, SaveTimeoutMs, out log);
                return code == 0 ? Error.Ok : Error.Failed;
            }
            finally
            {
                try { File.Delete(temp); } catch (Exception) { }
            }
        }
    }

    // Audio: an AudioEffectCapture on the Master bus, pulled every frame into a PcmRing.
    void StartAudio()
    {
        int rate = (int)AudioServer.GetMixRate();
        if (rate <= 0) return;
        _capture = new AudioEffectCapture { BufferLength = 0.5f };
        AudioServer.AddBusEffect(0, _capture);
        _audio = new PcmRing(rate, ClipSettings.AudioRingSeconds(AudioSeconds, ClipSeconds));
        _audioClock = new AudioClock(rate, ClipSeconds + 2); // the fit spans the whole clip
        var capture = _capture;
        _pull = new AudioPull(capture.GetFramesAvailable, capture.GetBuffer, capture.GetDiscardedFrames);
    }

    void PullAudio()
    {
        if (_capture == null) return;
        // Buffered frames first, then the frames the effect discarded while full (a long freeze) as silence:
        // the mixer's order, so the index follows its count and every frame keeps its time.
        _pull.Drain(_audio);
        // Anchors are the time a frame is heard, as the video's are the time a picture is shown
        // (clp-m1-sync-check measured both). A mix renders a whole chunk at once, and a sound started before
        // it begins at the chunk's start, so the chunk's first frame (one chunk = time since + time to next
        // mix) is anchored at the mix time plus the driver's output latency.
        double since = AudioServer.GetTimeSinceLastMix();
        double chunk = since + AudioServer.GetTimeToNextMix();
        long chunkFrames = (long)Math.Round(chunk * _audioClock.SampleRate);
        if (_audio.TotalFrames >= chunkFrames)
            _audioClock.AddAnchor(_audio.TotalFrames - chunkFrames, ClipClock.Now - since + AudioServer.GetOutputLatency());
    }

    void StopAudio()
    {
        if (_capture == null) return;
        // By reference: the game may have added or removed effects on the bus since.
        for (int i = AudioServer.GetBusEffectCount(0) - 1; i >= 0; i--)
        {
            if (AudioServer.GetBusEffect(0, i) == _capture)
            {
                AudioServer.RemoveBusEffect(0, i);
                break;
            }
        }
        _capture = null;
    }

    void TryBeginStart()
    {
        var texture = _viewport.GetTexture();
        if (texture == null) return;
        _rdTexture = RenderingServer.TextureGetRdTexture(texture.GetRid());
        if (!_rdTexture.IsValid) return;

        var format = _rd.TextureGetFormat(_rdTexture);
        if (!PixelFormats.TryGet(format.Format, out _pixFmt, out int bpp))
        {
            Fail($"godooclip: the captured texture has format {format.Format}, which the recorder does not handle; not recording.");
            return;
        }
        if (format.Width != ClipSize.X || format.Height != ClipSize.Y)
            return; // not resized yet
        _frameBytes = ClipSize.X * ClipSize.Y * bpp;

        _slot = new FrameSlot<CapturedFrame>();
        _ring = new TsClipRing(ClipSeconds);
        string ffmpeg = _ffmpegPath, pixFmt = _pixFmt;
        int width = ClipSize.X, height = ClipSize.Y, fps = Fps;
        int maxCatchUp = Math.Max(1, (int)(Fps * ClipSeconds));
        var slot = _slot;
        var ring = _ring;
        _starting = Task.Run(() =>
        {
            var encoder = FfmpegArgs.ChooseEncoder(FfmpegPipe.ProbeEncoders(ffmpeg));
            if (encoder == ClipEncoder.None)
                return new StartResult(null, encoder,
                    $"godooclip: '{ffmpeg}' has neither libopenh264 nor libx264; not recording.");
            var pipe = new FfmpegPipe(ffmpeg, FfmpegArgs.Build(encoder, width, height, fps, pixFmt), fps,
                maxCatchUp, slot, ring);
            return pipe.Start(out string error)
                ? new StartResult(pipe, encoder, null)
                : new StartResult(null, encoder, $"godooclip: could not start ffmpeg ({error}); not recording.");
        });
    }

    void OnData(byte[] data)
    {
        _inFlight--;
        double requested = _requestTimes.Count > 0 ? _requestTimes.Dequeue() : ClipClock.Now;
        if (_stopped || _failed || _slot == null) return;
        if (data == null || data.Length != _frameBytes)
        {
            Fail($"godooclip: readback returned {data?.Length ?? 0} bytes, expected {_frameBytes}; not recording.");
            return;
        }
        _slot.Put(new CapturedFrame(data, requested));
    }

    /// <summary>
    /// Stops ffmpeg first, so the error can carry its complete stderr tail, then reports once: an error in
    /// the log, <see cref="FailureMessage"/> and <see cref="RecorderFailed"/>. The rings stay, so
    /// <see cref="SaveClip"/> still saves what was recorded before. Internal for tests.
    /// </summary>
    internal void Fail(string message, bool withStderr = false)
    {
        if (_failed) return;
        _failed = true;
        var pipe = _pipe;
        Stop();
        if (withStderr && pipe != null && pipe.StderrTail.Length > 0)
            message += "\n" + pipe.StderrTail;
        FailureMessage = message;
        GD.PushError(message);
        // Deferred: handlers run on the main thread after this frame's work, whoever called Fail.
        CallDeferred(GodotObject.MethodName.EmitSignal, SignalName.RecorderFailed, message);
    }

    /// <summary>Waits for a pending start, then stops ffmpeg (stdin closed, 2 s grace, then killed).</summary>
    void Stop()
    {
        if (_stopped) return;
        _stopped = true;
        SetProcess(false);
        StopAudio();
        // A save in progress finishes (the rings stay); give it time before the game quits. This also runs
        // from Fail on the main thread: if ffmpeg dies during a save, the game waits for the save (normally
        // under 1 s, at most the save timeout).
        _saving?.Wait(SaveTimeoutMs + 2000);
        if (_starting != null)
        {
            if (_starting.Wait(10000)) _pipe ??= _starting.Result.Pipe;
            _starting = null;
        }
        _pipe?.Stop();
    }
}
