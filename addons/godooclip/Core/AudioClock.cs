using System;

namespace Godoodads.Clip.Core;

/// <summary>
/// Maps audio frame indices of a <see cref="PcmRing"/> to the recorder's clock in seconds (brief godooclip
/// §4.3), so a clip's audio can be cut at the time of its first video frame.
/// </summary>
/// <remarks>
/// Each pull of the capture buffer gives an anchor: the index one past the newest frame pulled, and the time
/// that frame was mixed (now minus the time since the last mix). Anchors jitter by about a mix chunk, and the
/// mixer's rate can differ from the nominal rate by a fraction of a percent (the Dummy driver mixes about
/// 0.3 % slow), which adds up to tens of milliseconds over a 30 s clip. So the anchors are collected in
/// buckets of a quarter second; each bucket keeps the median of its offsets (<c>time − index / rate</c>), and
/// a line through the buckets of the last <c>windowSeconds</c> (least squares, refitted once without the
/// buckets more than three median deviations off) gives offset and rate error. With fewer than
/// <see cref="MinBuckets"/> buckets, the median offset at the nominal rate is used. Thread-safe.
/// </remarks>
public sealed class AudioClock
{
    public const int MinBuckets = 8;
    const int BucketsPerSecond = 4;
    const int MaxPerBucket = 64;

    readonly object _gate = new();
    readonly long _bucketFrames;
    // Closed buckets: centre index and median offset, in a ring.
    readonly double[] _bucketIndex, _bucketOffset;
    int _bucketCount, _bucketNext;
    // The open bucket.
    readonly double[] _open = new double[MaxPerBucket];
    int _openCount;
    long _openStart = -1, _openLast;
    // The fit, refreshed lazily.
    bool _dirty = true;
    double _c, _d; // offset(i) = _c + _d * i

    public AudioClock(int sampleRate, double windowSeconds = 32)
    {
        if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        if (!(windowSeconds > 0)) throw new ArgumentOutOfRangeException(nameof(windowSeconds));
        SampleRate = sampleRate;
        _bucketFrames = Math.Max(1, sampleRate / BucketsPerSecond);
        int buckets = Math.Max(MinBuckets, (int)Math.Ceiling(windowSeconds * BucketsPerSecond));
        _bucketIndex = new double[buckets];
        _bucketOffset = new double[buckets];
    }

    public int SampleRate { get; }

    public bool HasAnchors { get { lock (_gate) return _bucketCount > 0 || _openCount > 0; } }

    /// <summary>Frame <paramref name="frameIndex"/> starts at <paramref name="seconds"/> on the recorder's clock.</summary>
    public void AddAnchor(long frameIndex, double seconds)
    {
        lock (_gate)
        {
            if (_openCount > 0 && frameIndex - _openStart >= _bucketFrames)
                CloseBucket();
            if (_openCount == 0) _openStart = frameIndex;
            if (_openCount < MaxPerBucket)
                _open[_openCount++] = seconds - frameIndex / (double)SampleRate;
            _openLast = frameIndex;
            _dirty = true;
        }
    }

    void CloseBucket()
    {
        _bucketIndex[_bucketNext] = (_openStart + _openLast) / 2.0;
        _bucketOffset[_bucketNext] = Median(_open, _openCount);
        _bucketNext = (_bucketNext + 1) % _bucketIndex.Length;
        _bucketCount = Math.Min(_bucketCount + 1, _bucketIndex.Length);
        _openCount = 0;
    }

    /// <summary>Seconds on the recorder's clock at <paramref name="frameIndex"/>.</summary>
    public double TimeOf(long frameIndex)
    {
        lock (_gate)
        {
            Fit();
            return frameIndex / (double)SampleRate + _c + _d * frameIndex;
        }
    }

    /// <summary>The frame index at <paramref name="seconds"/>, rounded to the nearest frame.</summary>
    public long IndexAt(double seconds)
    {
        lock (_gate)
        {
            Fit();
            return (long)Math.Round((seconds - _c) / (1.0 / SampleRate + _d));
        }
    }

    /// <summary>The mixer's rate relative to the nominal one, from the fit (1 when it runs exactly on time).</summary>
    public double RateRatio
    {
        get
        {
            lock (_gate)
            {
                Fit();
                return 1 / (1 + _d * SampleRate);
            }
        }
    }

    void Fit()
    {
        if (!_dirty) return;
        if (_bucketCount == 0 && _openCount == 0) throw new InvalidOperationException("No anchors yet.");
        _dirty = false;
        int n = _bucketCount;
        if (n < MinBuckets)
        {
            // Too little span for a rate: the median offset at the nominal rate.
            var all = new double[n + _openCount];
            Array.Copy(_bucketOffset, all, n); // only the first n are filled before the ring wraps
            Array.Copy(_open, 0, all, n, _openCount);
            _c = Median(all, all.Length);
            _d = 0;
            return;
        }
        var use = new bool[n];
        for (int i = 0; i < n; i++) use[i] = true;
        LineFit(use);
        var res = new double[n];
        for (int i = 0; i < n; i++)
            res[i] = Math.Abs(_bucketOffset[i] - (_c + _d * _bucketIndex[i]));
        double mad = Median((double[])res.Clone(), n);
        double limit = Math.Max(3 * mad, 0.002);
        int kept = 0;
        for (int i = 0; i < n; i++)
        {
            use[i] = res[i] <= limit;
            if (use[i]) kept++;
        }
        if (kept >= MinBuckets / 2 && kept < n)
            LineFit(use);
    }

    void LineFit(bool[] use)
    {
        double sx = 0, sy = 0, sxx = 0, sxy = 0;
        int m = 0;
        for (int i = 0; i < use.Length; i++)
        {
            if (!use[i]) continue;
            double x = _bucketIndex[i], y = _bucketOffset[i];
            sx += x; sy += y; sxx += x * x; sxy += x * y;
            m++;
        }
        double den = m * sxx - sx * sx;
        if (m < 2 || Math.Abs(den) < 1e-9)
        {
            _d = 0;
            _c = m == 0 ? 0 : sy / m;
            return;
        }
        _d = (m * sxy - sx * sy) / den;
        _c = (sy - _d * sx) / m;
    }

    static double Median(double[] values, int count)
    {
        if (count == 0) return 0;
        var sorted = new double[count];
        Array.Copy(values, sorted, count);
        Array.Sort(sorted);
        return count % 2 == 1 ? sorted[count / 2] : (sorted[count / 2 - 1] + sorted[count / 2]) / 2;
    }
}
