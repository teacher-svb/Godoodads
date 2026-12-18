#if TOOLS
using System;
using System.IO;
using Godot;
using Godoodads.Clip.Core;

namespace Godoodads.Clip.Editor;

/// <summary>
/// Copies ffmpeg and its notices next to the executable, only for export presets with the feature tag
/// <c>godooclip/feature_tag</c> (brief godooclip §4.5). Other presets get nothing; their build keeps the
/// compiled recorder, which starts nothing without the tag (board decision 2026-12-18).
/// </summary>
[Tool]
public partial class GodooclipExportPlugin : EditorExportPlugin
{
    // Variant-typed fields, so they survive an assembly reload between begin and end.
    string _sourceDir = "", _targetDir = "", _platform = "", _binary = "";

    public GodooclipExportPlugin() { }

    /// <summary>Where the fetched builds are; tests point it at a temp folder.</summary>
    public string SourceRoot { get; set; } = ExportChoice.FfmpegFolder;

    public override string _GetName() => "godooclip";

    public override bool _SupportsPlatform(EditorExportPlatform platform) => true;

    public override void _ExportBegin(string[] features, bool isDebug, string path, uint flags)
    {
        _sourceDir = _targetDir = _platform = _binary = "";
        string tag = ProjectSettings.GetSetting(ClipSettings.FeatureTagKey, ClipSettings.DefaultFeatureTag).AsString();
        var choice = ExportChoice.For(features, tag);
        if (choice.Kind == FfmpegExportKind.None) return;
        if (choice.Kind == FfmpegExportKind.Unsupported)
        {
            Report(EditorExportPlatform.ExportMessageType.Warning,
                $"This preset has the '{ClipSettings.SanitizeFeatureTag(tag)}' feature, but godooclip ships ffmpeg " +
                "only for Windows and Linux x86_64; the build will not record unless ffmpeg is on the tester's PATH.");
            return;
        }
        string source = SourceDir(choice);
        var missing = ExportChoice.Missing(choice, f => File.Exists(Path.Combine(source, f)));
        if (missing.Length > 0)
        {
            Report(EditorExportPlatform.ExportMessageType.Error,
                $"ffmpeg for {choice.Platform} is missing ({string.Join(", ", missing)} in {source}). " +
                $"Run '{ExportChoice.FetchCommand}' in the project folder, then export again.");
            return;
        }
        _sourceDir = source;
        _targetDir = Path.GetDirectoryName(Path.GetFullPath(ProjectSettings.GlobalizePath(path))) ?? "";
        _platform = choice.Platform;
        _binary = choice.Binary;
    }

    public override void _ExportEnd()
    {
        if (_sourceDir.Length == 0) return;
        var choice = new FfmpegExport(FfmpegExportKind.Copy, _platform, _binary);
        string error = CopyFiles(choice, _sourceDir, _targetDir);
        if (error != null)
            Report(EditorExportPlatform.ExportMessageType.Error, error);
        _sourceDir = _targetDir = _platform = _binary = "";
    }

    /// <summary>The fetched build's folder for <paramref name="choice"/>, as an absolute path.</summary>
    public string SourceDir(FfmpegExport choice) =>
        Path.Combine(ProjectSettings.GlobalizePath(SourceRoot), choice.Platform);

    /// <summary>
    /// Copies the files of <paramref name="choice"/> from <paramref name="sourceDir"/> into
    /// <paramref name="targetDir"/>; on Linux targets ffmpeg gets its execute bits. Returns an error text or null.
    /// </summary>
    public static string CopyFiles(FfmpegExport choice, string sourceDir, string targetDir)
    {
        try
        {
            Directory.CreateDirectory(targetDir);
            foreach (var (source, target) in ExportChoice.Files(choice))
                File.Copy(Path.Combine(sourceDir, source), Path.Combine(targetDir, target), overwrite: true);
            if (choice.Platform == "linux64" && !OperatingSystem.IsWindows())
                File.SetUnixFileMode(Path.Combine(targetDir, choice.Binary),
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                    UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                    UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"could not copy ffmpeg into {targetDir}: {e.Message}";
        }
    }

    /// <summary>Off in tests, which call the hooks outside an export.</summary>
    public bool ShowInExportLog { get; set; } = true;

    /// <summary>The last message, for tests (outside an export there is no export platform to show it).</summary>
    public string LastMessage { get; private set; } = "";

    void Report(EditorExportPlatform.ExportMessageType type, string text)
    {
        LastMessage = text;
        if (ShowInExportLog) GetExportPlatform()?.AddMessage(type, "godooclip", text);
        if (type == EditorExportPlatform.ExportMessageType.Error) GD.PushError("godooclip: " + text);
        else GD.PushWarning("godooclip: " + text);
    }
}
#endif
