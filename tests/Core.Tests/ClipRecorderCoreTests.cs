using System.Collections.Generic;
using System.Linq;
using Godot;
using Godoodads.Clip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooclip §4.2: frames follow the clock; ffmpeg arguments, encoder choice and lookup.
public class ClipFramePacerTests
{
    [Fact]
    public void FirstFrameIsDueAtStart()
    {
        var pacer = new FramePacer(30, 900);
        Assert.Equal(1, pacer.Due(0));
        pacer.Record(1, fresh: true);
        Assert.Equal(0, pacer.Due(0.01));
        Assert.Equal(1, pacer.Due(1.0 / 30 + 1e-9));
    }

    [Fact]
    public void SentCountFollowsTheClockWhateverTheCallRate()
    {
        // Called at 20 Hz (game below the fps setting) with fps 30: after 10 s exactly 301 frames.
        var pacer = new FramePacer(30, 900);
        for (int i = 0; i <= 200; i++)
        {
            double t = i * 0.05;
            int due = pacer.Due(t);
            pacer.Record(due, fresh: true);
        }
        Assert.Equal(301, pacer.Sent);
        // 200 calls after the first, 301 frames: 100 of them had to be repeats.
        Assert.Equal(100, pacer.Repeats);
    }

    [Fact]
    public void StallCatchesUpWithRepeatsUpToTheCap()
    {
        var pacer = new FramePacer(30, 90);
        pacer.Record(pacer.Due(0), true);
        int due = pacer.Due(2.0); // 60 frames missed
        Assert.Equal(60, due);
        pacer.Record(due, fresh: false);
        Assert.Equal(60, pacer.Repeats);
        Assert.Equal(0, pacer.Skipped);
    }

    [Fact]
    public void LongStallSkipsBeyondTheCapAndKeepsTheScheduleAfterwards()
    {
        var pacer = new FramePacer(30, 90);
        pacer.Record(pacer.Due(0), true);
        int due = pacer.Due(10.0); // 300 missed, cap 90
        Assert.Equal(90, due);
        Assert.Equal(210, pacer.Skipped);
        pacer.Record(due, true);
        Assert.Equal(0, pacer.Due(10.0));
        Assert.Equal(1, pacer.Due(10.0 + 1.0 / 30 + 1e-9));
    }

    [Fact]
    public void SecondsUntilNextPointsAtTheNextTick()
    {
        var pacer = new FramePacer(30, 900);
        pacer.Record(pacer.Due(0), true);
        Assert.Equal(1.0 / 30 - 0.01, pacer.SecondsUntilNext(0.01), 9);
        Assert.Equal(0, pacer.SecondsUntilNext(1));
    }

    [Fact]
    public void SlotKeepsOnlyTheNewestFrame()
    {
        var slot = new FrameSlot<byte[]>();
        Assert.Null(slot.Take());
        var a = new byte[1];
        var b = new byte[1];
        slot.Put(a);
        slot.Put(b);
        Assert.Same(b, slot.Take());
        Assert.Null(slot.Take());
        Assert.Equal(1, slot.Replaced);
    }
}

public class ClipFfmpegArgsTests
{
    const string Encoders = @"Encoders:
 V..... = Video
 A..... = Audio
 ------
 V....D libx264              libx264 H.264 / AVC / MPEG-4 AVC / MPEG-4 part 10 (codec h264)
 V....D libx264rgb           libx264 H.264 RGB (codec h264)
 V....D libopenh264          OpenH264 H.264 / AVC / MPEG-4 AVC / MPEG-4 part 10 (codec h264)
 A....D aac                  AAC (Advanced Audio Coding)
";

    [Fact]
    public void PrefersOpenH264()
    {
        Assert.Equal(ClipEncoder.OpenH264, FfmpegArgs.ChooseEncoder(Encoders));
    }

    [Fact]
    public void FallsBackToX264ThenNone()
    {
        string noOpen = string.Join("\n", Encoders.Split('\n').Where(l => !l.Contains("libopenh264")));
        Assert.Equal(ClipEncoder.X264, FfmpegArgs.ChooseEncoder(noOpen));
        Assert.Equal(ClipEncoder.None, FfmpegArgs.ChooseEncoder(" V....D libx264rgb  RGB only\n"));
        Assert.Equal(ClipEncoder.None, FfmpegArgs.ChooseEncoder(""));
        Assert.Equal(ClipEncoder.None, FfmpegArgs.ChooseEncoder(" A....D libx264  not video\n"));
    }

    [Fact]
    public void X264ArgumentsHaveOneKeyframePerSecondAndTsOutput()
    {
        var args = FfmpegArgs.Build(ClipEncoder.X264, 960, 540, 30, "bgra");
        AssertPair(args, "-pix_fmt", "bgra");
        AssertPair(args, "-video_size", "960x540");
        AssertPair(args, "-framerate", "30");
        AssertPair(args, "-i", "pipe:0");
        AssertPair(args, "-c:v", "libx264");
        AssertPair(args, "-g", "30");
        AssertPair(args, "-sc_threshold", "0");
        AssertPair(args, "-crf", "28");
        AssertPair(args, "-preset", "superfast");
        AssertPair(args, "-f", "mpegts");
        Assert.Equal("pipe:1", args[^1]);
        Assert.Contains("-an", args);
    }

    [Fact]
    public void OpenH264ArgumentsUseIt()
    {
        var args = FfmpegArgs.Build(ClipEncoder.OpenH264, 640, 360, 25, "rgba");
        AssertPair(args, "-c:v", "libopenh264");
        AssertPair(args, "-b:v", "1M");
        AssertPair(args, "-g", "25");
        Assert.DoesNotContain("libx264", args);
    }

    static void AssertPair(List<string> args, string key, string value)
    {
        int i = args.LastIndexOf(key);
        Assert.True(i >= 0 && i + 1 < args.Count, $"{key} missing");
        // -pix_fmt appears twice (input, output); the input one is checked through IndexOf.
        if (key == "-pix_fmt") i = args.IndexOf(key);
        Assert.Equal(value, args[i + 1]);
    }

    [Fact]
    public void LocateUsesSettingThenExecutableDirThenPath()
    {
        var files = new HashSet<string> { "/game/ffmpeg", "/usr/bin/ffmpeg", "/opt/my ffmpeg/ff" };
        bool Exists(string p) => files.Contains(p);
        Assert.Equal("/opt/my ffmpeg/ff", FfmpegArgs.Locate("/opt/my ffmpeg/ff", "/game", "/usr/bin", false, Exists, out bool missing));
        Assert.False(missing);
        Assert.Equal("/game/ffmpeg", FfmpegArgs.Locate("", "/game", "/usr/bin", false, Exists, out missing));
        Assert.False(missing);
        Assert.Equal("/usr/bin/ffmpeg", FfmpegArgs.Locate("", "/other", "/sbin:/usr/bin", false, Exists, out _));
        Assert.Null(FfmpegArgs.Locate("", "/other", "/sbin", false, Exists, out _));
    }

    [Fact]
    public void MissingSettingFallsBackAndSaysSo()
    {
        // A developer's absolute path on a tester's machine: ffmpeg ships next to the executable.
        var files = new HashSet<string> { "/game/ffmpeg", "/usr/bin/ffmpeg" };
        bool Exists(string p) => files.Contains(p);
        Assert.Equal("/game/ffmpeg", FfmpegArgs.Locate("/home/dev/ffmpeg", "/game", "/usr/bin", false, Exists, out bool missing));
        Assert.True(missing);
        Assert.Equal("/usr/bin/ffmpeg", FfmpegArgs.Locate("/home/dev/ffmpeg", "/other", "/usr/bin", false, Exists, out missing));
        Assert.True(missing);
        Assert.Null(FfmpegArgs.Locate("/home/dev/ffmpeg", "/other", "/sbin", false, Exists, out missing));
        Assert.True(missing);
    }

    // clp-m3-mjpeg-runtime: Godot's Image has no BGRA format, so BGRA frames are swapped to RGBA first.
    [Fact]
    public void BgraToRgbaSwapsRedAndBlue()
    {
        byte[] src = { 1, 2, 3, 255, 10, 20, 30, 0 };
        var rgba = new byte[8];
        PixelFormats.BgraToRgba(src, rgba);
        Assert.Equal(new byte[] { 3, 2, 1, 255, 30, 20, 10, 0 }, rgba);
        Assert.Throws<System.ArgumentException>(() => PixelFormats.BgraToRgba(src, new byte[7]));
    }

    [Theory]
    [InlineData(0.75, 0.75)]
    [InlineData(0.0, 0.1)]
    [InlineData(-3.0, 0.1)]
    [InlineData(1.5, 1.0)]
    [InlineData(double.NaN, 0.75)]
    [InlineData(double.PositiveInfinity, 0.75)]
    public void JpegQualityIsClamped(double quality, double expected) =>
        Assert.Equal(expected, ClipSettings.SanitizeJpegQuality(quality));

    [Fact]
    public void PixelFormatsCoverEightBitOnly()
    {
        Assert.True(PixelFormats.TryGet(RenderingDevice.DataFormat.R8G8B8A8Unorm, out var f, out int b));
        Assert.Equal(("rgba", 4), (f, b));
        Assert.True(PixelFormats.TryGet(RenderingDevice.DataFormat.B8G8R8A8Srgb, out f, out b));
        Assert.Equal(("bgra", 4), (f, b));
        // Float targets hold linear light: unmapped, so the recorder reports them instead of a dark video.
        Assert.False(PixelFormats.TryGet(RenderingDevice.DataFormat.R16G16B16A16Sfloat, out _, out _));
        Assert.False(PixelFormats.TryGet(RenderingDevice.DataFormat.A2B10G10R10UnormPack32, out _, out _));
        Assert.False(PixelFormats.TryGet(RenderingDevice.DataFormat.R8Unorm, out _, out _));
    }

    [Fact]
    public void DefaultsAreTwentyFpsAt854x480()
    {
        Assert.Equal(20, ClipSettings.DefaultFps);
        Assert.Equal(new Vector2I(854, 480), ClipSettings.DefaultClipSize);
        Assert.Equal(ClipSettings.DefaultClipSize, ClipSettings.SanitizeSize(ClipSettings.DefaultClipSize));
    }

    [Fact]
    public void SettingsAreSanitised()
    {
        Assert.Equal(new Vector2I(960, 540), ClipSettings.SanitizeSize(new Vector2I(961, 541)));
        Assert.Equal(new Vector2I(16, 4096), ClipSettings.SanitizeSize(new Vector2I(1, 9999)));
        Assert.Equal(120, ClipSettings.SanitizeFps(500));
        Assert.Equal(ClipSettings.DefaultClipSeconds, ClipSettings.SanitizeSeconds(double.NaN));
        Assert.Equal(1, ClipSettings.SanitizeSeconds(0.2));
    }
}

public class ClipAudioSecondsTests
{
    [Theory]
    [InlineData(-1, 30, 30)]           // default: the whole clip
    [InlineData(double.NaN, 30, 30)]
    [InlineData(0, 30, 0)]             // no audio
    [InlineData(5, 30, 5)]
    [InlineData(45, 30, 30)]           // capped at the clip
    public void AudioSecondsAreCappedAtTheClip(double audio, double clip, double expected) =>
        Assert.Equal(expected, ClipSettings.SanitizeAudioSeconds(audio, clip));

    [Fact]
    public void RingHoldsTheClipWithSlackOrExactlyTheAudioKept()
    {
        Assert.Equal(32, ClipSettings.AudioRingSeconds(30, 30));
        Assert.Equal(5, ClipSettings.AudioRingSeconds(5, 30));
        Assert.Equal(-1, ClipSettings.DefaultAudioSeconds);
    }
}
