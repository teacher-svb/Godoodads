using System;

namespace Godoodads.Clip.Core;

/// <summary>
/// Maps audio frame indices of a <see cref="PcmRing"/> to the recorder's clock in seconds (brief godooclip
/// §4.3), so a clip's audio can be cut at the time of its first video frame.
/// </summary>
/// <remarks>
/// Each pull of the capture buffer gives an anchor: the index one past the newest frame pulled, and the time
/// that frame was mixed (now minus the time since the last mix). Godot mixes in chunks and the anchor time
/// jitters by up to one chunk, so the offset <c>time − index / rate</c> is the median of the recent anchors.
/// Using only recent anchors also follows the slow drift between the audio clock and the recorder's clock.
/// Thread-safe.
/// </remarks>
public sealed class AudioClock
{
    readonly object _gate = new();
    readonly double[] _offsets;
    readonly double[] _sorted;
    int _count, _next;

    public AudioClock(int sampleRate, int window = 63)
    {
        if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        if (window <= 0) throw new ArgumentOutOfRangeException(nameof(window));
        SampleRate = sampleRate;
        _offsets = new double[window];
        _sorted = new double[window];
    }

    public int SampleRate { get; }

    public bool HasAnchors { get { lock (_gate) return _count > 0; } }

    /// <summary>Frame <paramref name="frameIndex"/> starts at <paramref name="seconds"/> on the recorder's clock.</summary>
    public void AddAnchor(long frameIndex, double seconds)
    {
        lock (_gate)
        {
            _offsets[_next] = seconds - frameIndex / (double)SampleRate;
            _next = (_next + 1) % _offsets.Length;
            _count = Math.Min(_count + 1, _offsets.Length);
        }
    }

    /// <summary>Seconds on the recorder's clock at index 0 (the median of the recent anchors).</summary>
    public double Offset
    {
        get
        {
            lock (_gate)
            {
                if (_count == 0) throw new InvalidOperationException("No anchors yet.");
                Array.Copy(_offsets, _sorted, _count);
                Array.Sort(_sorted, 0, _count);
                return _count % 2 == 1
                    ? _sorted[_count / 2]
                    : (_sorted[_count / 2 - 1] + _sorted[_count / 2]) / 2;
            }
        }
    }

    public double TimeOf(long frameIndex) => Offset + frameIndex / (double)SampleRate;

    /// <summary>The frame index at <paramref name="seconds"/>, rounded to the nearest frame.</summary>
    public long IndexAt(double seconds) => (long)Math.Round((seconds - Offset) * SampleRate);
}
