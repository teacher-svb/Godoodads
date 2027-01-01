#if TOOLS
using System;
using Godot;

namespace Godoodads.Scribe.Editor;

/// <summary>
/// godooscribe's editor entry (brief godooscribe §4.6): the export plugin that ships text files, and its project
/// setting. <see cref="ScribeLabel"/> also works with the plugin disabled, but then an exported game misses its files.
/// </summary>
[Tool]
public partial class GodooscribePlugin : EditorPlugin
{
    private TextFileExportPlugin _exportPlugin;

    public override void _EnterTree()
    {
        const string key = TextFileExportPlugin.ExtraFilesKey;
        var none = Array.Empty<string>();
        if (!ProjectSettings.HasSetting(key))
            ProjectSettings.SetSetting(key, none);
        ProjectSettings.SetInitialValue(key, none);
        ProjectSettings.AddPropertyInfo(new Godot.Collections.Dictionary
        {
            { "name", key },
            { "type", (int)Variant.Type.PackedStringArray },
            { "hint", (int)PropertyHint.TypeString },
            { "hint_string", $"{(int)Variant.Type.String}/{(int)PropertyHint.File}:*" },
        });
        ProjectSettings.SetAsBasic(key, true);

        _exportPlugin = new TextFileExportPlugin();
        AddExportPlugin(_exportPlugin);
    }

    public override void _ExitTree()
    {
        if (_exportPlugin != null)
            RemoveExportPlugin(_exportPlugin);
        _exportPlugin = null;
    }
}
#endif
