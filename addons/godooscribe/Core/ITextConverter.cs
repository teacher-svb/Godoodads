namespace Godoodads.Scribe.Core;

/// <summary>
/// A text format as BBCode for a RichTextLabel (brief godooscribe §4.1). A converter gets its own options in its
/// constructor and uses no Godot types, so a new format doesn't touch the others and is tested without the engine.
/// </summary>
public interface ITextConverter
{
    /// <summary>The text as BBCode; empty for an empty text.</summary>
    string Convert(string text);
}
