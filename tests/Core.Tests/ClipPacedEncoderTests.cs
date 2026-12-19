using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Godoodads.Clip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooclip §4.2, §4.6: the encoder thread paces captures into the JPEG ring, one frame per tick, with
// repeats when nothing new arrived. A fake encoder stands in for Godot's JPEG encoder.
// Category Performance: the tests sleep and check timing windows, which a shared CI runner misses at random;
// the release workflow leaves this category out, local runs include it.
[Trait("Category", "Performance")]
public class ClipPacedEncoderTests
{
    static CapturedFrame F(byte id, double age = 0) => new(new[] { id }, ClipClock.Now - age);

    // Encodes a capture to a "JPEG" that is a copy of its bytes: a new array per call, as the real one.
    static byte[] Copy(CapturedFrame frame) => (byte[])frame.Data.Clone();

    static (PacedEncoder Encoder, FrameSlot<CapturedFrame> Slot, JpegRing Ring) Make(int fps = 50, int maxCatchUp = 1500,
        Func<CapturedFrame, byte[]> encode = null)
    {
        var slot = new FrameSlot<CapturedFrame>();
        var ring = new JpegRing(30, fps);
        return (new PacedEncoder(fps, maxCatchUp, slot, ring, encode ?? Copy), slot, ring);
    }

    [Fact]
    public void FrameCountFollowsTheClockWithOneFrame()
    {
        var (encoder, slot, ring) = Make();
        encoder.Start();
        var watch = Stopwatch.StartNew();
        slot.Put(F(7));
        Thread.Sleep(1000);
        double beforeStop = watch.Elapsed.TotalSeconds;
        encoder.Stop();
        double afterStop = watch.Elapsed.TotalSeconds;

        // One frame put, then nothing new: every later frame is a repeat, one per 1/50 s.
        Assert.InRange(encoder.FramesSent, (long)(beforeStop * 50) - 10, (long)(afterStop * 50) + 2);
        Assert.Equal(encoder.FramesSent - 1, encoder.FramesRepeated);
        var frames = ring.Snapshot(out long first);
        Assert.Equal(0, first);
        Assert.Equal(encoder.FramesSent, frames.Length);
        Assert.All(frames, f => Assert.Same(frames[0], f));  // repeats share the one encoded array
        Assert.Equal(1, ring.BufferedBytes);
        Assert.False(encoder.HasEnded);
    }

    [Fact]
    public void NewFramesAreEncodedInsteadOfRepeats()
    {
        var (encoder, slot, ring) = Make(fps: 20);
        int encodes = 0;
        encoder = new PacedEncoder(20, 600, slot, ring, f => { Interlocked.Increment(ref encodes); return Copy(f); });
        encoder.Start();
        for (byte i = 1; i <= 10; i++)
        {
            slot.Put(F(i));
            Thread.Sleep(50);
        }
        encoder.Stop();
        var ids = ring.Snapshot(out _).Select(f => f[0]).ToArray();
        Assert.Equal(encoder.FramesSent, ids.Length);
        Assert.Equal(1, ids[0]);
        Assert.True(ids[^1] >= 8, $"last frame {ids[^1]}");
        for (int i = 1; i < ids.Length; i++)
            Assert.True(ids[i] >= ids[i - 1]);
        Assert.Equal(encoder.FramesSent - encoder.FramesRepeated, encodes); // one encode per fresh frame
        Assert.True(encoder.EncodeSeconds >= 0);
    }

    [Fact]
    public void StartTimeIsTheFirstFrame()
    {
        var (encoder, slot, _) = Make();
        encoder.Start();
        Assert.True(double.IsNaN(encoder.StartSeconds));
        Assert.True(double.IsNaN(encoder.MeanContentDelay(0, 10)));
        double put = ClipClock.Now;
        slot.Put(new CapturedFrame(new byte[4], put - 0.1)); // requested 0.1 s before it arrived
        Thread.Sleep(500);
        encoder.Stop();
        Assert.InRange(encoder.StartSeconds - put, 0, 0.05);
        // One fresh frame, the rest repeats: the mean is that frame's age when first sent.
        Assert.InRange(encoder.MeanContentDelay(0, encoder.FramesSent), 0.1, 0.15);
        Assert.Equal(25, encoder.TickOfFrame(25));
    }

    [Fact]
    public void AFreezeDoesNotMoveTheContentDelay()
    {
        var (encoder, slot, _) = Make();
        encoder.Start();
        void Feed(double seconds)
        {
            var until = ClipClock.Now + seconds;
            while (ClipClock.Now < until)
            {
                slot.Put(F(1, 0.05)); // pictures 50 ms old
                Thread.Sleep(5);
            }
        }
        Feed(0.4);
        long beforeFreeze = encoder.FramesSent;
        Thread.Sleep(800); // main thread frozen: the encoder repeats the last picture
        long afterFreeze = encoder.FramesSent;
        Feed(0.4);
        encoder.Stop();

        Assert.True(afterFreeze - beforeFreeze >= 30, $"{afterFreeze - beforeFreeze} repeats");
        double all = encoder.MeanContentDelay(0, encoder.FramesSent);
        double after = encoder.MeanContentDelay(afterFreeze + 1, encoder.FramesSent);
        Assert.InRange(all, 0.03, 0.08);
        Assert.InRange(after, 0.03, 0.08);
        Assert.InRange(Math.Abs(all - after), 0, 0.01);
        Assert.True(double.IsNaN(encoder.MeanContentDelay(beforeFreeze + 2, afterFreeze - 2)));
    }

    [Fact]
    public void TicksSkippedAfterAStallShiftLaterFrames()
    {
        int calls = 0;
        // The second encode takes 1 s: the thread falls behind beyond its cap of 5 and must skip.
        var (encoder, slot, ring) = Make(50, 5, f =>
        {
            if (Interlocked.Increment(ref calls) == 2) Thread.Sleep(1000);
            return Copy(f);
        });
        encoder.Start();
        slot.Put(F(1));
        Thread.Sleep(100);
        slot.Put(F(2));
        Thread.Sleep(1500);
        encoder.Stop();
        Assert.True(encoder.FramesSkipped > 0, "no skip");
        long last = encoder.FramesSent - 1;
        Assert.Equal(last + encoder.FramesSkipped, encoder.TickOfFrame(last));
        Assert.Equal(0, encoder.TickOfFrame(0));
        // Stream frames stay contiguous in the ring: skipped ticks are not frames.
        Assert.Equal(encoder.FramesSent, ring.Snapshot(out long first).Length + first);
    }

    [Fact]
    public void AnEncodeThatThrowsEndsTheThreadWithItsError()
    {
        int calls = 0;
        var (encoder, slot, ring) = Make(encode: f =>
            Interlocked.Increment(ref calls) < 3 ? Copy(f) : throw new InvalidOperationException("out of memory"));
        encoder.Start();
        for (byte i = 1; i <= 5 && !encoder.HasEnded; i++)
        {
            slot.Put(F(i));
            Thread.Sleep(60);
        }
        var watch = Stopwatch.StartNew();
        while (!encoder.HasEnded && watch.ElapsedMilliseconds < 2000) Thread.Sleep(5);
        Assert.True(encoder.HasEnded);
        Assert.Equal("InvalidOperationException: out of memory", encoder.Error);
        long sent = encoder.FramesSent;
        Thread.Sleep(100);
        Assert.Equal(sent, encoder.FramesSent);               // nothing more after the failure
        Assert.Equal(2, ring.Snapshot(out _).Distinct().Count()); // the frames before it stay
        encoder.Stop();
    }

    [Fact]
    public void AnEmptyEncodeEndsTheThread()
    {
        var (encoder, slot, _) = Make(encode: _ => Array.Empty<byte>());
        encoder.Start();
        slot.Put(F(1));
        var watch = Stopwatch.StartNew();
        while (!encoder.HasEnded && watch.ElapsedMilliseconds < 2000) Thread.Sleep(5);
        Assert.True(encoder.HasEnded);
        Assert.StartsWith("ArgumentException", encoder.Error);
        encoder.Stop();
    }

    [Fact]
    public void StopReturnsQuicklyAndTwiceIsHarmless()
    {
        var (encoder, slot, _) = Make();
        encoder.Stop();                                        // before Start: harmless
        Assert.True(encoder.IsStopped);

        (encoder, slot, _) = Make();
        encoder.Start();
        Assert.Throws<InvalidOperationException>(() => encoder.Start());
        slot.Put(F(1));
        Thread.Sleep(200);
        var watch = Stopwatch.StartNew();
        encoder.Stop();
        Assert.True(watch.ElapsedMilliseconds < 1000, $"{watch.ElapsedMilliseconds} ms");
        Assert.True(encoder.IsStopped);
        long sent = encoder.FramesSent;
        Thread.Sleep(100);
        Assert.Equal(sent, encoder.FramesSent);
        encoder.Stop();
    }
}
