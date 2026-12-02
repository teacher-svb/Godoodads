using Godot;
using Godoodads.Flip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooflip §4.1 Thickness and §4.3: where pages and covers go in the book's rect.
public class FlipBookLayoutTests
{
    private static readonly BookLayout Book = new(new Vector2(800, 560), Overhang: 10, Reserve: 20);

    [Fact]
    public void Pages_and_covers_fill_the_open_book()
    {
        Assert.Equal(new Vector2(390, 520), Book.PageSize);
        Assert.Equal(new Vector2(400, 540), Book.CoverSize);
        // Both covers side by side fill the width; a cover at height 0 reaches the bottom.
        Assert.Equal(new Rect2(0, 20, 400, 540), Book.Cover(right: false, 0));
        Assert.Equal(new Rect2(400, 20, 400, 540), Book.Cover(right: true, 0));
        Assert.Equal(560f, Book.Cover(right: true, 0).End.Y);
    }

    [Fact]
    public void A_page_sits_inside_its_cover_against_the_spine()
    {
        var page = Book.Page(right: true, 0);
        var cover = Book.Cover(right: true, 0);
        Assert.Equal(new Rect2(400, 30, 390, 520), page);
        Assert.Equal(cover.Position.X, page.Position.X); // no overhang at the spine
        Assert.Equal(cover.End.X - 10, page.End.X);
        Assert.Equal(cover.Position.Y + 10, page.Position.Y);
        Assert.Equal(new Rect2(10, 30, 390, 520), Book.Page(right: false, 0));
    }

    [Fact]
    public void Height_lifts_up_the_screen_and_the_tallest_pile_fits()
    {
        Assert.Equal(25f, Book.Page(right: true, 5).Position.Y);
        Assert.Equal(0f, Book.Cover(right: true, Book.Reserve).Position.Y);
    }

    [Fact]
    public void A_closed_book_is_centred_on_its_cover()
    {
        var spreads = new Spreads(6);
        Assert.Equal(-200f, Book.Offset(spreads, Spreads.ClosedFront));
        Assert.Equal(200f, Book.Offset(spreads, spreads.ClosedBack));
        Assert.Equal(0f, Book.Offset(spreads, 1));
        Assert.Equal(0f, Book.Offset(spreads, spreads.LastOpen));
        // The front cover, slid by the offset, is centred in the rect.
        var cover = Book.Cover(right: true, 0);
        Assert.Equal(Book.Size.X / 2, cover.GetCenter().X + Book.Offset(spreads, Spreads.ClosedFront));
    }

    [Fact]
    public void Without_overhang_or_thickness_the_pages_fill_the_rect()
    {
        var flat = new BookLayout(new Vector2(800, 560), 0, 0);
        Assert.Equal(new Rect2(0, 0, 400, 560), flat.Page(right: false, 0));
        Assert.Equal(flat.PageSize, flat.CoverSize);
    }

    [Fact]
    public void The_spine_joins_the_boards_and_the_pages_meet_over_it()
    {
        var book = new BookLayout(new Vector2(800, 560), Overhang: 10, Reserve: 20, Spine: 12);
        Assert.Equal(new Vector2(390, 520), book.PageSize);
        Assert.Equal(new Rect2(406, 20, 394, 540), book.Cover(right: true, 0));
        Assert.Equal(new Rect2(0, 20, 394, 540), book.Cover(right: false, 0));
        Assert.Equal(new Rect2(394, 20, 12, 540), book.SpineStrip(0));
        Assert.Equal(new Rect2(400, 30, 390, 520), book.Page(right: true, 0)); // still from the middle
        Assert.Equal(book.Cover(right: true, 0).End.X - 10, book.Page(right: true, 0).End.X); // overhang kept
        // Closed: centred on the cover, which sits half the spine off the middle.
        var spreads = new Spreads(4);
        var cover = book.Cover(right: true, 0);
        Assert.Equal(400f, cover.GetCenter().X + book.Offset(spreads, Spreads.ClosedFront));
        Assert.Equal(400f, book.Cover(right: false, 0).GetCenter().X + book.Offset(spreads, spreads.ClosedBack));
    }

    [Fact]
    public void A_tiny_rect_keeps_pages_at_least_one_unit()
    {
        var tiny = new BookLayout(new Vector2(10, 10), 20, 20);
        Assert.Equal(new Vector2(1, 1), tiny.PageSize);
    }
}
