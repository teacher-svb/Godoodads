using System;
using System.Linq;

namespace Godoodads.Scribe.Core;

/// <summary>Which image addresses may be loaded (brief godooscribe §4.2).</summary>
public static class ImagePolicy
{
    private static readonly string[] Extensions =
        { ".png", ".jpg", ".jpeg", ".webp", ".svg", ".bmp", ".tga", ".exr", ".hdr", ".dds", ".ktx" };

    private const string Root = "res://";

    /// <summary>
    /// True for a <c>res://</c> path of an image file. Godot loads what is in <c>[img]</c> as any resource, and a
    /// resource file can hold a script that runs when it loads. So no other kind of file is let through, and nothing
    /// outside the game: <c>user://</c>, a path on the disk or network, or <c>..</c>. An exported game looks for a
    /// <c>res://</c> path that it doesn't have on the disk, without the <c>res://</c>; so <c>res://C:/a.png</c> and
    /// <c>res:////server/a.png</c> are refused too. A folder next to the game can still be reached.
    /// </summary>
    public static bool IsGameImage(string address)
    {
        if (!address.StartsWith(Root, StringComparison.Ordinal))
            return false;
        string path = address[Root.Length..];
        return !path.Any(c => c is ':' or '\\' || char.IsControl(c)) &&
               !path.Split('/').Any(part => part is "" or "..") &&
               Extensions.Any(extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }
}
