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
    readonly FrameSlot<byte[]> _slot;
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
        FrameSlot<byte[]> slot, TsClipRing ring)
    {
        _executable = executable ?? throw new ArgumentNullException(nameof(executable));
        _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        _slot = slot ?? throw new ArgumentNullException(nameof(slot));
        _ring = ring ?? throw new ArgumentNullException(nameof(ring));
        _pacer = new FramePacer(fps, maxCatchUp);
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
        byte[] last = null;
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
                }
                double t = clock.Elapsed.TotalSeconds;
                int due = _pacer.Due(t);
                if (due == 0)
                {
                    int ms = (int)Math.Ceiling(_pacer.SecondsUntilNext(t) * 1000);
                    Thread.Sleep(Math.Clamp(ms, 1, 100));
                    continue;
                }
                // The very first frame counts as fresh: it was taken above.
                var fresh = _pacer.Sent == 0 ? last : _slot.Take();
                if (fresh != null) last = fresh;
                int written = 0;
                while (written < due && !_stopping)
                {
                    stdin.Write(last, 0, last.Length);
                    written++;
                }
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
