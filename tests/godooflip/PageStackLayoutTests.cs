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
        var book = MakeBook(Style(), start: 0);
        AssertThat(book.LeftHalf.BoardRect).IsEqual(new Rect2());
        AssertThat(book.RightHalf.TopBoardRect).IsEqual(new Rect2(400, 0, 400, 546)); // the front cover on top of it all
        AssertThat(book.RightHalf.PageRect).IsEqual(new Rect2());                    // under the cover
        AssertThat(book.Offset).IsEqual(-200f);                                       // centred on the cover

        book.Next(); // opens
        await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.Offset).IsBetween(-200f, 0f);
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
        var book = MakeBook(Style(spine: 12f), start: 0);
        AssertThat(book.SpineRect).IsEqual(new Rect2()); // closed: one half only
        book.Next(); // the front cover turns: the left half has no board yet
        AssertThat(book.SpineRect).IsEqual(new Rect2());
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
    public void A_flat_book_without_overhang_keeps_the_whole_rect()
    {
        var book = MakeBook(Style(sheet: 0, board: 0, overhang: 0));
        AssertThat(book.RightHalf.PageRect).IsEqual(new Rect2(400, 0, 400, 560));
        AssertThat(book.RightHalf.SheetEdgeRect).IsEqual(new Rect2());
        Tree.Root.RemoveChild(book);
    }
}
