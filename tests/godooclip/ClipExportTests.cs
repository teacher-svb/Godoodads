#if TOOLS
namespace Godoodads.Tests.Clip;

using System;
using System.IO;
using Godot;
using GdUnit4;
using Godoodads.Clip.Core;
using Godoodads.Clip.Editor;
using static GdUnit4.Assertions;

// Editor-only (TOOLS), like the export plugin it drives; release builds of the project leave it out.
// Brief godooclip §4.5 and §8 (M3): the export hook copies ffmpeg and its notices next to the executable
// for presets with the feature tag, and nothing for others. Driven outside an export, against temp folders.
[TestSuite]
[RequireGodotRuntime]
public class ClipExportTests
{
    static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "godooclip-export-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    static (GodooclipExportPlugin plugin, string source, string target) Setup(bool withFiles = true)
    {
        string source = TempDir(), target = TempDir();
        if (withFiles)
        {
            Directory.CreateDirectory(Path.Combine(source, "linux64"));
            File.WriteAllText(Path.Combine(source, "linux64", "ffmpeg"), "binary");
            File.WriteAllText(Path.Combine(source, "linux64", "LICENSE.txt"), "LGPL");
            File.WriteAllText(Path.Combine(source, "linux64", "NOTICE.txt"), "notice");
        }
        var plugin = new GodooclipExportPlugin { SourceRoot = source, ShowInExportLog = false };
        return (plugin, source, target);
    }

    static readonly string[] Playtest = { "pc", "linux", "x86_64", "template", "release", "playtest" };
    static readonly string[] Release = { "pc", "linux", "x86_64", "template", "release" };

    [TestCase]
    public void APlaytestExportGetsFfmpegAndNotices()
    {
        var (plugin, source, target) = Setup();
        try
        {
            plugin._ExportBegin(Playtest, false, Path.Combine(target, "Game.x86_64"), 0);
            plugin._ExportEnd();
            AssertThat(File.ReadAllText(Path.Combine(target, "ffmpeg"))).IsEqual("binary");
            AssertThat(File.ReadAllText(Path.Combine(target, "ffmpeg-LICENSE.txt"))).IsEqual("LGPL");
            AssertThat(File.ReadAllText(Path.Combine(target, "ffmpeg-NOTICE.txt"))).IsEqual("notice");
            if (!OperatingSystem.IsWindows())
                AssertThat(File.GetUnixFileMode(Path.Combine(target, "ffmpeg")).HasFlag(UnixFileMode.UserExecute)).IsTrue();
            AssertThat(plugin.LastMessage).IsEmpty();
        }
        finally { Cleanup(plugin, source, target); }
    }

    [TestCase]
    public void AReleaseExportGetsNothing()
    {
        var (plugin, source, target) = Setup();
        try
        {
            plugin._ExportBegin(Release, false, Path.Combine(target, "Game.x86_64"), 0);
            plugin._ExportEnd();
            AssertThat(Directory.GetFiles(target)).IsEmpty();
            AssertThat(plugin.LastMessage).IsEmpty();
        }
        finally { Cleanup(plugin, source, target); }
    }

    [TestCase]
    public void AMissingBuildNamesTheFetchCommandAndCopiesNothing()
    {
        var (plugin, source, target) = Setup(withFiles: false);
        try
        {
            plugin._ExportBegin(Playtest, false, Path.Combine(target, "Game.x86_64"), 0);
            plugin._ExportEnd();
            AssertThat(Directory.GetFiles(target)).IsEmpty();
            AssertThat(plugin.LastMessage).Contains(ExportChoice.FetchCommand);
        }
        finally { Cleanup(plugin, source, target); }
    }

    static void Cleanup(GodooclipExportPlugin plugin, string source, string target)
    {
        plugin.Free();
        Directory.Delete(source, true);
        Directory.Delete(target, true);
    }
}
#endif
