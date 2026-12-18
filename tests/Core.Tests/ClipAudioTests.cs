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

// Brief godooclip §4.3: the audio ring, the shared clock, and the mux into .mp4.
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
            clock.AddAnchor(4800L * i, 100 + i * 0.1 + jitter[i]); // all in the open bucket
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
    public void ClipClockMapsPtsAndTicksToShownTime()
    {
        // Frame 0 at PTS 126000; at 20 fps a frame is 4500 PTS units.
        Assert.Equal(40, ClipClock.FrameOfPts(126000, 126000 + 40 * 4500, 20));
        // Tick 40 at 20 fps is 2 s after the start; content was 0.08 s old on average.
        Assert.Equal(1000 + 2 - 0.08, ClipClock.ShownAt(1000, 40, 20, 0.08), 9);
    }

    [Fact]
    public void RingReportsFirstPtsAndSnapshotStart()
    {
        var data = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "clip_testsrc_5s.ts"));
        var ring = new TsClipRing(2);
        Assert.Equal(-1, ring.FirstPts);
        ring.Append(data);
        Assert.Equal(126000, ring.FirstPts); // ffmpeg's 1.4 s start
        ring.Snapshot(out long start);
        // The 2 s ring keeps the GOPs from keyframe 2 (second 2 of the fixture).
        Assert.Equal(126000 + 2 * 90000, start);
        Assert.Equal(60, ClipClock.FrameOfPts(ring.FirstPts, start, 30));
        new TsClipRing(1).Snapshot(out long empty);
        Assert.Equal(-1, empty);
    }
}

public sealed class ClipMuxTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "godooclip-mux-" + Guid.NewGuid().ToString("N"));

    public ClipMuxTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    static string OnPath(string name) =>
        FfmpegArgs.Locate("", "", System.Environment.GetEnvironmentVariable("PATH"), OperatingSystem.IsWindows(), File.Exists, out _)
            is string ffmpeg ? Path.Combine(Path.GetDirectoryName(ffmpeg)!, OperatingSystem.IsWindows() ? name + ".exe" : name) : null;

    [Fact]
    public void MuxArgumentsCopyVideoAndEncodeAacFromStdin()
    {
        var mux = FfmpegArgs.BuildMux("/tmp/clip a.ts", 48000, "/tmp/out b.mp4");
        Assert.Equal("/tmp/clip a.ts", mux[mux.IndexOf("-i") + 1]);
        Assert.Equal("pipe:0", mux[mux.LastIndexOf("-i") + 1]);
        Assert.Equal("f32le", mux[mux.IndexOf("-f") + 1]);
        Assert.Equal("48000", mux[mux.IndexOf("-ar") + 1]);
        Assert.Equal("copy", mux[mux.IndexOf("-c:v") + 1]);
        Assert.Equal("aac", mux[mux.IndexOf("-c:a") + 1]);
        Assert.Contains("-shortest", mux);
        Assert.Equal("/tmp/out b.mp4", mux[^1]);
    }

    [Fact]
    public void RemuxCopiesTheVideoOnly()
    {
        var args = FfmpegArgs.BuildRemux("/tmp/a b.ts", "/tmp/o.mp4");
        Assert.Equal("/tmp/a b.ts", args[args.IndexOf("-i") + 1]);
        Assert.Single(args, a => a == "-i");
        Assert.Equal("copy", args[args.IndexOf("-c:v") + 1]);
        Assert.DoesNotContain("-c:a", args);
        Assert.Equal("/tmp/o.mp4", args[^1]);
    }

    [Fact]
    public void RunFeedsStdinAndReportsExitAndStderr()
    {
        if (OperatingSystem.IsWindows()) return;
        string received = Path.Combine(_dir, "in.bin");
        string script = Path.Combine(_dir, "stub.sh");
        File.WriteAllText(script, "#!/bin/sh\ncat > \"$1\"\necho done >&2\nexit 4\n");
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var input = new byte[3 * 1024 * 1024]; // larger than a pipe buffer
        input[^1] = 7;
        int code = FfmpegRun.Run(script, new[] { received }, input, 10000, out string stderr);
        Assert.Equal(4, code);
        Assert.Equal("done", stderr);
        var got = File.ReadAllBytes(received);
        Assert.Equal(input.Length, got.Length);
        Assert.Equal(7, got[^1]);
    }

    [Fact]
    public void RunTimesOutAndKills()
    {
        if (OperatingSystem.IsWindows()) return;
        string script = Path.Combine(_dir, "hang.sh");
        File.WriteAllText(script, "#!/bin/sh\nexec sleep 30\n");
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var watch = Stopwatch.StartNew();
        Assert.Equal(-1, FfmpegRun.Run(script, Array.Empty<string>(), new byte[16], 300, out string stderr));
        Assert.Contains("timed out", stderr);
        Assert.True(watch.ElapsedMilliseconds < 10000, $"{watch.ElapsedMilliseconds} ms");
        Assert.Equal(-1, FfmpegRun.Run(Path.Combine(_dir, "missing"), Array.Empty<string>(), default, 1000, out _));
    }

    [Fact]
    public void RealFfmpegMuxesTheFixtureWithATone()
    {
        string ffmpeg = OnPath("ffmpeg"), ffprobe = OnPath("ffprobe");
        if (ffmpeg == null || ffprobe == null || !File.Exists(ffprobe)) return; // needs ffmpeg on PATH

        var ring = new TsClipRing(2);
        ring.Append(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "clip_testsrc_5s.ts")));
        string ts = Path.Combine(_dir, "clip.ts"), mp4 = Path.Combine(_dir, "clip with space.mp4");
        File.WriteAllBytes(ts, ring.Snapshot());

        const int rate = 48000;
        var samples = new float[rate * 4 * 2]; // 4 s, longer than the 3 s of video: -shortest trims it
        for (int i = 0; i < samples.Length / 2; i++)
            samples[2 * i] = samples[2 * i + 1] = 0.3f * MathF.Sin(2 * MathF.PI * 1000 * i / rate);

        int code = FfmpegRun.Run(ffmpeg, FfmpegArgs.BuildMux(ts, rate, mp4),
            MemoryMarshal.AsBytes(samples.AsSpan()).ToArray(), 30000, out string stderr);
        Assert.True(code == 0, stderr);

        var probe = Process.Start(new ProcessStartInfo(ffprobe)
        {
            ArgumentList = { "-v", "error", "-show_entries", "stream=codec_type,codec_name,start_time,duration",
                "-of", "csv=p=0", mp4 },
            RedirectStandardOutput = true,
            UseShellExecute = false,
        })!;
        string output = probe.StandardOutput.ReadToEnd();
        probe.WaitForExit();
        var lines = output.Trim().Split('\n').Select(l => l.Split(',')).ToDictionary(p => p[1], p => p);
        Assert.Equal("h264", lines["video"][0]);
        Assert.Equal("aac", lines["audio"][0]);
        double V(string type, int col) => double.Parse(lines[type][col], CultureInfo.InvariantCulture);
        // Both start at the clip start (aac priming may shift the audio by a few ms).
        Assert.InRange(V("audio", 2) - V("video", 2), -0.03, 0.03);
        Assert.InRange(V("video", 3), 2.9, 3.1);
        Assert.InRange(V("audio", 3), 2.9, 3.15);
    }
}
