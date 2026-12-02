using Godot;

namespace Godoodads.Flip;

/// <summary>
/// A fixed list of content pages (brief godooflip §4.1): each entry is a <see cref="Texture2D"/> (shown
/// scaled to the page, keeping its aspect) or a <see cref="PackedScene"/> whose root is a Control. An
/// empty entry is a page with paper only.
/// </summary>
[Tool]
[GlobalClass]
public partial class FlipBookPageList : Resource, IFlipBookPages
{
    [Export]
    public Godot.Collections.Array<Resource> Pages { get; set; } = new();

    public int PageCount => Pages?.Count ?? 0;

    public Control CreatePage(int page)
    {
        if (page < 1 || page > PageCount)
            return null;
        switch (Pages[page - 1])
        {
            case null:
                return null;
            case Texture2D texture:
                return new TextureRect
                {
                    Texture = texture,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
            case PackedScene scene:
                var node = scene.Instantiate();
                if (node is Control control)
                    return control;
                GD.PushError($"godooflip: page {page} ({scene.ResourcePath}) has a {node.GetClass()} root; a page scene needs a Control root.");
                node.Free();
                return null;
            case var other:
                GD.PushError($"godooflip: page {page} is a {other.GetClass()}; use a Texture2D or a PackedScene.");
                return null;
        }
    }
}
