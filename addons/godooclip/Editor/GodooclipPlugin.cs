#if TOOLS
using Godot;
using Godoodads.Clip.Core;

namespace Godoodads.Clip.Editor;

/// <summary>
/// godooclip's editor entry (brief godooclip §5): registers the <c>godooclip/</c> project settings so they
/// show in Project Settings with hints, and adds the <c>Godooclip</c> autoload (<see cref="ClipReporter"/>)
/// while it is enabled. <see cref="ClipRecorder"/> reads them with the same defaults, so it
/// works with the plugin disabled. <see cref="GodooclipExportPlugin"/> copies ffmpeg into playtest exports.
/// </summary>
[Tool]
public partial class GodooclipPlugin : EditorPlugin
{
    public override void _EnterTree()
    {
        // Off: nothing records until the game calls Godooclip.StartRecording().
        Register(ClipSettings.EnabledKey, ClipSettings.DefaultEnabled, Variant.Type.Bool, PropertyHint.None, "");
        Register(ClipSettings.ClipSizeKey, ClipSettings.DefaultClipSize, Variant.Type.Vector2I,
            PropertyHint.None, "");
        Register(ClipSettings.FpsKey, ClipSettings.DefaultFps, Variant.Type.Int,
            PropertyHint.Range, $"{ClipSettings.MinFps},{ClipSettings.MaxFps},1");
        Register(ClipSettings.ClipSecondsKey, ClipSettings.DefaultClipSeconds, Variant.Type.Float,
            PropertyHint.Range, "1,300,1,suffix:s");
        Register(ClipSettings.RecordAudioKey, ClipSettings.DefaultRecordAudio, Variant.Type.Bool,
            PropertyHint.None, "");
        // -1: audio for the whole clip; N: only the clip's last N seconds have sound (silence before).
        Register(ClipSettings.AudioSecondsKey, ClipSettings.DefaultAudioSeconds, Variant.Type.Float,
            PropertyHint.Range, "-1,300,0.5,suffix:s");
        Register(ClipSettings.ReportFolderKey, ClipSettings.DefaultReportFolder, Variant.Type.String,
            PropertyHint.None, "");
        Register(ClipSettings.JpegQualityKey, ClipSettings.DefaultJpegQuality, Variant.Type.Float,
            PropertyHint.Range, "0.1,1,0.05"); // literal: a culture-formatted double could read "0,1"
        Register(ClipSettings.FfmpegPathKey, ClipSettings.DefaultFfmpegPath, Variant.Type.String,
            PropertyHint.GlobalFile, "");
        // Exported builds record only with this feature tag, and only its presets get ffmpeg (§4.5).
        Register(ClipSettings.FeatureTagKey, ClipSettings.DefaultFeatureTag, Variant.Type.String,
            PropertyHint.None, "");
        _export = new GodooclipExportPlugin();
        AddExportPlugin(_export);
    }

    public override void _ExitTree()
    {
        if (_export == null) return;
        RemoveExportPlugin(_export);
        _export = null;
    }

    GodooclipExportPlugin _export;

    const string AutoloadPath = "res://addons/godooclip/Runtime/ClipReporter.cs";

    // The autoload follows the plugin's enabled state (brief godooclip §4.4).
    public override void _EnablePlugin() => AddAutoloadSingleton(ClipReporter.AutoloadName, AutoloadPath);

    public override void _DisablePlugin() => RemoveAutoloadSingleton(ClipReporter.AutoloadName);

    static void Register(string name, Variant value, Variant.Type type, PropertyHint hint, string hintString)
    {
        if (!ProjectSettings.HasSetting(name))
            ProjectSettings.SetSetting(name, value);
        ProjectSettings.SetInitialValue(name, value);
        ProjectSettings.AddPropertyInfo(new Godot.Collections.Dictionary
        {
            { "name", name },
            { "type", (int)type },
            { "hint", (int)hint },
            { "hint_string", hintString },
        });
        ProjectSettings.SetAsBasic(name, true);
    }
}
#endif
