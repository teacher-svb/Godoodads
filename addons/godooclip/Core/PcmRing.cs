using System;
using Godot;

namespace Godoodads.Clip.Core;

/// <summary>
/// The last seconds of stereo audio from the Master bus (brief godooclip §4.3), as frames of two floats.
/// Every frame has an absolute index (frames appended since the start), so a clip can ask for an exact range
/// by time through <see cref="AudioClock"/>. Thread-safe: the main thread appends, a save task reads.
/// </summary>
public sealed class PcmRing
{
    readonly object _gate = new();
    readonly float[] _samples; // interleaved left, right
    long _total;

    public PcmRing(int sampleRate, double seconds)
    {
        if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        if (!(seconds > 0)) throw new ArgumentOutOfRangeException(nameof(seconds));
        SampleRate = sampleRate;
        CapacityFrames = checked((int)Math.Ceiling(sampleRate * seconds));
        _samples = new float[CapacityFrames * 2];
    }

    public int SampleRate { get; }
    public int CapacityFrames { get; }

    /// <summary>Frames appended since the start; the index one past the newest frame.</summary>
    public long TotalFrames { get { lock (_gate) return _total; } }

    /// <summary>Index of the oldest frame still held.</summary>
    public long OldestFrame { get { lock (_gate) return Math.Max(0, _total - CapacityFrames); } }

    public void Append(ReadOnlySpan<Vector2> frames)
    {
        lock (_gate)
        {
            // Only the last CapacityFrames of a long append can survive.
            int skip = Math.Max(0, frames.Length - CapacityFrames);
            _total += skip;
            for (int i = skip; i < frames.Length; i++)
            {
                int at = (int)(_total % CapacityFrames) * 2;
                _samples[at] = frames[i].X;
                _samples[at + 1] = frames[i].Y;
                _total++;
            }
        }
    }

    /// <summary>
    /// Advances the index by <paramref name="frames"/> of silence: the frames the capture effect discarded
    /// while its buffer was full (a long freeze). The index then keeps following the mixer's own frame count
    /// (pushed + discarded), so <see cref="AudioClock"/> maps the audio before the gap to the right time.
    /// </summary>
    public void AppendSilence(long frames)
    {
        if (frames < 0) throw new ArgumentOutOfRangeException(nameof(frames));
        lock (_gate)
        {
            long write = Math.Min(frames, CapacityFrames);
            _total += frames - write;
            for (long i = 0; i < write; i++)
            {
                int at = (int)(_total % CapacityFrames) * 2;
                _samples[at] = 0;
                _samples[at + 1] = 0;
                _total++;
            }
        }
    }

    /// <summary>
    /// Frames [<paramref name="from"/>, <paramref name="from"/> + <paramref name="count"/>) interleaved; frames
    /// not held (too old, not yet recorded, or negative indices) are silence.
    /// </summary>
    public float[] Read(long from, int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        var result = new float[count * 2];
        lock (_gate)
        {
            long oldest = Math.Max(0, _total - CapacityFrames);
            long start = Math.Max(from, oldest);
            long end = Math.Min(from + count, _total);
            for (long i = start; i < end; i++)
            {
                int at = (int)(i % CapacityFrames) * 2;
                int to = (int)(i - from) * 2;
                result[to] = _samples[at];
                result[to + 1] = _samples[at + 1];
            }
        }
        return result;
    }

    public void Clear()
    {
        lock (_gate) _total = 0;
    }
}
