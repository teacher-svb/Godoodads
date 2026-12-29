using System.Linq;
using System.Threading.Tasks;
using Godoodads.Scribe.Core;
using Xunit;

namespace Godoodads.Tests;

/// <summary>The checks that came with the converter from Edugame, with their expected output unchanged (AC-2).</summary>
public class ScribeMarkdownTests
{
    // As Edugame shows its credits.
    private static readonly MarkdownToBbcodeOptions Credits = new()
    {
        KeepLineBreaks = true, LinesAboveHeading = 2, LinesBelowHeading = 0, RuleAsSpace = true,
    };

    private static string Standard(string markdown) =>
        new MarkdownToBbcodeConverter(new MarkdownToBbcodeOptions { BaseFontSize = 40 }).Convert(markdown);

    [Fact]
    public void Credits_options_keep_lines_and_use_rules_as_space() => Assert.Equal(
        "[b]One[/b]\nname\nother [lb]x[rb]\n\n[b]b[/b] and [i]i[/i]\n\n\n[b]Two[/b]\nlast\n\n\nend",
        new MarkdownToBbcodeConverter(Credits).Convert(
            "\uFEFF## One\r\n\r\nname\r\nother [x]\n\n\n\n**b** and *i*\n## Two\nlast\n\n---\n\nend\n"));

    [Theory]
    [InlineData("# T\na\nb", "[font_size=64][b]T[/b][/font_size]\n\na b")]
    [InlineData("- a\n  1. b\n  2. c\n- d", "[ul]a\n[ol]b\nc[/ol]\nd[/ul]")]
    [InlineData("> a\n> b", "[indent]a\nb[/indent]")]
    [InlineData("| A | B |\n|---|---|\n| 1 |",
        "[table=2][cell padding=0,0,24,0][b]A[/b][/cell][cell padding=0,0,24,0][b]B[/b][/cell][cell padding=0,0,24,0]1[/cell][cell padding=0,0,24,0][/cell][/table]")]
    [InlineData("[**b** `c`](https://example.org \"t\")", "[url=https://example.org][b]b[/b] [code]c[/code][/url]")]
    [InlineData("**a *b* c** ***d*** ~~e~~", "[b]a [i]b[/i] c[/b] [i][b]d[/b][/i] [s]e[/s]")]
    [InlineData("---\n```\n[b]\n```", "[hr]\n\n[code][lb]b[rb][/code]")]
    public void Standard_markdown(string markdown, string expected) => Assert.Equal(expected, Standard(markdown));

    // Used to loop forever: a mark without text started no block, and no paragraph took it either.
    [Fact(Timeout = 5000)]
    public async Task Marks_without_text_end() =>
        Assert.Equal("-\n\n##\n\nend", await Task.Run(() => Standard("- \n\n## \n\nend")));

    [Fact]
    public void Core_uses_no_godot_type() => Assert.DoesNotContain(
        typeof(ITextConverter).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(ITextConverter).Namespace)
            .SelectMany(t => t.GetMembers((System.Reflection.BindingFlags)60))
            .SelectMany(m => m switch
            {
                System.Reflection.MethodInfo method => method.GetParameters().Select(p => p.ParameterType).Append(method.ReturnType),
                System.Reflection.FieldInfo field => new[] { field.FieldType },
                _ => System.Array.Empty<System.Type>(),
            }),
        type => type.Namespace?.StartsWith("Godot", System.StringComparison.Ordinal) == true
                && !type.Namespace.StartsWith("Godoodads", System.StringComparison.Ordinal));
}
