using System.Collections.Generic;
using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Flip;

/// <summary>
/// The Controls of the faces that show (brief godooflip §4.1): created on demand from the page source
/// or the style's cover textures, kept while a slot shows them, and freed when <see cref="Keep"/> no
/// longer lists them. The book owns this cache; slots only attach the Controls.
/// </summary>
public sealed class PageCache
{
    private readonly Dictionary<Face, Control> _pages = new();

    public IFlipBookPages Source { get; private set; }
    public FlipBookStyle Style { get; private set; }

    /// <summary>Faces with a Control right now (for tests and diagnostics).</summary>
    public IReadOnlyCollection<Face> Cached => _pages.Keys;

    /// <summary>Changes the source or style; every cached Control is freed and made again when asked for.</summary>
    public void Reset(IFlipBookPages source, FlipBookStyle style)
    {
        Clear();
        Source = source;
        Style = style;
    }

    /// <summary>The Control for <paramref name="face"/>, made on first use. Null for faces with nothing to draw.</summary>
    public Control Get(Face face)
    {
        if (_pages.TryGetValue(face, out var cached) && GodotObject.IsInstanceValid(cached))
            return cached;
        var made = Make(face);
        if (made != null)
            _pages[face] = made;
        else
            _pages.Remove(face);
        return made;
    }

    /// <summary>True when the face is drawn on paper: content pages and blanks, not covers.</summary>
    public static bool OnPaper(Face face) => face.Kind is FaceKind.Page or FaceKind.Blank;

    /// <summary>Frees the Controls of every face not in <paramref name="showing"/>.</summary>
    public void Keep(IEnumerable<Face> showing)
    {
        var keep = new HashSet<Face>(showing);
        var drop = new List<Face>();
        foreach (var face in _pages.Keys)
            if (!keep.Contains(face))
                drop.Add(face);
        foreach (var face in drop)
            Free(face);
    }

    public void Clear()
    {
        foreach (var face in new List<Face>(_pages.Keys))
            Free(face);
    }

    private void Free(Face face)
    {
        var control = _pages[face];
        _pages.Remove(face);
        if (GodotObject.IsInstanceValid(control))
        {
            control.GetParent()?.RemoveChild(control);
            control.QueueFree();
        }
    }

    private Control Make(Face face)
    {
        switch (face.Kind)
        {
            case FaceKind.Page:
                return Source?.CreatePage(face.Page);
            case FaceKind.FrontCoverOutside:
                return Cover(Style?.FrontCoverOutside, face);
            case FaceKind.FrontCoverInside:
                return Cover(Style?.FrontCoverInside, face);
            case FaceKind.BackCoverInside:
                return Cover(Style?.BackCoverInside, face);
            case FaceKind.BackCoverOutside:
                return Cover(Style?.BackCoverOutside, face);
            default:
                return null; // None, Blank: paper only, or nothing
        }
    }

    /// <summary>A cover texture stretched to the cover; a plain cover colour when the style has none.</summary>
    private Control Cover(Texture2D texture, Face face)
    {
        if (texture != null)
        {
            return new TextureRect
            {
                Name = face.Kind.ToString(),
                Texture = texture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
        }
        return new ColorRect
        {
            Name = face.Kind.ToString(),
            Color = Style?.CoverColour ?? FlipBookStyle.DefaultCoverColour,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }
}
