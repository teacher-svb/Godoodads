using System.Collections.Generic;
using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Flip;

/// <summary>
/// The content pages (brief godooflip §4.1): the book's own child Controls. They live the whole time,
/// parked under a hidden holder while they do not show. Covers are not here: the book draws them straight
/// from its style (§4.3). The book owns this cache; slots only attach the Controls.
/// </summary>
public sealed class PageCache
{
    private readonly List<Control> _pages = new();
    private readonly Control _holder;

    /// <param name="holder">Hidden node the pages are parked under while they do not show.</param>
    public PageCache(Control holder) => _holder = holder;

    /// <summary>Content pages 1..N.</summary>
    public IReadOnlyList<Control> Pages => _pages;

    public int PageCount => _pages.Count;

    /// <summary>Changes the pages: every page is parked; pages that were freed are dropped.</summary>
    public void Reset(IEnumerable<Control> pages)
    {
        _pages.Clear();
        foreach (var page in pages)
            if (GodotObject.IsInstanceValid(page) && !page.IsQueuedForDeletion())
                _pages.Add(page);
        foreach (var page in _pages)
            Park(page);
    }

    /// <summary>The Control for <paramref name="face"/>: a content page, else null (blanks are paper only, covers are drawn by the book).</summary>
    public Control Get(Face face)
    {
        if (face.Kind != FaceKind.Page)
            return null;
        var page = face.Page >= 1 && face.Page <= _pages.Count ? _pages[face.Page - 1] : null;
        return GodotObject.IsInstanceValid(page) ? page : null;
    }

    /// <summary>True when the face shows in a page slot, on paper: content pages and blanks, not covers.</summary>
    public static bool OnPaper(Face face) => face.Kind is FaceKind.Page or FaceKind.Blank;

    /// <summary>Parks every page not in <paramref name="showing"/>.</summary>
    public void Keep(IEnumerable<Face> showing)
    {
        var keep = new HashSet<Face>(showing);
        for (int i = 0; i < _pages.Count; i++)
            if (!keep.Contains(Face.Content(i + 1)) && GodotObject.IsInstanceValid(_pages[i]))
                Park(_pages[i]);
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

    /// <summary>Takes <paramref name="control"/> off its slot: a page goes back to the holder.</summary>
    public void Release(Control control)
    {
        if (GodotObject.IsInstanceValid(control) && _pages.Contains(control))
            Park(control);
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
}
