using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Godoodads.Clip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooclip §4.2: the ffmpeg process, its writer and reader threads, stopping and failure, run
// against stub shell scripts in place of ffmpeg (Linux and macOS only; skipped elsewhere).
public sealed class ClipFfmpegPipeTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "godooclip-pipe-" + Guid.NewGuid().ToString("N"));

    public ClipFfmpegPipeTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    static bool Unix => OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

    string Script(string name, string body)
    {
        string path = Path.Combine(_dir, name);
        File.WriteAllText(path, "#!/bin/sh\n" + body + "\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    static CapturedFrame F(byte[] data) => new(data, ClipClock.Now);

    static FfmpegPipe Pipe(string exe, FrameSlot<CapturedFrame> slot, int fps = 50, params string[] args) =>
        new(exe, args, fps, fps * 30, slot, new TsClipRing(30));

    [Fact]
    public void FrameCountFollowsTheClockWithOneFrame()
    {
        if (!Unix) return;
        string received = Path.Combine(_dir, "received.bin");
        string exe = Script("sink.sh", "exec cat > \"$1\"");
        var slot = new FrameSlot<CapturedFrame>();
        var pipe = Pipe(exe, slot, 50, received);
        Assert.True(pipe.Start(out var error), error);

        var watch = Stopwatch.StartNew();
        slot.Put(F(new byte[] { 1, 2, 3, 4 }));
        Thread.Sleep(1000);
        double beforeStop = watch.Elapsed.TotalSeconds;
        pipe.Stop();
        double afterStop = watch.Elapsed.TotalSeconds;

        // One frame put, then nothing new: every later frame is a repeat, one per 1/50 s of elapsed time
        // (the clock starts when the writer takes the frame, a few ms after the put). The writer may stop
        // anywhere between the stop request and its end, and a loaded machine wakes it late.
        Assert.InRange(pipe.FramesSent, (long)(beforeStop * 50) - 10, (long)(afterStop * 50) + 2);
        Assert.Equal(pipe.FramesSent - 1, pipe.FramesRepeated);
        Assert.Equal(pipe.FramesSent * 4, new FileInfo(received).Length);
        Assert.True(pipe.HasEnded);
    }

    [Fact]
    public void NewFramesAreSentInsteadOfRepeats()
    {
        if (!Unix) return;
        string received = Path.Combine(_dir, "received.bin");
        var slot = new FrameSlot<CapturedFrame>();
        var pipe = Pipe(Script("sink.sh", "exec cat > \"$1\""), slot, 20, received);
        Assert.True(pipe.Start(out var error), error);
        for (byte i = 1; i <= 10; i++)
        {
            slot.Put(F(new byte[] { i }));
            Thread.Sleep(50);
        }
        pipe.Stop();
        var bytes = File.ReadAllBytes(received);
        Assert.Equal(pipe.FramesSent, bytes.Length);
        Assert.Equal(1, bytes[0]);
        // Frames arrive at the fps rate, so most of them go out once and in order.
        Assert.True(bytes[^1] >= 8, $"last frame {bytes[^1]}");
        for (int i = 1; i < bytes.Length; i++)
            Assert.True(bytes[i] >= bytes[i - 1]);
    }

    [Fact]
    public void StartTimeIsTheFirstFrame()
    {
        if (!Unix) return;
        var slot = new FrameSlot<CapturedFrame>();
        var pipe = Pipe(Script("sink.sh", "exec cat > /dev/null"), slot, 50);
        Assert.True(pipe.Start(out _));
        Assert.True(double.IsNaN(pipe.StartSeconds));
        Assert.True(double.IsNaN(pipe.MeanContentDelay(0, 10)));
        double put = ClipClock.Now;
        slot.Put(new CapturedFrame(new byte[4], put - 0.1)); // requested 0.1 s before it arrived
        Thread.Sleep(500);
        pipe.Stop();
        Assert.InRange(pipe.StartSeconds - put, 0, 0.05);
        // One fresh frame, the rest repeats: the mean is that frame's age when first sent.
        Assert.InRange(pipe.MeanContentDelay(0, pipe.FramesSent), 0.1, 0.15);
        Assert.Equal(25, pipe.TickOfFrame(25));
    }

    [Fact]
    public void AFreezeDoesNotMoveTheContentDelay()
    {
        if (!Unix) return;
        var slot = new FrameSlot<CapturedFrame>();
        var pipe = Pipe(Script("sink.sh", "exec cat > /dev/null"), slot, 50);
        Assert.True(pipe.Start(out _));
        void Feed(double seconds)
        {
            var until = ClipClock.Now + seconds;
            while (ClipClock.Now < until)
            {
                slot.Put(new CapturedFrame(new byte[4], ClipClock.Now - 0.05)); // pictures 50 ms old
                Thread.Sleep(5);
            }
        }
        Feed(0.4);
        long beforeFreeze = pipe.FramesSent;
        Thread.Sleep(800); // main thread frozen: the writer repeats the last picture
        long afterFreeze = pipe.FramesSent;
        Feed(0.4);
        pipe.Stop();

        Assert.True(afterFreeze - beforeFreeze >= 30, $"{afterFreeze - beforeFreeze} repeats");
        // Fresh pictures are ~50 ms old when sent (the writer waking late can take a few ms off); the 0.8 s of
        // repeats do not count, where counting them would give ~0.25 s or more.
        double all = pipe.MeanContentDelay(0, pipe.FramesSent);
        double after = pipe.MeanContentDelay(afterFreeze + 1, pipe.FramesSent);
        Assert.InRange(all, 0.03, 0.08);
        Assert.InRange(after, 0.03, 0.08);
        Assert.InRange(Math.Abs(all - after), 0, 0.01);
        // A range of repeats only holds no new picture.
        Assert.True(double.IsNaN(pipe.MeanContentDelay(beforeFreeze + 2, afterFreeze - 2)));
    }

    [Fact]
    public void TicksSkippedAfterAStallShiftLaterFrames()
    {
        if (!Unix) return;
        var slot = new FrameSlot<CapturedFrame>();
        // Reads nothing for 1 s: the writer blocks on the full pipe, then must skip beyond its cap of 5.
        var pipe = new FfmpegPipe(Script("slow.sh", "sleep 1\nexec cat > /dev/null"), Array.Empty<string>(), 50, 5,
            slot, new TsClipRing(30));
        Assert.True(pipe.Start(out _));
        slot.Put(F(new byte[512 * 1024]));
        Thread.Sleep(1800);
        pipe.Stop();
        Assert.True(pipe.FramesSkipped > 0, "no skip");
        long last = pipe.FramesSent - 1;
        Assert.Equal(last + pipe.FramesSkipped, pipe.TickOfFrame(last));
        Assert.Equal(0, pipe.TickOfFrame(0));
    }

    [Fact]
    public void StopClosesStdinAndReturnsQuickly()
    {
        if (!Unix) return;
        var slot = new FrameSlot<CapturedFrame>();
        var pipe = Pipe(Script("sink.sh", "exec cat > /dev/null"), slot);
        Assert.True(pipe.Start(out _));
        slot.Put(F(new byte[16]));
        Thread.Sleep(200);
        var watch = Stopwatch.StartNew();
        pipe.Stop();
        Assert.True(watch.ElapsedMilliseconds < 5000, $"{watch.ElapsedMilliseconds} ms"); // generous for a loaded CI runner
        Assert.True(pipe.IsStopped);
        pipe.Stop(); // twice is harmless
    }

    [Fact]
    public void StopKillsAProcessThatIgnoresStdin()
    {
        if (!Unix) return;
        var slot = new FrameSlot<CapturedFrame>();
        // Never reads stdin: the writer blocks once the pipe buffer is full.
        var pipe = Pipe(Script("deaf.sh", "exec sleep 30"), slot);
        Assert.True(pipe.Start(out _));
        slot.Put(F(new byte[256 * 1024]));
        Thread.Sleep(300);
        var watch = Stopwatch.StartNew();
        pipe.Stop(graceMs: 300);
        // Far below the 30 s the stub would hang; generous for a loaded CI runner.
        Assert.True(watch.ElapsedMilliseconds < 10000, $"{watch.ElapsedMilliseconds} ms");
        Assert.True(pipe.IsStopped);
        Assert.True(pipe.HasEnded);
    }

    [Fact]
    public void EarlyExitIsReportedWithStderr()
    {
        if (!Unix) return;
        var slot = new FrameSlot<CapturedFrame>();
        var pipe = Pipe(Script("crash.sh", "echo 'Unknown encoder' >&2\necho 'second line' >&2\nexit 3"), slot);
        Assert.True(pipe.Start(out _));
        var watch = Stopwatch.StartNew();
        while (!pipe.HasEnded && watch.ElapsedMilliseconds < 3000) Thread.Sleep(10);
        Assert.True(pipe.HasEnded);
        pipe.Stop();
        Assert.Equal("Unknown encoder\nsecond line", pipe.StderrTail);
    }

    [Fact]
    public void StartFailsForAMissingExecutable()
    {
        var pipe = Pipe(Path.Combine(_dir, "no-such-ffmpeg"), new FrameSlot<CapturedFrame>());
        Assert.False(pipe.Start(out var error));
        Assert.False(string.IsNullOrEmpty(error));
        pipe.Stop(); // nothing started: no-op
    }

    [Fact]
    public void StdoutGoesIntoTheRing()
    {
        if (!Unix) return;
        string fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "clip_testsrc_5s.ts");
        var ring = new TsClipRing(2);
        var pipe = new FfmpegPipe(Script("ts.sh", "cat \"$1\"\nexec cat > /dev/null"), new[] { fixture }, 30, 900,
            new FrameSlot<CapturedFrame>(), ring);
        Assert.True(pipe.Start(out _));
        var watch = Stopwatch.StartNew();
        while (ring.GopCount < 3 && watch.ElapsedMilliseconds < 3000) Thread.Sleep(10);
        pipe.Stop();
        Assert.Equal(3, ring.GopCount);
        Assert.Equal(TsClipRing.SyncByte, ring.Snapshot()[0]);
    }

    [Fact]
    public void ProbeReturnsOutputOrNothingOnTimeout()
    {
        if (!Unix) return;
        string list = Script("list.sh", "echo ' V....D libx264   libx264 H.264'");
        Assert.Equal(ClipEncoder.X264, FfmpegArgs.ChooseEncoder(FfmpegPipe.ProbeEncoders(list)));
        var watch = Stopwatch.StartNew();
        Assert.Equal("", FfmpegPipe.ProbeEncoders(Script("hang.sh", "exec sleep 30"), timeoutMs: 200));
        Assert.True(watch.ElapsedMilliseconds < 10000, $"{watch.ElapsedMilliseconds} ms"); // not the 30 s hang
        Assert.Equal("", FfmpegPipe.ProbeEncoders(Path.Combine(_dir, "missing")));
    }
}
