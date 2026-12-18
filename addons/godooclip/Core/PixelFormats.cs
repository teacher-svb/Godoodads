using Godot;

namespace Godoodads.Clip.Core;

/// <summary>
/// Maps the RenderingDevice format of the captured texture to ffmpeg's rawvideo <c>pix_fmt</c>
/// (brief godooclip §4.1, pitfall §6.3: never assume RGBA8).
/// </summary>
public static class PixelFormats
{
    /// <summary>
    /// The ffmpeg pix_fmt and bytes per pixel for <paramref name="format"/>, or false for a format the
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
}
