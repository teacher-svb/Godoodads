namespace Godoodads.Tests.Flip;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Flip;
using static GdUnit4.Assertions;

// Brief godooflip §4.1 Thickness and §4.3: each half is a pile (board, sheets, page, top board), and a
// closed book is centred on its cover.
[TestSuite]
[RequireGodotRuntime]
public class PageStackLayoutTests
{
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    // 800 × 560, 3 sheets of 2 px, boards of 4 px, 10 px overhang: the closed pile is 2·4 + 3·2 = 14 px,
    // so pages are 390 × (560 − 14 − 20) = 390 × 526 and a page at height 0 has its top at 14 + 10 = 24.
    private static FlipBookStyle Style(float sheet = 2f, float board = 4f, float overhang = 10f, float spine = 0f) => new()
    {
        TurnDuration = 0.05f,
        SheetThickness = sheet,
        CoverThickness = board,
        CoverOverhang = overhang,
        SpineWidth = spine,
    };

    private static FlipBook MakeBook(FlipBookStyle style, int pages = 6, int start = 1)
    {
        var book = AutoFree(new FlipBook { Size = new Vector2(800, 560), Style = style, StartSpread = start });
        for (int i = 1; i <= pages; i++)
            book.AddChild(new Label { Text = $"Page {i}" });
        Tree.Root.AddChild(book);
        return book;
    }

    private static async Task Settle(FlipBook book)
    {
        ulong end = Time.GetTicksMsec() + 3000;
        while (book.IsTurning && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.IsTurning).IsFalse();
    }

    [TestCase]
    public async Task Pages_lie_on_their_piles_at_rest_and_during_a_turn()
    {
        var book = MakeBook(Style());
        // Spread 1: the left half is the bare front board (inside up), the right the board and 3 sheets.
        AssertThat(book.LeftHalf.PageRect).IsEqual(new Rect2());
        AssertThat(book.LeftHalf.BoardRect).IsEqual(new Rect2(0, 10, 400, 546));
        AssertThat(book.RightHalf.PageRect).IsEqual(new Rect2(400, 14, 390, 526));
        AssertThat(book.RightHalf.SheetEdgeRect).IsEqual(new Rect2(400, 540, 390, 6));
        AssertThat(book.Offset).IsEqual(0f);

        book.Next(); // the first sheet lifts off: 2 sheets left on the right
        AssertThat(book.RightHalf.PageRect.Position.Y).IsEqual(16f);
        await Settle(book);
        AssertThat(book.LeftHalf.PageRect).IsEqual(new Rect2(10, 18, 390, 526)); // board + 1 sheet
        AssertThat(book.RightHalf.PageRect.Position.Y).IsEqual(16f);           // board + 2 sheets
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public async Task A_closed_book_stands_on_one_half_centred_and_slides_open()
    {
        var style = Style();
        style.TurnDuration = 0.5f; // slow enough to catch the slide mid-way
        var book = MakeBook(style, start: 0);
        AssertThat(book.LeftHalf.BoardRect).IsEqual(new Rect2());
        AssertThat(book.RightHalf.TopBoardRect).IsEqual(new Rect2(400, 0, 400, 546)); // the front cover on top of it all
        AssertThat(book.RightHalf.PageRect).IsEqual(new Rect2());                    // under the cover
        AssertThat(book.Offset).IsEqual(-200f);                                       // centred on the cover

        book.Next(); // opens
        ulong end = Time.GetTicksMsec() + 2000;
        while (book.Offset == -200f && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.Offset).IsGreater(-200f); // strictly between: it slides, not snaps on landing
        AssertThat(book.Offset).IsLess(0f);
        await Settle(book);
        AssertThat(book.Offset).IsEqual(0f);
        AssertThat(book.RightHalf.TopBoardRect).IsEqual(new Rect2());

        book.Close(toFront: false); // to the back: centred the other way
        await Settle(book);
        AssertThat(book.CurrentSpread).IsEqual(book.Spreads.ClosedBack);
        AssertThat(book.Offset).IsEqual(200f);
        AssertThat(book.LeftHalf.TopBoardRect).IsEqual(new Rect2(0, 0, 400, 546));
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public async Task Pages_stay_on_whole_pixels_with_a_fractional_sheet_thickness()
    {
        var book = MakeBook(Style(sheet: 0.6f, board: 2.5f, overhang: 7.3f), pages: 7);
        for (int spread = 1; spread <= book.Spreads.LastOpen; spread++)
        {
            book.GoToSpread(spread, animated: false);
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            foreach (var (name, rect) in new[] { ("left", book.LeftHalf.PageRect), ("right", book.RightHalf.PageRect) })
            {
                if (rect.Size == Vector2.Zero)
                    continue; // a bare board
                AssertThat(rect.Position).OverrideFailureMessage($"{name} page on spread {spread}").IsEqual(rect.Position.Round());
                AssertThat(rect.Size).OverrideFailureMessage($"{name} page size on spread {spread}").IsEqual(rect.Size.Round());
            }
        }
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public async Task The_spine_joins_the_boards_while_both_halves_have_one()
    {
        var style = Style(spine: 12f);
        style.TurnDuration = 0.5f; // slow enough to catch the cover mid-way
        var book = MakeBook(style, start: 0);
        AssertThat(book.SpineRect).IsEqual(new Rect2()); // closed: one half only
        book.Next(); // the front cover turns on its edge of the spine, which crosses the strip
        AssertThat(book.SpineRect).IsEqual(new Rect2()); // at the start the hinge is on the right board's edge
        ulong end = Time.GetTicksMsec() + 2000;
        while (book.SpineRect.Size.X == 0f && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        // Mid-turn: the strip reaches from the right board's edge (406) to the hinge, so nothing shows through.
        var swing = book.SpineRect;
        AssertThat(swing.End.X).IsEqual(406f);
        AssertThat(swing.Size.X).IsGreater(0f);
        AssertThat(swing.Size.X).IsLessEqual(12f);
        AssertThat(swing.Position.Y).IsEqual(10f);
        await Settle(book);
        // Open: between the boards (6 px each side of the middle), at board height (4 px).
        AssertThat(book.SpineRect).IsEqual(new Rect2(394, 10, 12, 546));
        AssertThat(book.LeftHalf.BoardRect).IsEqual(new Rect2(0, 10, 394, 546));
        AssertThat(book.RightHalf.BoardRect).IsEqual(new Rect2(406, 10, 394, 546));
        AssertThat(book.RightHalf.PageRect.Position.X).IsEqual(400f); // the pages meet over it
        book.Next(); // a page turning: still shown
        AssertThat(book.SpineRect.Size.X).IsEqual(12f);
        await Settle(book);
        // Closed on the back: centred on the back cover, which sits half the spine off the middle.
        book.Close(toFront: false);
        await Settle(book);
        AssertThat(book.SpineRect).IsEqual(new Rect2());
        AssertThat(book.Offset).IsEqual(6f + 394f / 2);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public void A_resized_closed_book_stays_centred_on_whole_pixels()
    {
        var book = MakeBook(Style(spine: 12f), start: 0);
        AssertThat(book.Offset).IsEqual(-(6f + 394f / 2));
        book.Size = new Vector2(1200, 560); // cover 594 wide
        AssertThat(book.Offset).IsEqual(-(6f + 594f / 2));
        book.Size = new Vector2(810, 560);  // cover 399 wide: 6 + 199.5 would be a half pixel
        AssertThat(book.Offset).IsEqual(Mathf.Round(book.Offset));
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public async Task A_cover_keeps_its_edge_band_where_it_lifts_off_and_lands()
    {
        var style = Style();
        style.TurnDuration = 0.5f;
        var book = MakeBook(style, start: 0);
        book.Next(); // the front cover lifts off the closed book: 14 px pile, 10 px under it
        AssertThat(book.LiftFromRect).IsEqual(new Rect2(400, 546, 400, 4));
        AssertThat(book.LiftToRect).IsEqual(new Rect2()); // not yet
        await Settle(book);
        AssertThat(book.LiftFromRect).IsEqual(new Rect2());
        AssertThat(book.LeftHalf.BoardRect).IsEqual(new Rect2(0, 10, 400, 546)); // landed: its own board band takes over
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public async Task Without_the_spine_strip_paper_stops_at_the_board()
    {
        var book = MakeBook(Style(spine: 12f), start: 0);
        AssertThat(book.RightHalf.PaperClip.Position.X).IsEqual(406f); // closed: cut at the board's edge
        book.Next();
        AssertThat(book.RightHalf.PaperClip.Position.X).IsEqual(406f); // the cover turning: still no strip
        await Settle(book);
        AssertThat(book.RightHalf.PaperClip.Position.X).IsEqual(400f); // open: the pages reach the middle over the strip
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public void A_flat_book_without_overhang_keeps_the_whole_rect()
    {
        var book = MakeBook(Style(sheet: 0, board: 0, overhang: 0));
        AssertThat(book.RightHalf.PageRect).IsEqual(new Rect2(400, 0, 400, 560));
        AssertThat(book.RightHalf.SheetEdgeRect).IsEqual(new Rect2());
        Tree.Root.RemoveChild(book);
    }
}
