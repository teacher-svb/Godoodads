#if TOOLS
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Godoodads.Scribe.Core;

namespace Godoodads.Scribe.Editor;

/// <summary>
/// Ships the text files that the exported scenes and resources use, and the ones in the project setting
/// <see cref="ExtraFilesKey"/> (brief godooscribe §4.6). Godot leaves such files out by itself, because they are
/// not resources.
/// </summary>
[Tool]
public partial class TextFileExportPlugin : EditorExportPlugin
{
    /// <summary>Files to ship whose path is only in code.</summary>
    public const string ExtraFilesKey = "godooscribe/export/extra_files";

    private readonly HashSet<string> _handled = new();

    public override string _GetName() => "GodooscribeTextFiles";

    public override void _ExportBegin(string[] features, bool isDebug, string path, uint flags)
    {
        _handled.Clear();
        foreach (string file in ProjectSettings.GetSetting(ExtraFilesKey, Array.Empty<string>()).AsStringArray())
        {
            if (file.Length > 0)
                Ship(file, $"the project setting '{ExtraFilesKey}'");
        }
    }

    public override void _ExportFile(string path, string type, string[] features)
    {
        foreach (string file in TextFileScan.Find(ReadAsText(path), TextFormats.Extensions))
            Ship(file, $"'{path}'");
    }

    private void Ship(string file, string user)
    {
        if (!_handled.Add(file))
            return;
        if (FileAccess.FileExists(file))
            AddFile(file, FileAccess.GetFileAsBytes(file), false);
        else
            Report($"The text file '{file}', used by {user}, doesn't exist, so it is not in the export.");
    }

    // The text form of a scene or resource; "" for any other file. The first bytes tell them apart, because
    // resources have many extensions.
    private string ReadAsText(string path)
    {
        string start;
        using (var file = FileAccess.Open(path, FileAccess.ModeFlags.Read))
            start = file == null ? "" : Encoding.ASCII.GetString(file.GetBuffer(4));
        return start switch
        {
            "[gd_" => FileAccess.GetFileAsString(path),
            "RSCC" => ConvertToText(path),   // compressed
            "RSRC" when MayNameTextFile(FileAccess.GetFileAsBytes(path)) => ConvertToText(path),
            _ => "",
        };
    }

    // An uncompressed binary resource has its strings as plain bytes. This skips the slow conversion for large ones,
    // such as meshes, that name no text file. The extension alone also occurs by chance in a few MB of numbers.
    private static bool MayNameTextFile(byte[] bytes)
    {
        if (bytes.AsSpan().IndexOf("res://"u8) < 0)
            return false;
        string text = Encoding.Latin1.GetString(bytes);
        return TextFormats.Extensions.Any(extension => text.Contains($".{extension}", StringComparison.OrdinalIgnoreCase));
    }

    private string ConvertToText(string path)
    {
        var resource = ResourceLoader.Load(path, "", ResourceLoader.CacheMode.Ignore);
        string copy = EditorInterface.Singleton.GetEditorPaths().GetCacheDir()
            .PathJoin($"godooscribe_scan_{OS.GetProcessId()}.{(resource is PackedScene ? "tscn" : "tres")}");
        var error = resource == null ? Error.CantOpen : ResourceSaver.Save(resource, copy);
        string text = error == Error.Ok ? FileAccess.GetFileAsString(copy) : "";
        if (FileAccess.FileExists(copy))
            DirAccess.RemoveAbsolute(copy);
        if (error != Error.Ok)
            Report($"Can't look for text files in '{path}' ({error}). Add the ones it uses to the project setting '{ExtraFilesKey}'.");
        return text;
    }

    private void Report(string message) =>
        GetExportPlatform().AddMessage(EditorExportPlatform.ExportMessageType.Error, "godooscribe", message);
}
#endif
