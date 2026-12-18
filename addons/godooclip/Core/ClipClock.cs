using System.Diagnostics;

namespace Godoodads.Clip.Core;

/// <summary>
/// The one clock that video ticks, capture times and audio anchors are measured on (brief godooclip §4.3):
/// <see cref="Stopwatch"/> seconds, monotonic and the same on every thread.
/// </summary>
public static class ClipClock
{
    public static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The number of the stream frame with <paramref name="pts"/>: frame 0 has <paramref name="firstPts"/>.</summary>
    public static long FrameOfPts(long firstPts, long pts, int fps) =>
        (long)System.Math.Round((pts - firstPts) * (double)fps / TsClipRing.PtsHz);

    /// <summary>
    /// The time the picture sent at clock tick <paramref name="tick"/> showed in the game: the writer's start
    /// plus tick / fps, minus the mean age of the new pictures in the clip
    /// (<see cref="FfmpegPipe.MeanContentDelay(long, long)"/>).
    /// The tick of a stream frame is <see cref="FfmpegPipe.TickOfFrame"/>.
    /// </summary>
    public static double ShownAt(double writerStart, long tick, int fps, double meanContentDelay) =>
        writerStart + tick / (double)fps - meanContentDelay;
}
