using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Godoodads.Scribe.Core;

/// <summary>
/// Markdown as BBCode for a Godot RichTextLabel: headings, bold, italic, strikethrough, code, lists, quotes (indented),
/// tables, rules, links and images. A backslash before punctuation gives that character. A link is only clickable when the label's <c>meta_clicked</c> is handled.
/// </summary>
public sealed class MarkdownToBbcodeConverter : ITextConverter
{
    // Limits for hostile text; more is shown as plain text (cells of all tables
    // together), or on the deepest level (list)
    private const int MaxTableCells = 10_000;
    private const int MaxListDepth = 32;

    private readonly MarkdownToBbcodeOptions _options;

    public MarkdownToBbcodeConverter(MarkdownToBbcodeOptions options = null)
    {
        _options = options ?? new MarkdownToBbcodeOptions();
    }

    public string Convert(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return string.Empty;

        var lines = markdown.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n')
                            .Split('\n');

        string headingGap = new('\n', _options.LinesAboveHeading + 1);
        var output = new System.Text.StringBuilder();
        string gap = "";   // between the last block and the next
        int i = 0;
        int cellsLeft = MaxTableCells;
        int plainTableEnd = 0;   // the lines before it belong to a table that was too large

        void Add(string block, bool heading = false)
        {
            if (output.Length > 0)
                output.Append(heading ? headingGap : gap);
            output.Append(block);
            gap = heading ? new string('\n', _options.LinesBelowHeading + 1) : "\n\n";
        }

        while (i < lines.Length)
        {
            var line = lines[i];

            if (string.IsNullOrWhiteSpace(line))
            {
                i++;
                continue;
            }

            // Fenced code block
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                var code = new List<string>();
                i++;
                while (i < lines.Length && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    code.Add(lines[i]);
                    i++;
                }
                i++; // closing fence
                Add($"[code]{Escape(string.Join("\n", code))}[/code]");
                continue;
            }

            // Heading
            var heading = Regex.Match(line, @"^(#{1,6})\s+(.+)$");
            if (heading.Success)
            {
                string text = heading.Groups[2].Value.TrimEnd();   // not in the regex: slow on many spaces
                string title = $"[b]{ProcessInline(text.Length > 0 ? text : " ")}[/b]";
                if (_options.BaseFontSize > 0)
                {
                    float scale = heading.Groups[1].Length switch
                    {
                        1 => 1.6f,
                        2 => 1.35f,
                        3 => 1.2f,
                        _ => 1f
                    };
                    title = $"[font_size={(int)MathF.Round(_options.BaseFontSize * scale)}]{title}[/font_size]";
                }
                Add(title, heading: true);
                i++;
                continue;
            }

            // Horizontal rule
            if (Regex.IsMatch(line.Trim(), @"^(\*\s*){3,}$|^(_\s*){3,}$|^(-\s*){3,}$"))
            {
                if (_options.RuleAsSpace)
                    gap = headingGap;
                else
                    Add("[hr]");
                i++;
                continue;
            }

            // Blockquote
            if (line.TrimStart().StartsWith('>'))
            {
                var quoteLines = new List<string>();
                while (i < lines.Length && lines[i].TrimStart().StartsWith('>'))
                {
                    quoteLines.Add(Regex.Replace(lines[i].TrimStart(), @"^>\s?", ""));
                    i++;
                }
                var inner = string.Join("\n", quoteLines.Select(ProcessInline));
                Add($"[indent]{inner}[/indent]");
                continue;
            }

            // Table
            if (i >= plainTableEnd && HasPipe(line) && i + 1 < lines.Length &&
                Regex.IsMatch(lines[i + 1].Trim(), @"^\|?\s*:?-{3,}.*$") &&
                TryRenderTable(lines, ref i, ref cellsLeft, ref plainTableEnd, out string table))
            {
                Add(table);
                continue;
            }

            // List
            if (Regex.IsMatch(line, @"^\s*([-+*]|\d+[.)])\s+\S"))
            {
                Add(RenderList(lines, ref i));
                continue;
            }

            // Paragraph: always takes its first line, or a mark without text ("- ", "## ") would never be passed
            var paragraph = new List<string>();
            do
            {
                paragraph.Add(ProcessInline(lines[i].Trim()));
                i++;
            }
            while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]) && !IsBlockStart(lines[i]));
            Add(string.Join(_options.KeepLineBreaks ? "\n" : " ", paragraph));
        }

        return output.ToString();
    }

    private bool IsBlockStart(string line)
    {
        return line.TrimStart().StartsWith("```") ||
               Regex.IsMatch(line, @"^#{1,6}\s+") ||
               line.TrimStart().StartsWith('>') ||
               Regex.IsMatch(line, @"^\s*([-+*]|\d+[.)])\s+\S") ||
               Regex.IsMatch(line.Trim(), @"^(\*\s*){3,}$|^(_\s*){3,}$|^(-\s*){3,}$");
    }

    private bool TryRenderTable(string[] lines, ref int i, ref int cellsLeft, ref int plainTableEnd, out string table)
    {
        table = null;
        int end = i + 2;   // after the header and the separator row
        while (end < lines.Length && HasPipe(lines[end]))
            end++;

        var header = SplitTableRow(lines[i]);
        long cells = (long)header.Length * (end - i - 1);
        if (cells > cellsLeft)
        {
            plainTableEnd = end;
            return false;
        }
        cellsLeft -= (int)cells;

        var rows = lines[(i + 2)..end].Select(SplitTableRow);
        i = end;

        var sb = new System.Text.StringBuilder($"[table={header.Length}]");
        foreach (var cell in header)
            AddCell($"[b]{ProcessInline(cell)}[/b]");
        foreach (var row in rows)
            for (int column = 0; column < header.Length; column++)   // a row with too few or too many cells would shift the rest
                AddCell(column < row.Length ? ProcessInline(row[column]) : "");
        table = sb.Append("[/table]").ToString();
        return true;

        void AddCell(string content) => sb.Append($"[cell padding=0,0,24,0]{content}[/cell]");
    }

    private static bool HasPipe(string line) => Regex.IsMatch(line, @"(?<!\\)\|");

    // \| is a pipe in a cell, also inside code: a table has no other way to write one
    private static string[] SplitTableRow(string row)
    {
        row = row.Trim().TrimStart('|');
        int end = row.Length;
        while (end > 0 && row[end - 1] == '|' && (end == 1 || row[end - 2] != '\\'))
            end--;
        return Regex.Split(row[..end], @"(?<!\\)\|")
                    .Select(c => c.Trim().Replace(@"\|", "|"))
                    .ToArray();
    }

    private sealed class ListItem
    {
        public int Indent;
        public bool Ordered;
        public string Text = string.Empty;
        public List<ListItem> Children = new();
    }

    private string RenderList(string[] lines, ref int i)
    {
        var flat = new List<ListItem>();

        while (i < lines.Length)
        {
            var m = Regex.Match(lines[i], @"^(\s*)([-+*]|\d+[.)])\s+(.+)$");
            if (!m.Success) break;

            flat.Add(new ListItem
            {
                Indent = m.Groups[1].Value.Length,
                Ordered = char.IsDigit(m.Groups[2].Value[0]),
                Text = m.Groups[3].Value
            });
            i++;
        }

        var root = new List<ListItem>();
        var stack = new List<ListItem>();

        foreach (var item in flat)
        {
            while (stack.Count >= MaxListDepth || (stack.Count > 0 && stack[^1].Indent >= item.Indent))
                stack.RemoveAt(stack.Count - 1);

            if (stack.Count == 0) root.Add(item);
            else stack[^1].Children.Add(item);

            stack.Add(item);
        }

        return RenderListNodes(root);
    }

    private string RenderListNodes(List<ListItem> items)
    {
        // Godot marks every line between the list tags: no line breaks next to the tags
        var parts = new List<string>();
        int idx = 0;

        while (idx < items.Count)
        {
            bool ordered = items[idx].Ordered;
            var entries = new List<string>();

            while (idx < items.Count && items[idx].Ordered == ordered)
            {
                var item = items[idx];
                entries.Add(ProcessInline(item.Text));
                if (item.Children.Count > 0)
                    entries.Add(RenderListNodes(item.Children));
                idx++;
            }

            string tag = ordered ? "ol" : "ul";
            parts.Add($"[{tag}]{string.Join("\n", entries)}[/{tag}]");
        }

        return string.Join("\n", parts);
    }

    // A finished piece of BBCode, and the Markdown it came from (an address needs that, not the BBCode)
    private readonly record struct Piece(string Bbcode, string Source);

    private string ProcessInline(string text)
    {
        // Finished pieces wait outside the text as \uE000<index>\uE001, so no later step changes them
        var pieces = new List<Piece>();

        string Hold(string bbcode, string source)
        {
            pieces.Add(new Piece(bbcode, source));
            return $"\uE000{pieces.Count - 1}\uE001";
        }

        string Fill(string held, Func<Piece, string> part) =>
            Regex.Replace(held, @"\uE000(\d+)\uE001", m => part(pieces[int.Parse(m.Groups[1].Value)]));

        string Finish(string held) => Fill(held, piece => piece.Bbcode);
        string Source(string held) => Fill(held, piece => piece.Source);

        // Backslash escapes and inline code, whichever starts first: a backslash in code is just a backslash.
        // Also the two marks above when the text itself has them (icon fonts use these characters).
        text = Regex.Replace(text, @"\\([!-/:-@\[-`{-~])|(`+)([^`]+?)\2|[\uE000\uE001]", m =>
            m.Groups[1].Success ? Hold(Escape(m.Groups[1].Value), m.Groups[1].Value)
            : m.Groups[2].Success ? Hold($"[code]{Escape(m.Groups[3].Value)}[/code]", m.Value)
            : Hold(m.Value, m.Value));

        // The lengths are limited because every [ or < without an end would search the
        // rest of the line, and (?>) skips retries that can't match
        // Images: ![alt](url), only the alt text when the image may not be loaded
        text = Regex.Replace(text, @"!\[((?>[^\]]{0,2000}))\]\(((?>[^)\s]{1,2000}))\)", m =>
        {
            string address = Source(m.Groups[2].Value);
            return Hold(ImagePolicy.IsGameImage(address) ? $"[img]{EscapeAddress(address)}[/img]" : Finish(Emphasis(m.Groups[1].Value)),
                        Source(m.Value));
        });

        // Links: [text](url)
        text = Regex.Replace(text, @"\[((?>[^\]]{1,2000}))\]\(((?>[^)\s]{1,2000}))(?:\s+""[^""]*"")?\)", m =>
            Hold($"[url={EscapeTagAddress(Source(m.Groups[2].Value))}]{Finish(Emphasis(m.Groups[1].Value))}[/url]", Source(m.Value)));

        // Autolinks: <https://...>
        text = Regex.Replace(text, @"<(https?://[^>\s]{1,2000})>", m =>
        {
            string address = Source(m.Groups[1].Value);
            return Hold($"[url={EscapeTagAddress(address)}]{Escape(address)}[/url]", Source(m.Value));
        });

        return Finish(Emphasis(text));
    }

    // A [ would start a tag
    private static string EscapeAddress(string address) =>
        Regex.Replace(address.Replace("[", "%5B").Replace("]", "%5D"), @"\s", m => Uri.EscapeDataString(m.Value));

    // Inside a tag a ] would end it, and what follows would be read as BBCode. A quote does the opposite: Godot
    // skips every ] up to the next quote, so the tag would run on through the text after it.
    private static string EscapeTagAddress(string address) =>
        EscapeAddress(address).Replace("\"", "%22").Replace("'", "%27");

    // Brackets first, so the tags added after it stay tags; bold, then italic, then strikethrough
    private string Emphasis(string text)
    {
        if (_options.EscapeLiteralBrackets)
            text = Escape(text);
        text = Wrap(text, @"\*\*(?!\*)((?:[^*]|\*(?!\*))+?)\*\*", "b");
        text = Wrap(text, @"__([^_]+?)__", "b");
        text = Wrap(text, @"(?<!\*)\*([^*\n]+?)\*(?!\*)", "i");
        text = Wrap(text, @"(?<!\w)_([^_]+?)_(?!\w)", "i");
        return Wrap(text, @"~~([^~]+?)~~", "s");
    }

    // Marks that would cross tags added before, as in **a *b** c*, stay as typed: Godot can't read crossing tags
    private static string Wrap(string text, string pattern, string tag) =>
        Regex.Replace(text, pattern, m => ClosesItsTags(m.Groups[1].Value) ? $"[{tag}]{m.Groups[1].Value}[/{tag}]" : m.Value);

    private static bool ClosesItsTags(string text)
    {
        var open = new Stack<string>();
        foreach (Match tag in Regex.Matches(text, @"\[(/?)([bis])\]"))
        {
            if (tag.Groups[1].Length == 0)
                open.Push(tag.Groups[2].Value);
            else if (!open.TryPop(out string name) || name != tag.Groups[2].Value)
                return false;
        }
        return open.Count == 0;
    }

    /// <summary>Plain text for a BBCode label: brackets as <c>[lb]</c> / <c>[rb]</c>.</summary>
    public static string Escape(string plain) =>
        plain.Replace("[", "\u0001").Replace("]", "[rb]").Replace("\u0001", "[lb]");
}
