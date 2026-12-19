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
    public const string AudioSecondsKey = "godooclip/audio_seconds";
    public const string ReportFolderKey = "godooclip/report_folder";
    public const string EnabledKey = "godooclip/enabled";
    public const string FeatureTagKey = "godooclip/feature_tag";
    public const string JpegQualityKey = "godooclip/jpeg_quality";

    public static readonly Vector2I DefaultClipSize = new(854, 480);
    public const int DefaultFps = 20;
    public const double DefaultClipSeconds = 30;
    public const string DefaultFfmpegPath = "";
    public const bool DefaultRecordAudio = true;
    /// <summary>Negative: the audio covers the whole clip.</summary>
    public const double DefaultAudioSeconds = -1;
    public const string DefaultReportFolder = "user://playtest";
    /// <summary>
    /// Off: the autoload records nothing until the game calls <c>StartRecording()</c> (board decision
    /// 2026-12-19, <c>clp-m2-save-popup</c>), so enabling the addon costs nothing by itself.
    /// </summary>
    public const bool DefaultEnabled = false;
    /// <summary>
    /// Exported builds record only with this feature tag, and only export presets with it get ffmpeg
    /// (brief godooclip §4.5). Editor runs always may record.
    /// </summary>
    public const string DefaultFeatureTag = "playtest";

    /// <summary>JPEG quality of the clip frames (brief §4.6: 0.75 keeps small HUD text readable, ~13.5 MB per 30 s).</summary>
    public const double DefaultJpegQuality = 0.75;
    public const double MinJpegQuality = 0.1, MaxJpegQuality = 1.0;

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

    /// <summary>
    /// Seconds of audio a clip keeps, at its end (board decision 2026-12-18, <c>clp-m1-audio-length</c>):
    /// negative or NaN keeps the whole clip, 0 keeps none, anything else is capped at the clip length.
    /// </summary>
    public static double SanitizeAudioSeconds(double audioSeconds, double clipSeconds) =>
        double.IsNaN(audioSeconds) || audioSeconds < 0 ? clipSeconds : Math.Min(audioSeconds, clipSeconds);

    /// <summary>
    /// Seconds the audio ring holds: the clip plus 2 s of slack (the video ring can hold up to one GOP more)
    /// for whole-clip audio, else exactly the audio kept, so only the clip's last seconds are audible.
    /// </summary>
    public static double AudioRingSeconds(double audioSeconds, double clipSeconds) =>
        audioSeconds >= clipSeconds ? clipSeconds + 2 : audioSeconds;

    /// <summary>Where report folders go; empty or blank gives the default.</summary>
    public static string SanitizeReportFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return DefaultReportFolder;
        folder = folder.Trim().Replace('\\', '/');
        // Trailing slashes go, but never those of a root: "user://", "res://", "/", "C:/".
        int scheme = folder.IndexOf("://", System.StringComparison.Ordinal);
        int keep = scheme >= 0 ? scheme + 3 : folder.Length >= 3 && folder[1] == ':' && folder[2] == '/' ? 3 : 1;
        int end = folder.Length;
        while (end > keep && folder[end - 1] == '/') end--;
        return folder[..end];
    }

    /// <summary>The JPEG quality, clamped to 0.1–1; not a finite number gives the default.</summary>
    public static double SanitizeJpegQuality(double quality) =>
        double.IsFinite(quality) ? Math.Clamp(quality, MinJpegQuality, MaxJpegQuality) : DefaultJpegQuality;

    /// <summary>The feature tag, trimmed; empty or blank gives the default.</summary>
    public static string SanitizeFeatureTag(string tag) =>
        string.IsNullOrWhiteSpace(tag) ? DefaultFeatureTag : tag.Trim();

    static int Even(int v) => v & ~1;
}
