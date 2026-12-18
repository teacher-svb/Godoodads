#if TOOLS
using Godot;
using Godoodads.Clip.Core;

namespace Godoodads.Clip.Editor;

/// <summary>
/// godooclip's editor entry (brief godooclip §5): registers the <c>godooclip/</c> project settings so they
/// show in Project Settings with hints. <see cref="ClipRecorder"/> reads them with the same defaults, so it
/// works with the plugin disabled. The export hook follows in M3.
/// </summary>
[Tool]
public partial class GodooclipPlugin : EditorPlugin
{
    public override void _EnterTree()
    {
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
        Register(ClipSettings.FfmpegPathKey, ClipSettings.DefaultFfmpegPath, Variant.Type.String,
            PropertyHint.GlobalFile, "");
    }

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
