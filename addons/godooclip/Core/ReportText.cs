using System;
using System.Collections.Generic;
using System.Text;

namespace Godoodads.Clip.Core;

/// <summary>
/// The text of a report's <c>message.txt</c> (brief godooclip §4.4): the playtester's message, then a line
/// <c>---</c> and one <c>key: value</c> line per field. Line breaks become <c>\n</c>; continuation lines of a
/// value are indented by two spaces, and a key loses colons and line breaks, so every field stays one entry.
/// </summary>
public static class ReportText
{
    public const string NoMessage = "(no message)";

    public static string Build(string message, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var text = new StringBuilder();
        string body = Normalize(message ?? "").Trim();
        text.Append(body.Length == 0 ? NoMessage : body).Append("\n\n---\n");
        foreach (var (key, value) in fields)
        {
            string k = Normalize(key ?? "").Replace("\n", " ").Replace(":", "").Trim();
            if (k.Length == 0) continue;
            string v = Normalize(value ?? "").TrimEnd().Replace("\n", "\n  ");
            text.Append(k).Append(": ").Append(v).Append('\n');
        }
        return text.ToString();
    }

    static string Normalize(string s) => s.Replace("\r\n", "\n").Replace('\r', '\n');
}
