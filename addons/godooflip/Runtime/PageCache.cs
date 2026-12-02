using System.Collections.Generic;
using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Flip;

/// <summary>
/// The Controls of the faces that show (brief godooflip §4.1). Content pages are the book's own child
/// Controls: they live the whole time, parked under a hidden holder while they do not show. Covers are
/// made from the style's textures on demand and freed when <see cref="Keep"/> no longer lists them. The
/// book owns this cache; slots only attach the Controls.
/// </summary>
public sealed class PageCache
{
    private readonly Dictionary<Face, Control> _covers = new();
    private readonly List<Control> _pages = new();
    private readonly Control _holder;

    /// <param name="holder">Hidden node the pages are parked under while they do not show.</param>
    public PageCache(Control holder) => _holder = holder;

    public FlipBookStyle Style { get; private set; }

    /// <summary>Content pages 1..N.</summary>
    public IReadOnlyList<Control> Pages => _pages;

    public int PageCount => _pages.Count;

    /// <summary>Cover faces with a Control right now (for tests and diagnostics).</summary>
    public IReadOnlyCollection<Face> CachedCovers => _covers.Keys;

    /// <summary>
    /// Changes the pages or style: every page is parked, every cover freed and made again when asked for.
    /// Pages that were freed are dropped.
    /// </summary>
    public void Reset(IEnumerable<Control> pages, FlipBookStyle style)
    {
        ClearCovers();
        _pages.Clear();
        foreach (var page in pages)
            if (GodotObject.IsInstanceValid(page) && !page.IsQueuedForDeletion())
                _pages.Add(page);
        foreach (var page in _pages)
            Park(page);
        Style = style;
    }

    /// <summary>The Control for <paramref name="face"/>. Null for faces with nothing to draw.</summary>
    public Control Get(Face face)
    {
        if (face.Kind == FaceKind.Page)
        {
            var page = face.Page >= 1 && face.Page <= _pages.Count ? _pages[face.Page - 1] : null;
            return GodotObject.IsInstanceValid(page) ? page : null;
        }
        if (_covers.TryGetValue(face, out var cached) && GodotObject.IsInstanceValid(cached))
            return cached;
        var made = MakeCover(face);
        if (made != null)
            _covers[face] = made;
        else
            _covers.Remove(face);
        return made;
    }

    /// <summary>True when the face is drawn on paper: content pages and blanks, not covers.</summary>
    public static bool OnPaper(Face face) => face.Kind is FaceKind.Page or FaceKind.Blank;

    /// <summary>Parks every page and frees every cover not in <paramref name="showing"/>.</summary>
    public void Keep(IEnumerable<Face> showing)
    {
        var keep = new HashSet<Face>(showing);
        for (int i = 0; i < _pages.Count; i++)
            if (!keep.Contains(Face.Content(i + 1)) && GodotObject.IsInstanceValid(_pages[i]))
                Park(_pages[i]);
        var drop = new List<Face>();
        foreach (var face in _covers.Keys)
            if (!keep.Contains(face))
                drop.Add(face);
        foreach (var face in drop)
            FreeCover(face);
    }

    /// <summary>Takes <paramref name="page"/> out of the book: off its slot or the holder, not freed.</summary>
    public bool Remove(Control page)
    {
        if (!_pages.Remove(page))
            return false;
        if (GodotObject.IsInstanceValid(page))
            page.GetParent()?.RemoveChild(page);
        return true;
    }

    /// <summary>Takes <paramref name="control"/> off its slot: a page goes back to the holder, a cover stays for the slot to drop.</summary>
    public void Release(Control control)
    {
        if (GodotObject.IsInstanceValid(control) && _pages.Contains(control))
            Park(control);
    }

    public void ClearCovers()
    {
        foreach (var face in new List<Face>(_covers.Keys))
            FreeCover(face);
    }

    /// <summary>
    /// Moves a page under the holder. <see cref="Node.Reparent"/> keeps its scene owner and unique names
    /// (and those of the nodes inside it); a remove and add would clear them.
    /// </summary>
    private void Park(Control page)
    {
        var parent = page.GetParent();
        if (parent == _holder)
            return;
        if (parent == null)
            _holder.AddChild(page);
        else
            page.Reparent(_holder, keepGlobalTransform: false);
    }

    private void FreeCover(Face face)
    {
        var control = _covers[face];
        _covers.Remove(face);
        if (GodotObject.IsInstanceValid(control))
        {
            // Out of the tree once removed, so it can go now (a queued free would linger as an orphan).
            control.GetParent()?.RemoveChild(control);
            control.Free();
        }
    }

    private Control MakeCover(Face face)
    {
        switch (face.Kind)
        {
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
