using Godot;

namespace Godoodads.Flip;

/// <summary>
/// Where a <see cref="FlipBook"/> gets its content pages (brief godooflip §4.1). Implement it to build
/// pages from your own data (text, drawings); <see cref="FlipBookPageList"/> covers a fixed list of
/// textures and scenes. Covers come from the book's <see cref="FlipBookStyle"/>.
/// </summary>
public interface IFlipBookPages
{
    /// <summary>The number of content pages, N. Page 1 is the first right-hand page.</summary>
    int PageCount { get; }

    /// <summary>
    /// A new Control for content page <paramref name="page"/> (1 to N), or null for an empty page (paper
    /// only). The book sizes it to the page, owns it, and frees it when the page no longer shows. Call
    /// <c>FlipBook.RefreshPage</c> after changing it, or add it to <c>PageSlot.LiveGroup</c> to have it
    /// drawn every frame while it shows.
    /// </summary>
    Control CreatePage(int page);
}
