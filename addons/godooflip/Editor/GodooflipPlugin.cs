#if TOOLS
using Godot;

namespace Godoodads.Flip.Editor;

/// <summary>
/// godooflip's editor entry (brief godooflip §5). <see cref="FlipBook"/> and <see cref="FlipBookStyle"/>
/// are global classes, so they appear in Add Child Node and the resource picker on their own; the
/// plugin adds nothing else to the editor.
/// </summary>
[Tool]
public partial class GodooflipPlugin : EditorPlugin
{
}
#endif
