using Godot;
using Godoodads.Scribe.Core;

namespace Godoodads.Scribe;

/// <summary>How Markdown is shown: the options of <see cref="MarkdownToBbcodeOptions"/>, with the same defaults.</summary>
[Tool]
[GlobalClass]
public partial class MarkdownOptions : TextFormatOptions
{
    private readonly MarkdownToBbcodeOptions _options = new();

    /// <summary>Brackets in the text show as typed; off, BBCode in the Markdown keeps working. Leave it on for text from others.</summary>
    [Export]
    public bool EscapeLiteralBrackets
    {
        get => _options.EscapeLiteralBrackets;
        set { _options.EscapeLiteralBrackets = value; EmitChanged(); }
    }

    /// <summary>Every line break in a paragraph stays one; off, its lines are joined, as in standard Markdown.</summary>
    [Export]
    public bool KeepLineBreaks
    {
        get => _options.KeepLineBreaks;
        set { _options.KeepLineBreaks = value; EmitChanged(); }
    }

    /// <summary>The label's normal font size, for larger headings (# is 1.6 times this); 0: headings are only bold.</summary>
    [ExportGroup("Headings")]
    [Export(PropertyHint.Range, "0,100,1,or_greater,suffix:px")]
    public int BaseFontSize
    {
        get => _options.BaseFontSize;
        set { _options.BaseFontSize = Mathf.Max(value, 0); EmitChanged(); }
    }

    /// <summary>Blank lines above a heading (and in place of a rule, see <see cref="RuleAsSpace"/>).</summary>
    [Export(PropertyHint.Range, "0,10,1")]
    public int LinesAboveHeading
    {
        get => _options.LinesAboveHeading;
        set { _options.LinesAboveHeading = Mathf.Max(value, 0); EmitChanged(); }
    }

    /// <summary>Blank lines under a heading.</summary>
    [Export(PropertyHint.Range, "0,10,1")]
    public int LinesBelowHeading
    {
        get => _options.LinesBelowHeading;
        set { _options.LinesBelowHeading = Mathf.Max(value, 0); EmitChanged(); }
    }

    /// <summary><c>---</c> only leaves the space of a heading, without a line.</summary>
    [Export]
    public bool RuleAsSpace
    {
        get => _options.RuleAsSpace;
        set { _options.RuleAsSpace = value; EmitChanged(); }
    }

    public override ITextConverter CreateConverter() => new MarkdownToBbcodeConverter(_options);
}
