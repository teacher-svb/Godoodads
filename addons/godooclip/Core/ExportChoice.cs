using System;
using System.Collections.Generic;
using System.Linq;

namespace Godoodads.Clip.Core;

/// <summary>What an export does with ffmpeg (brief godooclip §4.5).</summary>
public enum FfmpegExportKind
{
    /// <summary>The preset lacks the feature tag: nothing is copied.</summary>
    None,
    /// <summary>The preset has the tag, but there is no ffmpeg build for its platform or architecture.</summary>
    Unsupported,
    /// <summary>Copy ffmpeg and its notices next to the executable.</summary>
    Copy,
}

/// <param name="Platform">The fetched build's folder under <see cref="ExportChoice.FfmpegFolder"/>: win64 or linux64.</param>
/// <param name="Binary">ffmpeg.exe or ffmpeg.</param>
public readonly record struct FfmpegExport(FfmpegExportKind Kind, string Platform = null, string Binary = null);

/// <summary>
/// The export-time and run-time halves of the feature gate (brief godooclip §4.5, board decision
/// 2026-12-18): only presets with the feature tag get ffmpeg, and an exported build records only with
/// that tag. A release export keeps the compiled classes, but they start nothing.
/// </summary>
public static class ExportChoice
{
    /// <summary>Where <c>tools/fetch_ffmpeg.py</c> puts the builds; it holds a <c>.gdignore</c>, so Godot never imports or packs it.</summary>
    public const string FfmpegFolder = "res://addons/godooclip/ffmpeg";
    public const string LicenseFile = "LICENSE.txt";
    public const string NoticeFile = "NOTICE.txt";
    /// <summary>Prefix of the notices next to the executable: <c>ffmpeg-LICENSE.txt</c>, <c>ffmpeg-NOTICE.txt</c>.</summary>
    public const string ExportedPrefix = "ffmpeg-";
    public const string FetchCommand = "python3 addons/godooclip/tools/fetch_ffmpeg.py";

    /// <summary>Decides from an export's feature list (platform, architecture and custom tags).</summary>
    public static FfmpegExport For(IEnumerable<string> features, string featureTag)
    {
        var set = new HashSet<string>(features ?? Array.Empty<string>(), StringComparer.Ordinal);
        if (!set.Contains(ClipSettings.SanitizeFeatureTag(featureTag))) return new(FfmpegExportKind.None);
        if (!set.Contains("x86_64")) return new(FfmpegExportKind.Unsupported);
        if (set.Contains("windows")) return new(FfmpegExportKind.Copy, "win64", "ffmpeg.exe");
        if (set.Contains("linux") || set.Contains("linuxbsd")) return new(FfmpegExportKind.Copy, "linux64", "ffmpeg");
        return new(FfmpegExportKind.Unsupported);
    }

    /// <summary>
    /// The files copied for <paramref name="choice"/>: (name in the fetched folder, name next to the executable).
    /// </summary>
    public static (string Source, string Target)[] Files(FfmpegExport choice) =>
        choice.Kind != FfmpegExportKind.Copy
            ? Array.Empty<(string, string)>()
            : new[]
            {
                (choice.Binary, choice.Binary),
                (LicenseFile, ExportedPrefix + LicenseFile),
                (NoticeFile, ExportedPrefix + NoticeFile),
            };

    /// <summary>Editor runs always may record; an exported build only with the feature tag.</summary>
    public static bool MayRecord(bool editor, string featureTag, Func<string, bool> hasFeature) =>
        editor || hasFeature(ClipSettings.SanitizeFeatureTag(featureTag));

    /// <summary>Names of the files in <paramref name="choice"/>'s source folder that are missing.</summary>
    public static string[] Missing(FfmpegExport choice, Func<string, bool> sourceExists) =>
        Files(choice).Select(f => f.Source).Where(f => !sourceExists(f)).ToArray();
}
