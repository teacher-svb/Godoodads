using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Godoodads.Scribe.Core;

/// <summary>Which link addresses may open in the browser, and how an address is shown (brief godooscribe §4.5).</summary>
public static class LinkPolicy
{
    /// <summary>
    /// True for an absolute http or https address; <paramref name="webAddress"/> is then the address to open, with a
    /// host in other letters than ASCII in its <c>xn--</c> form, so that a look-alike of a known name shows.
    /// Everything else is refused: other schemes (<c>file:</c>, <c>mailto:</c>), relative addresses, spaces, control
    /// and invisible characters, and a user name before the host (<c>https://bank.org@evil.org</c> opens evil.org).
    /// </summary>
    public static bool IsWebAddress(string address, out string webAddress)
    {
        webAddress = null;
        if (string.IsNullOrEmpty(address) || address.EnumerateRunes().Any(rune => Rune.IsWhiteSpace(rune) || IsHidden(rune)))
            return false;
        if (!address.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !address.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return false;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Host.Length == 0 || uri.UserInfo.Length > 0)
            return false;
        try
        {
            webAddress = new UriBuilder(uri) { Host = uri.IdnHost }.Uri.AbsoluteUri;
            return true;
        }
        catch (UriFormatException)
        {
            return false;   // a host without a valid xn-- form
        }
    }

    /// <summary>
    /// The address as a tooltip shows it: for a web address exactly what opens; in any other, control and invisible
    /// characters as <c>\u202E</c>, because some of them change the order in which the rest is drawn.
    /// </summary>
    public static string Display(string address)
    {
        if (IsWebAddress(address, out string webAddress))
            return webAddress;
        var shown = new StringBuilder();
        foreach (var rune in address.EnumerateRunes())
            shown.Append(IsHidden(rune) ? $"\\u{rune.Value:X4}" : rune.ToString());
        return shown.ToString();
    }

    private static bool IsHidden(Rune rune) => Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control
        or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
