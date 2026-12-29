using System;
using System.Collections.Generic;
using System.Linq;

namespace Godoodads.Scribe;

/// <summary>
/// The known text formats by file extension (brief godooscribe §4.3). A new format is a converter class, an
/// options resource and one line in <see cref="Formats"/>; a game can add its own with <see cref="Register"/>.
/// </summary>
public static class TextFormats
{
    private static readonly SortedDictionary<string, Func<TextFormatOptions>> Formats = new(StringComparer.OrdinalIgnoreCase)
    {
        ["md"] = () => new MarkdownOptions(),
    };

    /// <summary>The extensions, without a dot.</summary>
    public static IReadOnlyList<string> Extensions => Formats.Keys.ToArray();

    /// <summary>Adds a format, or replaces the one with this extension.</summary>
    public static void Register(string extension, Func<TextFormatOptions> createDefaultOptions) =>
        Formats[extension.TrimStart('.')] = createDefaultOptions;

    /// <summary>The default options of the format with this extension; null when there is none.</summary>
    public static TextFormatOptions DefaultOptions(string extension) =>
        Formats.TryGetValue(extension ?? "", out var create) ? create() : null;
}
