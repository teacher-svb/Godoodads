using Godoodads.Scribe.Core;
using Xunit;

namespace Godoodads.Tests;

/// <summary>Only absolute web addresses may open in the browser (AC-7).</summary>
public class ScribeLinkPolicyTests
{
    [Theory]
    [InlineData("https://example.org", "https://example.org/")]
    [InlineData("HTTP://Example.org/a?b=c#d", "http://example.org/a?b=c#d")]
    [InlineData("https://w.org/Conway%27s_Game", "https://w.org/Conway%27s_Game")]
    [InlineData("http://localhost:8080/x", "http://localhost:8080/x")]
    [InlineData("http://[::1]:8080/x", "http://[::1]:8080/x")]
    [InlineData("https://b\u0430nk.org/", "https://xn--bnk-6cd.org/")]   // a Cyrillic a
    [InlineData("https://example.org/caf\u00e9", "https://example.org/caf%C3%A9")]
    public void Opens(string address, string opened)
    {
        Assert.True(LinkPolicy.IsWebAddress(address, out string web));
        Assert.Equal(opened, web);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("example.org")]
    [InlineData("//example.org")]
    [InlineData("/etc/passwd")]
    [InlineData("#heading")]
    [InlineData("res://credits.md")]
    [InlineData("file:///etc/passwd")]
    [InlineData("mailto:a@example.org")]
    [InlineData("javascript:alert(1)")]
    [InlineData("steam://run/1")]
    [InlineData("https:example.org")]
    [InlineData("https://")]
    [InlineData(" https://example.org")]
    [InlineData("https://example.org/a b")]
    [InlineData("https://example.org/\n--flag")]
    [InlineData("https://bank.org@evil.org")]
    [InlineData("https://\u202Eevil.org/gro.knab")]   // draws as https://bank.org/gro.live
    [InlineData("https://bank\u200B.org")]
    [InlineData("https://example.org/\U000E0041")]
    public void Refuses(string address) => Assert.False(LinkPolicy.IsWebAddress(address, out _));

    [Theory]
    [InlineData("HTTPS://Example.org", "https://example.org/")]
    [InlineData("res://credits.md", "res://credits.md")]
    [InlineData("https://\u202Eevil.org/gro.knab", @"https://\u202Eevil.org/gro.knab")]
    [InlineData("mailto:a\n\u200Bb", @"mailto:a\u000A\u200Bb")]
    public void Shows_what_opens_and_no_hidden_characters(string address, string shown) =>
        Assert.Equal(shown, LinkPolicy.Display(address));
}
