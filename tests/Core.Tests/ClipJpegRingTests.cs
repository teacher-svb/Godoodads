using System;
using System.Linq;
using Godoodads.Clip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooclip §4.6: the JPEG ring keeps the last seconds frame by frame, keyed by the pacer's frame numbers.
public class ClipJpegRingTests
{
    static byte[] Jpeg(int id, int size = 10) => Enumerable.Repeat((byte)id, size).ToArray();

    [Fact]
    public void KeepsTheClipLengthInFrames()
    {
        var ring = new JpegRing(1.0, 4);                 // 4 frames
        for (int f = 0; f < 10; f++) ring.Append(f, Jpeg(f));
        var frames = ring.Snapshot(out long first);
        Assert.Equal(6, first);
        Assert.Equal(new[] { 6, 7, 8, 9 }, frames.Select(j => (int)j[0]));
        Assert.Equal(4, ring.FrameCount);
        Assert.Equal(1.0, ring.BufferedSeconds);
        Assert.Equal(40, ring.BufferedBytes);
    }

    [Fact]
    public void CapacityRoundsUp()
    {
        Assert.Equal(30, new JpegRing(1.5, 20).CapacityFrames);
        Assert.Equal(31, new JpegRing(1.51, 20).CapacityFrames);
        Assert.Equal(7, new JpegRing(0.7, 10).CapacityFrames);   // 0.7 × 10 is 6.999… in floating point
    }

    [Fact]
    public void TheNewestArrayAppendedAgainCountsOnce()
    {
        var ring = new JpegRing(0.5, 4);                 // 2 frames
        var a = Jpeg(1, 100);
        ring.Append(0, a);
        ring.Append(1, a);
        Assert.Equal(100, ring.BufferedBytes);
        ring.Append(2, Jpeg(2, 30));
        ring.Append(3, Jpeg(3, 7));
        Assert.Equal(37, ring.BufferedBytes);
    }

    [Fact]
    public void RepeatsShareTheArrayAndCountItOnce()
    {
        var ring = new JpegRing(10, 1);
        Assert.False(ring.Repeat(0));                    // nothing to repeat yet
        Assert.Equal(-1, ring.FirstFrame);
        var a = Jpeg(1, 100);
        ring.Append(0, a);
        Assert.True(ring.Repeat(1));
        Assert.True(ring.Repeat(2));
        ring.Append(3, Jpeg(2, 50));
        var frames = ring.Snapshot(out _);
        Assert.Same(a, frames[0]);
        Assert.Same(a, frames[2]);
        Assert.Equal(150, ring.BufferedBytes);
    }

    [Fact]
    public void BytesLeaveWithTheLastFrameThatHoldsThem()
    {
        var ring = new JpegRing(0.5, 4);                 // 2 frames
        ring.Append(0, Jpeg(1, 100));
        ring.Repeat(1);
        ring.Append(2, Jpeg(2, 30));                     // frame 0 leaves; its array is still held by frame 1
        Assert.Equal(130, ring.BufferedBytes);
        ring.Append(3, Jpeg(3, 7));                      // frame 1 leaves too
        Assert.Equal(37, ring.BufferedBytes);
    }

    [Fact]
    public void TheByteCapDropsTheOldestButKeepsTheNewest()
    {
        var ring = new JpegRing(100, 1, maxBytes: 25);
        ring.Append(0, Jpeg(0));
        ring.Append(1, Jpeg(1));
        ring.Append(2, Jpeg(2));
        Assert.Equal(1, ring.FirstFrame);
        Assert.Equal(20, ring.BufferedBytes);
        ring.Append(3, Jpeg(3, 40));                     // over the cap alone: still kept
        Assert.Equal(3, ring.FirstFrame);
        Assert.Equal(40, ring.BufferedBytes);
    }

    [Fact]
    public void AGapRepeatsTheFrameBeforeIt()
    {
        var ring = new JpegRing(10, 1);
        ring.Append(5, Jpeg(5));
        ring.Append(8, Jpeg(8));                         // 6 and 7 were skipped
        var frames = ring.Snapshot(out long first);
        Assert.Equal(5, first);
        Assert.Equal(new[] { 5, 5, 5, 8 }, frames.Select(j => (int)j[0]));
        Assert.Equal(4, ring.FrameCount);
    }

    [Fact]
    public void AGapLongerThanTheClipKeepsTheLastFrameAtTheWindowStart()
    {
        var ring = new JpegRing(1, 4);                   // 4 frames
        ring.Append(0, Jpeg(1));
        ring.Append(1, Jpeg(2));
        ring.Append(100, Jpeg(3));
        var frames = ring.Snapshot(out long first);
        Assert.Equal(97, first);
        Assert.Equal(new[] { 2, 2, 2, 3 }, frames.Select(j => (int)j[0]));
        Assert.Equal(20, ring.BufferedBytes);            // frame 0's array is gone
    }

    [Fact]
    public void SnapshotsDoNotChangeLater()
    {
        var ring = new JpegRing(1, 2);
        ring.Append(0, Jpeg(0));
        ring.Append(1, Jpeg(1));
        var before = ring.Snapshot(out long first);
        ring.Append(2, Jpeg(2));
        ring.Append(3, Jpeg(3));
        Assert.Equal(0, first);
        Assert.Equal(new[] { 0, 1 }, before.Select(j => (int)j[0]));
    }

    [Fact]
    public void FramesMustGrow()
    {
        var ring = new JpegRing(1, 2);
        ring.Append(3, Jpeg(3));
        Assert.Throws<ArgumentException>(() => ring.Append(3, Jpeg(4)));
        Assert.Throws<ArgumentException>(() => ring.Repeat(2));
        Assert.Throws<ArgumentException>(() => ring.Append(4, Array.Empty<byte>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JpegRing(0, 20));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JpegRing(1, 0));
    }

    [Fact]
    public void ClearEmptiesAndAllowsAnyFrameNumber()
    {
        var ring = new JpegRing(1, 2);
        ring.Append(10, Jpeg(1));
        ring.Clear();
        Assert.Empty(ring.Snapshot(out long first));
        Assert.Equal(-1, first);
        Assert.Equal(0, ring.BufferedBytes);
        Assert.False(ring.Repeat(11));
        ring.Append(0, Jpeg(2));
        Assert.Equal(0, ring.FirstFrame);
    }
}
