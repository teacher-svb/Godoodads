using System;

namespace Godoodads.Clip.Core;

/// <summary>
/// Ties the number of frames sent to ffmpeg to a clock (brief godooclip §4.2). ffmpeg stamps rawvideo
/// frames from their count, so exactly one frame must go out per 1/fps tick: the newest captured frame,
/// or the previous one again. Frame <c>n</c> is due at <c>n / fps</c> seconds after the start.
/// </summary>
/// <remarks>
/// After a stall (a blocked pipe, a debugger break) the pacer asks for all missed frames as repeats, up to
/// <see cref="MaxCatchUp"/>; beyond that the missed frames are skipped and counted, because a ring of
/// nothing but repeats is useless and writing them would take ffmpeg seconds. Not thread-safe: the writer
/// thread owns it.
/// </remarks>
public sealed class FramePacer
{
    public FramePacer(int fps, int maxCatchUp)
    {
        if (fps <= 0) throw new ArgumentOutOfRangeException(nameof(fps));
        if (maxCatchUp <= 0) throw new ArgumentOutOfRangeException(nameof(maxCatchUp));
        Fps = fps;
        MaxCatchUp = maxCatchUp;
    }

    public int Fps { get; }
    public int MaxCatchUp { get; }

    /// <summary>Frames handed out so far, fresh and repeated (equals ffmpeg's frame count).</summary>
    public long Sent { get; private set; }
    /// <summary>Frames sent again because no new one had arrived in time.</summary>
    public long Repeats { get; private set; }
    /// <summary>Due frames dropped after a stall longer than <see cref="MaxCatchUp"/> frames.</summary>
    public long Skipped { get; private set; }

    // Frames skipped shift the schedule, so "due" counts from this offset.
    long _offset;

    /// <summary>How many frames are due at <paramref name="elapsedSeconds"/> since the start.</summary>
    public int Due(double elapsedSeconds)
    {
        long target = (long)Math.Floor(elapsedSeconds * Fps) + 1 - _offset;
        long due = target - Sent;
        if (due <= 0) return 0;
        if (due > MaxCatchUp)
        {
            long drop = due - MaxCatchUp;
            Skipped += drop;
            _offset += drop;
            due = MaxCatchUp;
        }
        return (int)due;
    }

    /// <summary>Records <paramref name="count"/> frames sent; the first is new when <paramref name="fresh"/>.</summary>
    public void Record(int count, bool fresh)
    {
        if (count <= 0) return;
        Sent += count;
        Repeats += fresh ? count - 1 : count;
    }

    /// <summary>Seconds until the next frame is due, from <paramref name="elapsedSeconds"/>.</summary>
    public double SecondsUntilNext(double elapsedSeconds)
    {
        double next = (Sent + _offset) / (double)Fps;
        return Math.Max(0, next - elapsedSeconds);
    }
}
