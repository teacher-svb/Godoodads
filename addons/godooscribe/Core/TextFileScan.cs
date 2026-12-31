using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Godoodads.Scribe.Core;

/// <summary>Finds the text files that a scene or resource uses, for the export plugin (brief godooscribe §4.6).</summary>
public static class TextFileScan
{
    private const string Root = "res://";

    /// <summary>
    /// The paths in the text of a <c>.tscn</c> or <c>.tres</c> file: every quoted string that is, as a whole, a
    /// <c>res://</c> path with one of the extensions (without a dot). Each path once, in the order of the text. A
    /// path inside a longer text is not a use of that file.
    /// </summary>
    public static IReadOnlyList<string> Find(string resourceText, IEnumerable<string> extensions)
    {
        var known = new HashSet<string>(extensions, StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>();
        var paths = new List<string>();
        int i = 0;
        while (i < resourceText.Length && (i = resourceText.IndexOf('"', i)) >= 0)
        {
            int start = ++i;
            while (i < resourceText.Length && resourceText[i] != '"')
                i += resourceText[i] == '\\' ? 2 : 1;
            if (i >= resourceText.Length)
                break;   // a string without an end
            int length = i++ - start;
            if (string.CompareOrdinal(resourceText, start, Root, 0, Root.Length) != 0)
                continue;
            string path = Unescape(resourceText.Substring(start, length));
            int dot = path.LastIndexOf('.');
            if (dot > path.LastIndexOf('/') && !path.Contains('\n') && known.Contains(path.Substring(dot + 1)) && seen.Add(path))
                paths.Add(path);
        }
        return paths;
    }

    // The escapes that Godot reads in a string of a text resource.
    private static string Unescape(string text)
    {
        if (!text.Contains('\\'))
            return text;
        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] != '\\' || i + 1 == text.Length)
            {
                result.Append(text[i]);
                continue;
            }
            char c = text[++i];
            int digits = c == 'u' ? 4 : c == 'U' ? 6 : 0;
            if (digits > 0 && i + digits < text.Length &&
                int.TryParse(text.AsSpan(i + 1, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code) &&
                Rune.IsValid(code))
            {
                result.Append(new Rune(code).ToString());
                i += digits;
                continue;
            }
            result.Append(c switch { 'b' => '\b', 't' => '\t', 'n' => '\n', 'f' => '\f', 'r' => '\r', _ => c });
        }
        return result.ToString();
    }
}
