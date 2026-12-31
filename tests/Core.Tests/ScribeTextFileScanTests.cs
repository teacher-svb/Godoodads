using System;
using System.Linq;
using Godoodads.Scribe.Core;
using Xunit;

namespace Godoodads.Tests;

/// <summary>Which text files a scene or resource uses (AC-9).</summary>
public class ScribeTextFileScanTests
{
    private static string Find(string text, params string[] extensions) =>
        string.Join(" | ", TextFileScan.Find(text, extensions.Length > 0 ? extensions : new[] { "md" }));

    [Theory]
    [InlineData("TextFile = \"res://a.md\"", "res://a.md")]
    [InlineData("[node name=\"L\"]\nTextFile = \"res://docs/my credits.md\"\nx = 1", "res://docs/my credits.md")]
    [InlineData("Files = PackedStringArray(\"res://a.md\", \"res://b.md\", \"res://a.md\")", "res://a.md | res://b.md")]
    [InlineData("D = {\n\"res://k.md\": &\"res://v.md\"\n}", "res://k.md | res://v.md")]
    [InlineData("A = \"res://A.MD\"", "res://A.MD")]
    [InlineData("A = \"res://v1.2/a.b.md\"", "res://v1.2/a.b.md")]
    [InlineData("A = \"res://say \\\"hi\\\".md\"", "res://say \"hi\".md")]
    [InlineData("A = \"res://caf\\u00e9.md\"", "res://café.md")]
    [InlineData("A = \"res://é.md\"", "res://é.md")]
    [InlineData("A = \"ends with a backslash \\\\\"\nB = \"res://b.md\"", "res://b.md")]
    public void Finds(string text, string paths) => Assert.Equal(paths, Find(text));

    [Theory]
    [InlineData("")]
    [InlineData("A = \"res://a.txt\"")]
    [InlineData("A = \"res://a.md.import\"")]
    [InlineData("A = \"res://notes.md/file\"")]
    [InlineData("A = \"res://md\"")]
    [InlineData("A = \"user://a.md\"")]
    [InlineData("A = \"a.md\"")]
    [InlineData("A = \"see res://a.md\"")]
    [InlineData("A = \"res://a.md for more\"")]
    [InlineData("A = \"res://a.png\nand res://b.md\"")]
    [InlineData("A = \"he said \\\"res://a.md\\\" to me\"")]   // quotes inside a longer text
    [InlineData("A = \"res://a.md")]
    [InlineData("A = \"res://a.md\\")]
    [InlineData("A = \"")]
    public void Finds_nothing(string text) => Assert.Equal("", Find(text));

    [Fact]
    public void Looks_for_every_known_extension() =>
        Assert.Equal("res://a.md | res://b.txt", Find("\"res://a.md\" \"res://b.txt\" \"res://c.csv\"", "md", "txt"));

    [Fact]
    public void Broken_and_random_text_never_throws()
    {
        var random = new Random(7);
        string[] parts = { "\"", "\\", "res://", "a", ".md", "\\u", "00e9", "\\U", "D800", "\n", "/" };
        for (int run = 0; run < 20000; run++)
            TextFileScan.Find(string.Concat(Enumerable.Range(0, 12).Select(_ => parts[random.Next(parts.Length)])), new[] { "md" });
    }
}
