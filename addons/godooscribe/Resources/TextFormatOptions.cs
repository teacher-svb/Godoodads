using Godot;
using Godoodads.Scribe.Core;

namespace Godoodads.Scribe;

/// <summary>
/// The options of one text format as a resource, so the inspector can edit them (brief godooscribe §4.3). A
/// property's setter calls <see cref="Resource.EmitChanged"/>, so a <see cref="ScribeLabel"/> converts again.
/// </summary>
[Tool]
[GlobalClass]
public abstract partial class TextFormatOptions : Resource
{
    /// <summary>A converter with these options.</summary>
    public abstract ITextConverter CreateConverter();
}
