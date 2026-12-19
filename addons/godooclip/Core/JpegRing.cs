using System;
using System.Collections.Generic;

namespace Godoodads.Clip.Core;

/// <summary>
/// Keeps the last seconds of JPEG frames in memory, keyed by the pacer's frame number (brief godooclip §4.6).
/// Every frame stands alone, so the ring trims frame by frame; there are no keyframes to cut at.
/// </summary>
/// <remarks>
/// A repeated frame (<see cref="Repeat"/>) shares the previous frame's array, so it costs no memory. Frame
/// numbers only grow. A gap (frames the pacer skipped) is kept as a gap and filled by
/// <see cref="Snapshot"/> with the frame before it, so the clip keeps its timing at a constant frame rate.
/// Arrays given to the ring must not be changed afterwards; snapshots share them.
/// Thread-safe: one thread may append while another takes snapshots.
/// </remarks>
public sealed class JpegRing
{
    readonly object _gate = new();
    readonly LinkedList<Entry> _entries = new();
    long _newest = -1;
    byte[] _last;
    long _bufferedBytes;

    /// <param name="lengthSeconds">Clip length the ring keeps, once enough has arrived.</param>
    /// <param name="fps">Frames per second of the frame numbers.</param>
    /// <param name="maxBytes">Safety cap: the oldest frames are dropped beyond it even if the clip gets shorter.</param>
    public JpegRing(double lengthSeconds, int fps, long maxBytes = 256L * 1024 * 1024)
    {
        if (!(lengthSeconds > 0)) throw new ArgumentOutOfRangeException(nameof(lengthSeconds));
        if (fps <= 0) throw new ArgumentOutOfRangeException(nameof(fps));
        if (maxBytes <= 0) throw new ArgumentOutOfRangeException(nameof(maxBytes));
        LengthSeconds = lengthSeconds;
        Fps = fps;
        MaxBytes = maxBytes;
        // The small margin keeps 0.7 s × 10 fps (6.999…) from rounding up to 8 frames.
        CapacityFrames = (int)Math.Ceiling(lengthSeconds * fps - 1e-9);
    }

    public double LengthSeconds { get; }
    public int Fps { get; }
    public long MaxBytes { get; }

    /// <summary>The most frames a snapshot holds: the clip length in frames, rounded up.</summary>
    public int CapacityFrames { get; }

    /// <summary>Bytes held, each array counted once however often it repeats.</summary>
    public long BufferedBytes { get { lock (_gate) return _bufferedBytes; } }

    /// <summary>Frame number of the first frame a snapshot would hold, or -1 while empty.</summary>
    public long FirstFrame { get { lock (_gate) return _entries.Count > 0 ? _entries.First.Value.Frame : -1; } }

    /// <summary>Frames a snapshot would hold, gaps included.</summary>
    public int FrameCount { get { lock (_gate) return SpanLocked(); } }

    public double BufferedSeconds => FrameCount / (double)Fps;

    /// <summary>Adds a freshly encoded frame. Throws when <paramref name="frame"/> is not after the newest.</summary>
    public void Append(long frame, byte[] jpeg)
    {
        if (jpeg == null || jpeg.Length == 0) throw new ArgumentException("Empty frame.", nameof(jpeg));
        lock (_gate)
        {
            CheckOrder(frame);
            _entries.AddLast(new Entry(frame, jpeg));
            // The newest array given again is a repeat: counting it twice would never be undone.
            if (!ReferenceEquals(jpeg, _last)) _bufferedBytes += jpeg.Length;
            _last = jpeg;
            _newest = frame;
            TrimLocked();
        }
    }

    /// <summary>
    /// Shows the previous frame again at <paramref name="frame"/>. Returns false (and stores nothing) while
    /// the ring has no frame yet. Throws when <paramref name="frame"/> is not after the newest.
    /// </summary>
    public bool Repeat(long frame)
    {
        lock (_gate)
        {
            if (_last == null) return false;
            CheckOrder(frame);
            _entries.AddLast(new Entry(frame, _last));
            _newest = frame;
            TrimLocked();
            return true;
        }
    }

    /// <summary>
    /// The buffered frames in order, one array per frame number from <paramref name="firstFrame"/> on; a gap
    /// repeats the frame before it. Empty (and firstFrame -1) while nothing is buffered. The arrays are shared.
    /// </summary>
    public byte[][] Snapshot(out long firstFrame)
    {
        lock (_gate)
        {
            if (_entries.Count == 0)
            {
                firstFrame = -1;
                return Array.Empty<byte[]>();
            }
            firstFrame = _entries.First.Value.Frame;
            var frames = new byte[SpanLocked()][];
            Entry previous = default;
            int i = 0;
            foreach (var entry in _entries)
            {
                if (i > 0)
                    for (long f = previous.Frame + 1; f < entry.Frame; f++) frames[i++] = previous.Jpeg;
                frames[i++] = entry.Jpeg;
                previous = entry;
            }
            return frames;
        }
    }

    /// <summary>Drops every frame. Frame numbers may start again from any value afterwards.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            _bufferedBytes = 0;
            _last = null;
            _newest = -1;
        }
    }

    void CheckOrder(long frame)
    {
        if (frame < 0) throw new ArgumentOutOfRangeException(nameof(frame));
        if (frame <= _newest)
            throw new ArgumentException($"Frame {frame} is not after the newest frame {_newest}.", nameof(frame));
    }

    int SpanLocked() => _entries.Count == 0 ? 0 : (int)(_newest - _entries.First.Value.Frame + 1);

    void TrimLocked()
    {
        long oldestKept = _newest - CapacityFrames + 1;
        // The head goes once the next frame starts the window (or the byte cap needs room); the newest stays.
        while (_entries.Count > 1
               && (_entries.First.Next.Value.Frame <= oldestKept || _bufferedBytes > MaxBytes))
            Drop();
        // Otherwise a head before the window still shows over the gap after it: it moves to the window's start.
        var head = _entries.First;
        if (head != null && head.Value.Frame < oldestKept)
            head.Value = head.Value with { Frame = oldestKept };
    }

    void Drop()
    {
        var dropped = _entries.First.Value;
        _entries.RemoveFirst();
        // Repeats sit right after their source, so an array leaves with the last entry that holds it.
        if (_entries.Count == 0 || !ReferenceEquals(_entries.First.Value.Jpeg, dropped.Jpeg))
            _bufferedBytes -= dropped.Jpeg.Length;
    }

    readonly record struct Entry(long Frame, byte[] Jpeg);
}
