using System;
using Godot;

namespace Godoodads.Clip.Core;

/// <summary>
/// The project settings under <c>godooclip/</c> (brief godooclip §5), their defaults and their checks.
/// The recorder reads them with these defaults, so it works with the plugin disabled.
/// </summary>
public static class ClipSettings
{
    public const string ClipSizeKey = "godooclip/clip_size";
    public const string FpsKey = "godooclip/fps";
    public const string ClipSecondsKey = "godooclip/clip_seconds";
    public const string FfmpegPathKey = "godooclip/ffmpeg_path";
    public const string RecordAudioKey = "godooclip/record_audio";

    public static readonly Vector2I DefaultClipSize = new(854, 480);
    public const int DefaultFps = 20;
    public const double DefaultClipSeconds = 30;
    public const string DefaultFfmpegPath = "";
    public const bool DefaultRecordAudio = true;

    public const int MinSide = 16;
    public const int MaxSide = 4096;
    public const int MinFps = 1;
    public const int MaxFps = 120;

    /// <summary>
    /// H.264 in yuv420p needs even sides, so odd sizes are rounded down; sides are clamped to
    /// [<see cref="MinSide"/>, <see cref="MaxSide"/>].
    /// </summary>
    public static Vector2I SanitizeSize(Vector2I size) =>
        new(Even(Math.Clamp(size.X, MinSide, MaxSide)), Even(Math.Clamp(size.Y, MinSide, MaxSide)));

    public static int SanitizeFps(int fps) => Math.Clamp(fps, MinFps, MaxFps);

    /// <summary>At least one second; NaN and non-positive values give the default.</summary>
    public static double SanitizeSeconds(double seconds) =>
        double.IsFinite(seconds) && seconds > 0 ? Math.Max(1, seconds) : DefaultClipSeconds;

    static int Even(int v) => v & ~1;
}
