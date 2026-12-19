using System;
using Godot;

namespace Godoodads.Clip.Core;

/// <summary>
/// Maps the RenderingDevice format of the captured texture to its pixel layout, <c>rgba</c> or <c>bgra</c>
/// (brief godooclip §4.1, pitfall §6.3: never assume RGBA8).
/// </summary>
public static class PixelFormats
{
    /// <summary>
    /// The pixel layout and bytes per pixel for <paramref name="format"/>, or false for a format the
    /// recorder does not handle. sRGB and UNORM variants hold the same bytes; the encoder treats both as
    /// display-ready colour. The recorder's own SubViewport is never HDR, so 8-bit is all it meets; float
    /// formats would hold linear light and need a conversion first, so they are not mapped.
    /// </summary>
    public static bool TryGet(RenderingDevice.DataFormat format, out string pixFmt, out int bytesPerPixel)
    {
        switch (format)
        {
            case RenderingDevice.DataFormat.R8G8B8A8Unorm:
            case RenderingDevice.DataFormat.R8G8B8A8Srgb:
                pixFmt = "rgba";
                bytesPerPixel = 4;
                return true;
            case RenderingDevice.DataFormat.B8G8R8A8Unorm:
            case RenderingDevice.DataFormat.B8G8R8A8Srgb:
                pixFmt = "bgra";
                bytesPerPixel = 4;
                return true;
            default:
                pixFmt = null;
                bytesPerPixel = 0;
                return false;
        }
    }

    /// <summary>
    /// Copies <c>bgra</c> pixels into <c>rgba</c> order for Godot's <c>Image</c>, which has no BGRA format.
    /// <c>rgba</c> frames go to the encoder as they are: Godot's own conversion to RGB in C++ is faster than a
    /// C# loop (measured in <c>clp-m3-mjpeg-runtime</c>).
    /// </summary>
    public static void BgraToRgba(ReadOnlySpan<byte> source, Span<byte> target)
    {
        if (target.Length < source.Length) throw new ArgumentException("The target is too small.", nameof(target));
        var src = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(source[..(source.Length / 4 * 4)]);
        var dst = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(target);
        // Little-endian BGRA as a uint is 0xAARRGGBB; swapping bytes 0 and 2 gives 0xAABBGGRR, RGBA in memory.
        for (int i = 0; i < src.Length; i++)
        {
            uint p = src[i];
            dst[i] = (p & 0xFF00FF00u) | ((p >> 16) & 0xFFu) | ((p & 0xFFu) << 16);
        }
    }
}
