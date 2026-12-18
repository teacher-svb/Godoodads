using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Godoodads.Clip.Core;

/// <summary>
/// The ffmpeg child process of the recorder (brief godooclip §4.2): a writer thread sends one frame from a
/// <see cref="FrameSlot{T}"/> per 1/fps tick of a monotonic clock to stdin, a reader thread appends stdout
/// to a <see cref="TsClipRing"/>, and stderr is kept as a short tail for error messages.
/// </summary>
/// <remarks>
/// Uses no engine objects, so it is tested in Core.Tests with stub executables. The clock starts at the
/// first frame put into the slot. <see cref="Stop"/> closes stdin, gives the process
/// <c>graceMs</c> to finish and kills it after that.
/// </remarks>
public sealed class FfmpegPipe
{
    const int StderrTailLines = 20;

    readonly string _executable;
    readonly IReadOnlyList<string> _arguments;
    readonly FrameSlot<CapturedFrame> _slot;
    readonly TsClipRing _ring;
    readonly FramePacer _pacer;
    readonly Queue<string> _stderrTail = new();

    Process _process;
    Thread _writer;
    Thread _reader;
    volatile bool _stopping;
    volatile bool _ended;
    bool _stopped;
    long _framesSent, _repeats, _skipped;

    public FfmpegPipe(string executable, IReadOnlyList<string> arguments, int fps, int maxCatchUp,
        FrameSlot<CapturedFrame> slot, TsClipRing ring)
    {
        _executable = executable ?? throw new ArgumentNullException(nameof(executable));
        _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        _slot = slot ?? throw new ArgumentNullException(nameof(slot));
        _ring = ring ?? throw new ArgumentNullException(nameof(ring));
        _pacer = new FramePacer(fps, maxCatchUp);
        // The catch-up cap is the clip length in frames; keep that plus a margin of delays.
        _delays = new float[maxCatchUp + 2 * fps];
    }

    /// <summary>True once the process closed its stdout: it exited or crashed.</summary>
    public bool HasEnded => _ended;
    public bool IsStopped => _stopped;
    public long FramesSent => Interlocked.Read(ref _framesSent);
    public long FramesRepeated => Interlocked.Read(ref _repeats);
    public long FramesSkipped => Interlocked.Read(ref _skipped);

    /// <summary>CPU time the process has used so far (all cores), or zero when it is not running.</summary>
    public TimeSpan ProcessorTime
    {
        get
        {
            try { return _process != null && !_stopped ? _process.TotalProcessorTime : TimeSpan.Zero; }
            catch (Exception) { return TimeSpan.Zero; }
        }
    }

    /// <summary>The process's peak resident memory in bytes, or zero when it is not running.</summary>
    public long PeakMemoryBytes
    {
        get
        {
            try
            {
                if (_process == null || _stopped) return 0;
                _process.Refresh();
                return _process.PeakWorkingSet64;
            }
            catch (Exception) { return 0; }
        }
    }

    // Written by the writer thread, read by others: doubles as long bits for atomic access.
    long _startSecondsBits = BitConverter.DoubleToInt64Bits(double.NaN);
    // Content delay per stream frame (frame % length): seconds from the readback request to the tick that
    // first sent the picture; NaN for repeats, which add no new picture.
    readonly float[] _delays;

    /// <summary>
    /// Clock time (<see cref="ClipClock.Now"/>) of frame 0, NaN before the first frame. Frame k of the stream
    /// was sent at this plus k / fps.
    /// </summary>
    public double StartSeconds => BitConverter.Int64BitsToDouble(Interlocked.Read(ref _startSecondsBits));

    /// <summary>
    /// Mean age of the new pictures in stream frames [<paramref name="fromFrame"/>, <paramref name="toFrame"/>]:
    /// from a frame's readback request to the tick that first sent it. Repeats are left out (they carry no
    /// new picture), and so is everything outside the range, so a freeze elsewhere in the session does not
    /// move it. Subtract it from a tick's time to get the time the picture showed in the game. NaN when the
    /// range holds no fresh frame or is older than the frames kept (about the clip length).
    /// </summary>
    public double MeanContentDelay(long fromFrame, long toFrame)
    {
        lock (_delays)
        {
            long sent = _pacer.Sent;
            long from = Math.Max(Math.Max(0, fromFrame), sent - _delays.Length);
            long to = Math.Min(toFrame, sent - 1);
            double sum = 0;
            int count = 0;
            for (long f = from; f <= to; f++)
            {
                float d = _delays[f % _delays.Length];
                if (float.IsNaN(d)) continue;
                sum += d;
                count++;
            }
            return count == 0 ? double.NaN : sum / count;
        }
    }

    // (first stream frame after the skip, ticks skipped so far): stream frames and clock ticks part after a skip.
    readonly List<(long Frame, long Skipped)> _skips = new();

    /// <summary>
    /// The clock tick that sent stream frame <paramref name="frame"/>: the frame number plus the ticks skipped
    /// before it (<see cref="FramePacer"/> skips after a stall longer than the clip). Its time is
    /// <see cref="StartSeconds"/> + tick / fps.
    /// </summary>
    public long TickOfFrame(long frame)
    {
        lock (_skips)
        {
            long skipped = 0;
            foreach (var (from, total) in _skips)
                if (frame >= from) skipped = total;
            return frame + skipped;
        }
    }

    /// <summary>The last stderr lines; complete once <see cref="Stop"/> has returned.</summary>
    public string StderrTail
    {
        get
        {
            lock (_stderrTail)
                return string.Join("\n", _stderrTail);
        }
    }

    /// <summary>Starts the process and both threads. False with <paramref name="error"/> when it cannot start.</summary>
    public bool Start(out string error)
    {
        if (_process != null) throw new InvalidOperationException("Already started.");
        var info = new ProcessStartInfo(_executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in _arguments)
            info.ArgumentList.Add(arg);
        try
        {
            _process = Process.Start(info);
        }
        catch (Exception e)
        {
            error = e.Message;
            return false;
        }
        if (_process == null)
        {
            error = "the process did not start";
            return false;
        }
        _process.ErrorDataReceived += OnStderr;
        _process.BeginErrorReadLine();
        _writer = new Thread(WriteLoop) { IsBackground = true, Name = "godooclip writer" };
        _reader = new Thread(ReadLoop) { IsBackground = true, Name = "godooclip reader" };
        _writer.Start();
        _reader.Start();
        error = null;
        return true;
    }

    /// <summary>
    /// Closes stdin, waits up to <paramref name="graceMs"/> for the process to exit, kills it after that,
    /// and waits for both threads and the stderr reader. Safe to call more than once.
    /// </summary>
    public void Stop(int graceMs = 2000)
    {
        if (_process == null || _stopped) return;
        _stopping = true;
        _writer.Join(1000);
        try
        {
            if (!_process.WaitForExit(graceMs))
                _process.Kill(entireProcessTree: true);
            // After the exit, the parameterless wait also waits for the async stderr reader to finish.
            if (_process.WaitForExit(2000))
                _process.WaitForExit();
        }
        catch (Exception) { }
        _writer.Join(1000);
        _reader.Join(1000);
        _process.Dispose();
        _stopped = true;
    }

    void WriteLoop()
    {
        var clock = new Stopwatch();
        double start = 0;
        CapturedFrame last = null;
        Stream stdin = _process.StandardInput.BaseStream;
        try
        {
            while (!_stopping)
            {
                if (last == null)
                {
                    last = _slot.Take();
                    if (last == null)
                    {
                        Thread.Sleep(2);
                        continue;
                    }
                    clock.Start();
                    start = ClipClock.Now;
                    Interlocked.Exchange(ref _startSecondsBits, BitConverter.DoubleToInt64Bits(start));
                }
                double t = clock.Elapsed.TotalSeconds;
                long skippedBefore = _pacer.Skipped;
                int due = _pacer.Due(t);
                if (_pacer.Skipped != skippedBefore)
                    lock (_skips) _skips.Add((_pacer.Sent, _pacer.Skipped));
                if (due == 0)
                {
                    int ms = (int)Math.Ceiling(_pacer.SecondsUntilNext(t) * 1000);
                    Thread.Sleep(Math.Clamp(ms, 1, 100));
                    continue;
                }
                // The very first frame counts as fresh: it was taken above.
                var fresh = _pacer.Sent == 0 ? last : _slot.Take();
                if (fresh != null) last = fresh;
                long firstTick = _pacer.Sent + _pacer.Skipped;
                int written = 0;
                long frame = _pacer.Sent;
                while (written < due && !_stopping)
                {
                    stdin.Write(last.Data, 0, last.Data.Length);
                    float delay = float.NaN;
                    if (written == 0 && fresh != null)
                        delay = (float)(start + firstTick / (double)_pacer.Fps - last.CaptureSeconds);
                    lock (_delays)
                        _delays[(frame + written) % _delays.Length] = delay;
                    written++;
                }
                lock (_delays)
                    _pacer.Record(written, fresh != null);
                stdin.Flush();
                Interlocked.Exchange(ref _framesSent, _pacer.Sent);
                Interlocked.Exchange(ref _repeats, _pacer.Repeats);
                Interlocked.Exchange(ref _skipped, _pacer.Skipped);
            }
        }
        catch (IOException) { } // the process closed the pipe; the reader sees the end
        catch (ObjectDisposedException) { }
        catch (InvalidOperationException) { }
        finally
        {
            try { stdin.Close(); } catch (Exception) { }
        }
    }

    void ReadLoop()
    {
        var buffer = new byte[64 * 1024];
        try
        {
            var stdout = _process.StandardOutput.BaseStream;
            int n;
            while ((n = stdout.Read(buffer, 0, buffer.Length)) > 0)
                _ring.Append(buffer.AsSpan(0, n));
        }
        catch (Exception) { }
        _ended = true;
    }

    void OnStderr(object sender, DataReceivedEventArgs e)
    {
        if (e.Data == null) return;
        lock (_stderrTail)
        {
            _stderrTail.Enqueue(e.Data);
            while (_stderrTail.Count > StderrTailLines) _stderrTail.Dequeue();
        }
    }

    /// <summary>
    /// The output of <c>ffmpeg -hide_banner -encoders</c>, or an empty string when it fails or takes longer
    /// than <paramref name="timeoutMs"/>.
    /// </summary>
    public static string ProbeEncoders(string executable, int timeoutMs = 5000)
    {
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.ArgumentList.Add("-hide_banner");
        info.ArgumentList.Add("-encoders");
        try
        {
            using var probe = Process.Start(info);
            if (probe == null) return "";
            var output = probe.StandardOutput.ReadToEndAsync();
            _ = probe.StandardError.ReadToEndAsync(); // drained so a chatty ffmpeg cannot block
            if (!probe.WaitForExit(timeoutMs))
            {
                probe.Kill(entireProcessTree: true);
                return "";
            }
            return output.Wait(1000) ? output.Result : "";
        }
        catch (Exception)
        {
            return "";
        }
    }
}
