using System;
using System.Collections.Generic;
using System.IO;

namespace Godoodads.Clip.Core;

public enum ClipEncoder
{
    None,
    /// <summary>libopenh264: the LGPL builds that ship (brief godooclip §3).</summary>
    OpenH264,
    /// <summary>libx264: GPL, for developer machines only.</summary>
    X264,
}

/// <summary>
/// Finds ffmpeg, picks the encoder and builds the argument list of the recording process
/// (brief godooclip §4.2). Arguments are a list, never one string, so paths with spaces work.
/// </summary>
public static class FfmpegArgs
{
    /// <summary>
    /// Picks the encoder from the output of <c>ffmpeg -encoders</c>: libopenh264 first, then libx264.
    /// </summary>
    public static ClipEncoder ChooseEncoder(string encodersOutput)
    {
        if (string.IsNullOrEmpty(encodersOutput)) return ClipEncoder.None;
        bool openH264 = false, x264 = false;
        foreach (var raw in encodersOutput.Split('\n'))
        {
            // Lines look like " V....D libx264    libx264 H.264 / AVC ...": flags, name, description.
            var parts = raw.Trim().Split((char[])null, 3, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || parts[0].Length != 6 || parts[0][0] != 'V') continue;
            if (parts[1] == "libopenh264") openH264 = true;
            else if (parts[1] == "libx264") x264 = true;
        }
        return openH264 ? ClipEncoder.OpenH264 : x264 ? ClipEncoder.X264 : ClipEncoder.None;
    }

    /// <summary>
    /// Arguments for raw frames on stdin and MPEG-TS on stdout, one keyframe per second.
    /// </summary>
    public static List<string> Build(ClipEncoder encoder, int width, int height, int fps, string pixFmt)
    {
        if (encoder == ClipEncoder.None) throw new ArgumentException("No encoder.", nameof(encoder));
        var args = new List<string>
        {
            "-hide_banner", "-loglevel", "warning",
            "-f", "rawvideo", "-pix_fmt", pixFmt, "-video_size", $"{width}x{height}",
            "-framerate", fps.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "-i", "pipe:0",
            "-an",
        };
        if (encoder == ClipEncoder.OpenH264)
        {
            // Bitrate mode; the quality settings are checked with a real build in M3.
            args.AddRange(new[] { "-c:v", "libopenh264", "-b:v", "4M" });
        }
        else
        {
            // zerolatency: no lookahead and no B-frames, so frames leave the encoder at once and a
            // save holds the last second. sc_threshold 0: no extra keyframes at scene cuts.
            args.AddRange(new[] { "-c:v", "libx264", "-preset", "ultrafast", "-tune", "zerolatency",
                "-sc_threshold", "0" });
        }
        string gop = fps.ToString(System.Globalization.CultureInfo.InvariantCulture);
        args.AddRange(new[]
        {
            "-g", gop, "-keyint_min", gop, "-pix_fmt", "yuv420p",
            "-flush_packets", "1", "-f", "mpegts", "pipe:1",
        });
        return args;
    }

    /// <summary>
    /// The ffmpeg executable: <paramref name="setting"/> when it is set (an absolute path, already
    /// globalised) and exists, else next to the game's executable, else the first match on PATH. Null if
    /// none exists. <paramref name="settingMissing"/> is true when a set path was not found, so the caller can
    /// warn: a developer's absolute path is usually missing on a tester's machine, where ffmpeg ships next
    /// to the executable.
    /// </summary>
    public static string Locate(string setting, string executableDir, string pathVariable, bool windows,
        Func<string, bool> fileExists, out bool settingMissing)
    {
        settingMissing = false;
        if (!string.IsNullOrWhiteSpace(setting))
        {
            if (fileExists(setting)) return setting;
            settingMissing = true;
        }
        string name = windows ? "ffmpeg.exe" : "ffmpeg";
        if (!string.IsNullOrEmpty(executableDir))
        {
            string local = Path.Combine(executableDir, name);
            if (fileExists(local)) return local;
        }
        if (string.IsNullOrEmpty(pathVariable)) return null;
        foreach (var dir in pathVariable.Split(windows ? ';' : ':', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(dir.Trim().Trim('"'), name);
            if (fileExists(candidate)) return candidate;
        }
        return null;
    }
}
