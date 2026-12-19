using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Godoodads.Clip.Core;

/// <summary>
/// Turns captured frames into a constant-rate stream of JPEG frames in a <see cref="JpegRing"/>
/// (brief godooclip §4.2, §4.6). A background thread sends one frame per 1/fps tick of a monotonic clock:
/// the newest capture, encoded, or else the previous frame again (a repeat costs no encode and no memory),
/// so video time follows real time.
/// </summary>
/// <remarks>
/// Frame k of the stream is ring frame k. After a stall longer than the pacer's catch-up cap the pacer skips
/// ticks: stream frames then part from clock ticks, which <see cref="TickOfFrame"/> maps back.
/// The encode function runs on the thread; when it throws, the thread ends and <see cref="Error"/> says why.
/// </remarks>
public sealed class PacedEncoder
{
    readonly FrameSlot<CapturedFrame> _slot;
    readonly JpegRing _ring;
    readonly FramePacer _pacer;
    readonly Func<CapturedFrame, byte[]> _encode;
    Thread _thread;
    volatile bool _stopping;
    volatile bool _ended;
    volatile string _error;
    bool _stopped;
    long _framesSent, _repeats, _skipped, _encodeTicks;

    // Written by the thread, read by others: doubles as long bits for atomic access.
    long _startSecondsBits = BitConverter.DoubleToInt64Bits(double.NaN);
    // Content delay per stream frame (frame % length): seconds from the readback request to the tick that
    // first sent the picture; NaN for repeats, which add no new picture.
    readonly float[] _delays;
    // (first stream frame after the skip, ticks skipped so far): stream frames and clock ticks part after a skip.
    readonly List<(long Frame, long Skipped)> _skips = new();

    /// <param name="encode">Encodes a capture to JPEG bytes (a new array each call); runs on the thread.</param>
    public PacedEncoder(int fps, int maxCatchUp, FrameSlot<CapturedFrame> slot, JpegRing ring,
        Func<CapturedFrame, byte[]> encode)
    {
        _slot = slot ?? throw new ArgumentNullException(nameof(slot));
        _ring = ring ?? throw new ArgumentNullException(nameof(ring));
        _encode = encode ?? throw new ArgumentNullException(nameof(encode));
        _pacer = new FramePacer(fps, maxCatchUp);
        // The catch-up cap is the clip length in frames; keep that plus a margin of delays.
        _delays = new float[maxCatchUp + 2 * fps];
    }

    /// <summary>True once the thread ended by itself: the encode function threw (see <see cref="Error"/>).</summary>
    public bool HasEnded => _ended;
    /// <summary>Why the thread ended by itself, or null.</summary>
    public string Error => _error;
    public bool IsStopped => _stopped;
    public long FramesSent => Interlocked.Read(ref _framesSent);
    public long FramesRepeated => Interlocked.Read(ref _repeats);
    public long FramesSkipped => Interlocked.Read(ref _skipped);
    /// <summary>Wall-clock seconds the thread spent encoding (one thread, so at most its CPU time).</summary>
    public double EncodeSeconds => Interlocked.Read(ref _encodeTicks) / (double)Stopwatch.Frequency;

    /// <summary>
    /// Clock time (<see cref="ClipClock.Now"/>) of frame 0, NaN before the first frame. Frame k of the stream
    /// was sent at this plus <see cref="TickOfFrame"/>(k) / fps.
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

    /// <summary>
    /// The clock tick that sent stream frame <paramref name="frame"/>: the frame number plus the ticks skipped
    /// before it. Its time is <see cref="StartSeconds"/> + tick / fps.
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

    /// <summary>Starts the thread. Throws when called twice.</summary>
    public void Start()
    {
        if (_thread != null) throw new InvalidOperationException("Already started.");
        _thread = new Thread(Loop) { IsBackground = true, Name = "godooclip encoder" };
        _thread.Start();
    }

    /// <summary>
    /// Stops the thread after its current frame and waits for it (up to <paramref name="timeoutMs"/>). Safe to
    /// call more than once, and before <see cref="Start"/>.
    /// </summary>
    public void Stop(int timeoutMs = 5000)
    {
        if (_stopped) return;
        _stopping = true;
        _thread?.Join(timeoutMs);
        _stopped = true;
    }

    void Loop()
    {
        var clock = new Stopwatch();
        double start = 0;
        CapturedFrame last = null;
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
                long frame = _pacer.Sent;
                if (fresh != null)
                {
                    long before = Stopwatch.GetTimestamp();
                    byte[] jpeg = _encode(fresh);
                    Interlocked.Add(ref _encodeTicks, Stopwatch.GetTimestamp() - before);
                    _ring.Append(frame, jpeg);
                }
                else
                {
                    _ring.Repeat(frame);
                }
                for (int i = 1; i < due; i++)
                    _ring.Repeat(frame + i);
                lock (_delays)
                {
                    for (int i = 0; i < due; i++)
                        _delays[(frame + i) % _delays.Length] = i == 0 && fresh != null
                            ? (float)(start + firstTick / (double)_pacer.Fps - fresh.CaptureSeconds)
                            : float.NaN;
                    _pacer.Record(due, fresh != null);
                }
                Interlocked.Exchange(ref _framesSent, _pacer.Sent);
                Interlocked.Exchange(ref _repeats, _pacer.Repeats);
                Interlocked.Exchange(ref _skipped, _pacer.Skipped);
            }
        }
        catch (Exception e)
        {
            _error = $"{e.GetType().Name}: {e.Message}";
            _ended = true;
        }
    }
}
