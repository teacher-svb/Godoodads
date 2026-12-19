using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Godot;
using Godoodads.Clip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooclip §4.3: the audio ring and the shared clock.
public class ClipPcmRingTests
{
    static Vector2[] Frames(int from, int count) =>
        Enumerable.Range(from, count).Select(i => new Vector2(i, -i)).ToArray();

    [Fact]
    public void ReadsBackWhatWasAppendedWithAbsoluteIndices()
    {
        var ring = new PcmRing(10, 1); // 10 frames
        ring.Append(Frames(0, 4));
        ring.Append(Frames(4, 3));
        Assert.Equal(7, ring.TotalFrames);
        Assert.Equal(0, ring.OldestFrame);
        Assert.Equal(new float[] { 2, -2, 3, -3, 4, -4 }, ring.Read(2, 3));
    }

    [Fact]
    public void KeepsOnlyTheNewestFramesAndPadsTheRestWithSilence()
    {
        var ring = new PcmRing(10, 1);
        ring.Append(Frames(0, 25));
        Assert.Equal(25, ring.TotalFrames);
        Assert.Equal(15, ring.OldestFrame);
        // 13, 14 are gone, 15..24 held, 25, 26 not recorded yet.
        Assert.Equal(new float[] { 0, 0, 0, 0, 15, -15, 16, -16 }, ring.Read(13, 4));
        Assert.Equal(new float[] { 24, -24, 0, 0, 0, 0 }, ring.Read(24, 3));
        Assert.Equal(new float[] { 0, 0, 0, 0 }, ring.Read(-5, 2));
    }

    [Fact]
    public void AnAppendLongerThanTheRingKeepsItsTail()
    {
        var ring = new PcmRing(4, 1);
        ring.Append(Frames(0, 9));
        Assert.Equal(9, ring.TotalFrames);
        Assert.Equal(new float[] { 5, -5, 6, -6, 7, -7, 8, -8 }, ring.Read(5, 4));
    }

    [Fact]
    public void SilenceKeepsTheIndexOnTheMixerCount()
    {
        var ring = new PcmRing(10, 1);
        ring.Append(Frames(0, 3));
        ring.AppendSilence(4); // frames 3..6 discarded by the capture effect
        ring.Append(Frames(7, 2));
        Assert.Equal(9, ring.TotalFrames);
        Assert.Equal(new float[] { 2, -2, 0, 0, 0, 0, 0, 0, 0, 0, 7, -7 }, ring.Read(2, 6));
    }

    [Fact]
    public void SilenceLongerThanTheRingClearsIt()
    {
        var ring = new PcmRing(4, 1);
        ring.Append(Frames(0, 4));
        ring.AppendSilence(1000);
        Assert.Equal(1004, ring.TotalFrames);
        Assert.Equal(1000, ring.OldestFrame);
        Assert.Equal(new float[8], ring.Read(1000, 4));
        ring.Append(Frames(1004, 1));
        Assert.Equal(new float[] { 0, 0, 1004, -1004 }, ring.Read(1003, 2));
    }

    [Fact]
    public void PullAppendsBufferedFramesBeforeTheDiscardedOnes()
    {
        // A freeze: the effect buffered frames 0..2 (the oldest), then discarded 5 newer ones.
        int available = 3;
        long discarded = 10; // counter before the pull starts
        var pull = new AudioPull(() => available, n => Frames(0, n), () => discarded);
        discarded = 15;
        var ring = new PcmRing(100, 1);
        Assert.Equal(8, pull.Drain(ring));
        Assert.Equal(8, ring.TotalFrames);
        Assert.Equal(new float[] { 0, 0, 1, -1, 2, -2, 0, 0, 0, 0 }, ring.Read(0, 5));
        // Nothing new: nothing added.
        available = 0;
        Assert.Equal(0, pull.Drain(ring));
        // A counter that went back (effect re-created) is taken as the new start, not as a gap.
        discarded = 2;
        Assert.Equal(0, pull.Drain(ring));
        discarded = 4;
        Assert.Equal(2, pull.Drain(ring));
    }

    [Fact]
    public void ClearStartsOver()
    {
        var ring = new PcmRing(4, 1);
        ring.Append(Frames(0, 3));
        ring.Clear();
        Assert.Equal(0, ring.TotalFrames);
        Assert.Equal(new float[2], ring.Read(0, 1));
    }
}

public class ClipAudioClockTests
{
    // Anchors every pull (~1/60 s) for the given seconds: the mixer runs at rate·ratio, anchors jitter by up
    // to a mix chunk and one in 50 is far off (a hitch between the pull and the clock read).
    static AudioClock Feed(int rate, double ratio, double seconds, double offset, int seed = 1)
    {
        var clock = new AudioClock(rate);
        var random = new Random(seed);
        for (double t = 0; t < seconds; t += 1.0 / 60)
        {
            long index = (long)(t * rate * ratio);
            double jitter = random.NextDouble() * 0.012 - 0.006;
            if (random.Next(50) == 0) jitter += 0.2;
            clock.AddAnchor(index, offset + t + jitter);
        }
        return clock;
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(0.997)] // the Dummy driver mixes about 0.3 % slow
    [InlineData(1.0005)]
    public void FitFollowsTheMixerRateOverTheClip(double ratio)
    {
        var clock = Feed(48000, ratio, 30, 100);
        // Frame i is mixed at 100 + i / (48000 · ratio): within 5 ms over the whole clip.
        foreach (double t in new[] { 1.0, 10, 20, 29.5 })
        {
            long i = (long)(t * 48000 * ratio);
            Assert.InRange(clock.TimeOf(i) - (100 + t), -0.005, 0.005);
            Assert.InRange(clock.IndexAt(100 + t) - i, -240, 240);
        }
        Assert.InRange(clock.RateRatio - ratio, -1e-4, 1e-4);
    }

    [Fact]
    public void FewAnchorsUseTheMedianAtTheNominalRate()
    {
        var clock = new AudioClock(48000);
        double[] jitter = { 0.002, -0.004, 0.001, 0.300, -0.001 };
        for (int i = 0; i < jitter.Length; i++)
            clock.AddAnchor(4800L * i, 100 + i * 0.1 + jitter[i]); // fewer than 8 buckets
        Assert.Equal(100.001 + 1.5, clock.TimeOf(72000), 9);
        Assert.Equal(48000 * 2 + 48, clock.IndexAt(102.002));
        Assert.Equal(1.0, clock.RateRatio, 9);
    }

    [Fact]
    public void OnlyTheWindowCounts()
    {
        var clock = new AudioClock(1000, windowSeconds: 4);
        for (int i = 0; i < 40; i++) clock.AddAnchor(i * 100, 10 + i * 0.1);       // 4 s on time
        for (int i = 40; i < 120; i++) clock.AddAnchor(i * 100, 10.5 + i * 0.1);   // then the clock slipped 0.5 s
        Assert.Equal(10.5 + 11, clock.TimeOf(11000), 3);
    }

    [Fact]
    public void NoAnchorsNoTime()
    {
        var clock = new AudioClock(48000);
        Assert.False(clock.HasAnchors);
        Assert.Throws<InvalidOperationException>(() => clock.TimeOf(0));
    }

    [Fact]
    public void ClipClockMapsTicksToShownTime()
    {
        // Tick 40 at 20 fps is 2 s after the start; content was 0.08 s old on average.
        Assert.Equal(1000 + 2 - 0.08, ClipClock.ShownAt(1000, 40, 20, 0.08), 9);
    }
}
