using System;
using Godot;

namespace Godoodads.Flip.Core;

/// <summary>
/// Where the book's parts go in its rect (brief godooflip §4.1 Thickness, §4.3), in the book's own units
/// with y down. The rect holds the open book: two covers joined by the spine, each cover a page plus the
/// overhang on its top, bottom and outer side, and above them room for the tallest pile
/// (<see cref="Reserve"/>), so the book never jumps. The boards sit half the spine's width off the middle;
/// the pages meet in the middle, over the spine. Heights above the book lift things up the screen.
/// </summary>
public readonly record struct BookLayout(Vector2 Size, float Overhang, float Reserve, float Spine = 0f)
{
    /// <summary>Half the spine: how far each board sits off the middle.</summary>
    public float HalfSpine => Spine / 2;

    /// <summary>One page: half the width less the overhang; the height less the reserve and both overhangs.</summary>
    public Vector2 PageSize => new(
        Math.Max(Size.X / 2 - Overhang, 1f),
        Math.Max(Size.Y - Reserve - 2 * Overhang, 1f));

    /// <summary>
    /// One cover: from its edge of the spine to the page's outer edge plus the overhang, and the page's
    /// height plus the overhang at the top and bottom. The page reaches half the spine past it, to the middle.
    /// </summary>
    public Vector2 CoverSize => new(
        Math.Max(PageSize.X + Overhang - HalfSpine, 1f),
        PageSize.Y + 2 * Overhang);

    /// <summary>The spine, where both halves meet.</summary>
    public float SpineX => Size.X / 2;

    /// <summary>The top of a page lying at height 0.</summary>
    public float PageTop => Reserve + Overhang;

    /// <summary>The top of a cover lying at height 0.</summary>
    public float CoverTop => Reserve;

    /// <summary>The page rect of one half lying at <paramref name="height"/>.</summary>
    public Rect2 Page(bool right, float height) =>
        new(new Vector2(right ? SpineX : SpineX - PageSize.X, PageTop - height), PageSize);

    /// <summary>The cover rect of one half lying at <paramref name="height"/>: against the spine, not the middle.</summary>
    public Rect2 Cover(bool right, float height) =>
        new(new Vector2(right ? SpineX + HalfSpine : SpineX - HalfSpine - CoverSize.X, CoverTop - height), CoverSize);

    /// <summary>The spine strip between the boards, lying at <paramref name="height"/>.</summary>
    public Rect2 SpineStrip(float height) =>
        new(new Vector2(SpineX - HalfSpine, CoverTop - height), new Vector2(Spine, CoverSize.Y));

    /// <summary>
    /// How far the book slides sideways on <paramref name="spread"/> so what shows is centred: a closed book
    /// shows one cover, half the rect from the centre (§4.3). Open spreads are centred as they are.
    /// </summary>
    public float Offset(Spreads spreads, int spread)
    {
        if (spread == Spreads.ClosedFront)
            return -(HalfSpine + CoverSize.X / 2);
        if (spread == spreads.ClosedBack)
            return HalfSpine + CoverSize.X / 2;
        return 0f;
    }
}
