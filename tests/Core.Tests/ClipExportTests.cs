using System.Collections.Generic;
using Godoodads.Clip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooclip §4.5 and §8 (M3): only presets with the feature tag get ffmpeg, and an exported build
// records only with it.
public class ClipExportTests
{
    static readonly string[] WindowsPlaytest = { "pc", "s3tc", "bptc", "windows", "x86_64", "release", "template", "playtest" };
    static readonly string[] LinuxRelease = { "pc", "s3tc", "bptc", "linux", "x86_64", "release", "template" };

    [Fact]
    public void OnlyTaggedPresetsGetFfmpeg()
    {
        Assert.Equal(new FfmpegExport(FfmpegExportKind.Copy, "win64", "ffmpeg.exe"),
            ExportChoice.For(WindowsPlaytest, "playtest"));
        Assert.Equal(FfmpegExportKind.None, ExportChoice.For(LinuxRelease, "playtest").Kind);
        Assert.Equal(new FfmpegExport(FfmpegExportKind.Copy, "linux64", "ffmpeg"),
            ExportChoice.For(new[] { "linuxbsd", "x86_64", "playtest" }, "playtest"));
        Assert.Equal(FfmpegExportKind.None, ExportChoice.For(null, "playtest").Kind);
    }

    [Theory]
    [InlineData("", "playtest", FfmpegExportKind.Copy)]       // blank setting: the default tag
    [InlineData("  qa ", "qa", FfmpegExportKind.Copy)]        // trimmed
    [InlineData("qa", "playtest", FfmpegExportKind.None)]     // tags are matched exactly
    [InlineData("Playtest", "playtest", FfmpegExportKind.None)]
    public void TheTagComesFromTheSetting(string setting, string presetTag, FfmpegExportKind expected) =>
        Assert.Equal(expected, ExportChoice.For(new[] { "linux", "x86_64", presetTag }, setting).Kind);

    [Theory]
    [InlineData("windows", "arm64")]
    [InlineData("linux", "arm64")]
    [InlineData("macos", "x86_64")]
    [InlineData("android", "x86_64")]
    public void OtherPlatformsAreUnsupported(string platform, string arch) =>
        Assert.Equal(FfmpegExportKind.Unsupported, ExportChoice.For(new[] { platform, arch, "playtest" }, "playtest").Kind);

    [Fact]
    public void CopiesTheBinaryAndBothNotices()
    {
        var files = ExportChoice.Files(new FfmpegExport(FfmpegExportKind.Copy, "win64", "ffmpeg.exe"));
        Assert.Equal(new[]
        {
            ("ffmpeg.exe", "ffmpeg.exe"), ("LICENSE.txt", "ffmpeg-LICENSE.txt"), ("NOTICE.txt", "ffmpeg-NOTICE.txt"),
        }, files);
        Assert.Empty(ExportChoice.Files(new FfmpegExport(FfmpegExportKind.None)));
        var present = new HashSet<string> { "ffmpeg.exe" };
        Assert.Equal(new[] { "LICENSE.txt", "NOTICE.txt" },
            ExportChoice.Missing(new FfmpegExport(FfmpegExportKind.Copy, "win64", "ffmpeg.exe"), present.Contains));
    }

    [Fact]
    public void ExportedBuildsRecordOnlyWithTheTag()
    {
        var features = new HashSet<string> { "windows", "playtest" };
        Assert.True(ExportChoice.MayRecord(editor: true, "playtest", _ => false));
        Assert.True(ExportChoice.MayRecord(editor: false, "", features.Contains));
        Assert.False(ExportChoice.MayRecord(editor: false, "qa", features.Contains));
        Assert.False(ExportChoice.MayRecord(editor: false, "playtest", new HashSet<string> { "windows" }.Contains));
    }
}
