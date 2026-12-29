using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Godoodads.Scribe.Core;
using Xunit;

namespace Godoodads.Tests;

/// <summary>Backslash escapes (AC-3), and addresses that can't end their tag (AC-4).</summary>
public class ScribeMarkdownEscapeTests
{
    private const string Cell = "[cell padding=0,0,24,0]";

    private static string Convert(string markdown, bool escapeBrackets = true) =>
        new MarkdownToBbcodeConverter(new MarkdownToBbcodeOptions { EscapeLiteralBrackets = escapeBrackets }).Convert(markdown);

    [Theory]
    [InlineData(@"2 \* 3 \* 4", "2 * 3 * 4")]
    [InlineData(@"\*not italic\*", "*not italic*")]
    [InlineData(@"\_a\_ \~~b\~~ \`c\`", "_a_ ~~b~~ `c`")]
    [InlineData(@"\[a](b)", "[lb]a[rb](b)")]
    [InlineData(@"\\*a*", @"\[i]a[/i]")]
    [InlineData(@"C:\dir\", @"C:\dir\")]                          // before a letter or at the end: a backslash
    [InlineData(@"`a\*b`", @"[code]a\*b[/code]")]
    [InlineData("```\na\\*b\n```", @"[code]a\*b[/code]")]
    [InlineData(@"**a \* b**", "[b]a * b[/b]")]
    [InlineData(@"*a\*b*", "[i]a*b[/i]")]
    [InlineData(@"[a\]b](https://x.org/a\)b)", "[url=https://x.org/a)b]a[rb]b[/url]")]
    [InlineData(@"# a \# b", "[b]a # b[/b]")]
    [InlineData(@"- a \* b", "[ul]a * b[/ul]")]
    [InlineData(@"\# a", "# a")]
    [InlineData(@"\- a", "- a")]
    [InlineData(@"1\. a", "1. a")]
    [InlineData(@"\> a", "> a")]
    [InlineData(@"\---", "---")]
    [InlineData("\\```", "```")]
    public void Backslash_gives_the_character(string markdown, string expected) => Assert.Equal(expected, Convert(markdown));

    [Fact]
    public void Escaped_bracket_stays_literal_when_bbcode_is_allowed() =>
        Assert.Equal("[color=red]a[/color] [lb]b[rb]", Convert(@"[color=red]a[/color] \[b\]", escapeBrackets: false));

    [Theory]
    [InlineData("| a \\| b | `c\\|d` |\n|---|---|\n| e \\|", "[b]a | b[/b]", "[b][code]c|d[/code][/b]", "e |", "")]
    [InlineData("a | b\n---|---\n|| \\*c", "[b]a[/b]", "[b]b[/b]", "*c", "")]
    public void Escaped_pipe_stays_in_its_cell(string markdown, params string[] cells) =>
        Assert.Equal($"[table=2]{Cell}{string.Join($"[/cell]{Cell}", cells)}[/cell][/table]", Convert(markdown));

    [Fact]
    public void Line_with_only_an_escaped_pipe_is_no_table() => Assert.Equal("a | b\n\n[hr]", Convert("a \\| b\n---"));

    [Theory]
    [InlineData("[x](https://a][b]evil)", "[url=https://a%5D%5Bb%5Devil]x[/url]")]
    [InlineData("<https://a][b]evil>", "[url=https://a%5D%5Bb%5Devil]https://a[rb][lb]b[rb]evil[/url]")]
    [InlineData("![x](res://a[/img][b]y)", "[img]res://a%5B/img%5D%5Bb%5Dy[/img]")]
    [InlineData("[x](a`b c`d)", "[url=a`b%20c`d]x[/url]")]          // code in an address is part of the address
    [InlineData("[x](![`c`](b))", "[url=!%5B`c`%5D(b)]x[/url]")]
    [InlineData("[w](https://w.org/Conway's_Game)", "[url=https://w.org/Conway%27s_Game]w[/url]")]
    [InlineData("[x](https://a\"b) \" tooltip=c", "[url=https://a%22b]x[/url] \" tooltip=c")]
    [InlineData("<https://w.org/Conway's\"Game>", "[url=https://w.org/Conway%27s%22Game]https://w.org/Conway's\"Game[/url]")]
    [InlineData("![x](res://it's.png)", "[img]res://it's.png[/img]")]
    [InlineData("[![i](res://i.png)](https://a)", "[url=https://a][img]res://i.png[/img][/url]")]
    public void Address_stays_inside_its_tag(string markdown, string expected)
    {
        Assert.Equal(expected, Convert(markdown));
        Assert.Equal(expected, Convert(markdown, escapeBrackets: false));
    }

    [Fact]
    public void Placeholder_characters_in_the_text_stay_as_typed() =>
        Assert.Equal("[code]a[/code] \uE0000\uE001 \uE0007\uE001 [code]\uE0000\uE001[/code]",
            Convert("`a` \uE0000\uE001 \uE0007\uE001 `\uE0000\uE001`"));

    // Random Markdown with the characters that matter: it ends, and only tags the converter writes come out, balanced.
    [Fact(Timeout = 60000)]
    public Task Random_text_gives_only_whole_tags_of_our_own() => Task.Run(() =>
    {
        string[] bits = { "*", "**", "_", "__", "~~", "`", "```", "[", "]", "(", ")", "](", "![", "<https://", ">", "\\", "|",
            "|---|", "- ", "1. ", "# ", "\n", "\n\n", " ", "a", "b7", "[/url]", "[b]", "\"", "'", "\uE000", "\uE001", "0", "---" };
        var tag = new Regex(@"\[(/?)(b|i|s|code|url|img|ul|ol|indent|table|cell|hr|lb|rb)(?:[= ][^\[\]]*)?\]");
        var random = new Random(1);
        for (int run = 0; run < 10_000; run++)
        {
            var text = new StringBuilder();
            for (int n = random.Next(1, 25); n > 0; n--)
                text.Append(bits[random.Next(bits.Length)]);
            string bbcode = Convert(text.ToString());
            Assert.False(tag.Replace(bbcode, "").AsSpan().IndexOfAny('[', ']') >= 0, $"stray bracket: {text} => {bbcode}");
            // Godot skips a ] between quotes, so no tag may have one inside
            Assert.False(tag.Matches(bbcode).Any(m => m.Value.AsSpan().IndexOfAny('"', '\'') >= 0), $"quote in a tag: {text} => {bbcode}");
            foreach (string name in new[] { "code", "url", "img", "b", "i", "s", "cell" })
                Assert.True(bbcode.Split($"[{name}]").Length + bbcode.Split($"[{name}=").Length + bbcode.Split($"[{name} ").Length - 2
                            == bbcode.Split($"[/{name}]").Length,
                    $"unbalanced {name}: {text} => {bbcode}");
        }
    });

    public static TheoryData<string, string> HostileTexts() => new()
    {
        { "open links", Repeat("[a](", 40_000) },
        { "open links with titles", Repeat("[a](b \"", 40_000) },
        { "open brackets", Repeat("[", 40_000) },
        { "open images", Repeat("![a", 40_000) },
        { "open autolinks", Repeat("<https://", 40_000) },
        { "backticks", Repeat("`", 40_000) },
        { "uneven backticks", Repeat("``a`", 40_000) },
        { "stars", Repeat("*a", 40_000) },
        { "rule with an end", Repeat("* ", 40_000) + "x" },
        { "spaces in a heading", "# a" + Repeat(" ", 40_000) + "b" },
        { "pipes in a row", "|a|" + Repeat("|", 40_000) + "x\n|---|" },
        { "huge table", Repeat("a|", 12_000) + "\n|---|\n" + Repeat("|\n", 12_000) },
        { "deep list", string.Concat(Enumerable.Range(0, 3_000).Select(n => new string(' ', n) + "- a\n")) },
    };

    // Each took seconds, gigabytes or the whole stack before the limits; together they now take well under a second.
    [Theory(Timeout = 5000)]
    [MemberData(nameof(HostileTexts))]
    public async Task Hostile_text_is_quick_and_stays_small(string what, string markdown)
    {
        string bbcode = await Task.Run(() => Convert(markdown));
        Assert.True(bbcode.Length < markdown.Length * 10L + 1000, $"{what}: {bbcode.Length} characters");
    }

    [Fact]
    public void Deeper_list_items_stay_on_the_last_level()
    {
        string bbcode = Convert(string.Concat(Enumerable.Range(0, 40).Select(n => new string(' ', n) + $"- a{n}\n")));
        Assert.Equal(32, bbcode.Split("[ul]").Length - 1);
        Assert.All(Enumerable.Range(0, 40), n => Assert.Contains($"a{n}", bbcode));
    }

    private static string Repeat(string part, int length) => string.Concat(Enumerable.Repeat(part, length / part.Length));
}
