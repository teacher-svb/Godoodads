namespace Godoodads.Scribe.Core;

/// <summary>How <see cref="MarkdownToBbcodeConverter"/> writes its BBCode (brief godooscribe §4.2).</summary>
public sealed class MarkdownToBbcodeOptions
{
    /// <summary>Brackets in the text show as typed; off, BBCode in the Markdown keeps working.</summary>
    public bool EscapeLiteralBrackets { get; set; } = true;
    /// <summary>Every line break in a paragraph stays one; off, its lines are joined, as in standard Markdown.</summary>
    public bool KeepLineBreaks { get; set; }
    /// <summary>The label's normal font size, for larger headings (# is 1.6 times this); 0: headings are only bold.</summary>
    public int BaseFontSize { get; set; }
    /// <summary>Blank lines above a heading (and in place of a rule, see <see cref="RuleAsSpace"/>).</summary>
    public int LinesAboveHeading { get; set; } = 1;
    /// <summary>Blank lines under a heading.</summary>
    public int LinesBelowHeading { get; set; } = 1;
    /// <summary><c>---</c> only leaves the space of a heading, without a line.</summary>
    public bool RuleAsSpace { get; set; }
}
