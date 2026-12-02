using System;
using Godoodads.Flip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooflip §4.1 Thickness and §4.3: the piles on each half, and where a turning sheet lies.
public class FlipPageStackTests
{
    private static Pile P(int boards, int sheets) => new(boards, sheets);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(6, 3)]
    [InlineData(7, 4)]
    public void A_book_has_one_sheet_per_two_pages(int pages, int sheets)
    {
        Assert.Equal(sheets, new PageStack(new Spreads(pages)).Sheets);
    }

    [Fact]
    public void Sheets_move_from_right_to_left_as_the_book_is_read()
    {
        var stack = new PageStack(new Spreads(6)); // spreads 0..5: closed, 1, 2, 3, 4 (last open), closed
        Assert.Equal((0, 3), (stack.Left(0), stack.Right(0)));
        Assert.Equal((0, 3), (stack.Left(1), stack.Right(1)));
        Assert.Equal((1, 2), (stack.Left(2), stack.Right(2)));
        Assert.Equal((2, 1), (stack.Left(3), stack.Right(3)));
        Assert.Equal((3, 0), (stack.Left(4), stack.Right(4)));
        Assert.Equal((3, 0), (stack.Left(5), stack.Right(5)));
    }

    [Fact]
    public void Open_halves_lie_on_their_cover_board_and_a_closed_book_stands_on_one_side()
    {
        var stack = new PageStack(new Spreads(6));
        Assert.Equal((Pile.Empty, P(2, 3)), stack.Piles(0)); // back board, all sheets, front board
        Assert.Equal((P(1, 0), P(1, 3)), stack.Piles(1));
        Assert.Equal((P(1, 1), P(1, 2)), stack.Piles(2));
        Assert.Equal((P(1, 3), P(1, 0)), stack.Piles(4));
        Assert.Equal((P(2, 3), Pile.Empty), stack.Piles(5));
        Assert.Equal(P(2, 3), stack.Tallest);
    }

    [Fact]
    public void Every_spread_keeps_all_sheets_and_both_boards()
    {
        foreach (int pages in new[] { 0, 1, 2, 5, 6, 11 })
        {
            var stack = new PageStack(new Spreads(pages));
            for (int s = 0; s < stack.Spreads.Count; s++)
            {
                var (left, right) = stack.Piles(s);
                Assert.Equal(stack.Sheets, left.Sheets + right.Sheets);
                Assert.Equal(2, left.Boards + right.Boards);
                Assert.Equal(stack.Sheets, stack.Left(s) + stack.Right(s));
            }
        }
    }

    [Fact]
    public void A_content_sheet_lifts_off_the_top_of_one_pile_and_lands_on_top_of_the_other()
    {
        var stack = new PageStack(new Spreads(6));
        // Sheet after spread 2 (pages 3 and 4): it tops (board, 2 sheets) on the right and on the left.
        Assert.Equal((P(1, 2), P(1, 2)), stack.SheetPiles(2));
        Assert.Equal((P(1, 1), P(1, 1)), stack.Under(2)); // the rest while it is in the air
        Assert.Equal((P(1, 2), P(1, 2)), stack.TurnPiles(new Turn(2, 3, false, false)));
        // The first content sheet: from the top of the full right pile down onto the bare left board.
        Assert.Equal((P(1, 3), P(1, 1)), stack.TurnPiles(new Turn(1, 2, false, false)));
        Assert.Equal((P(1, 1), P(1, 3)), stack.TurnPiles(new Turn(2, 1, false, false)));
    }

    [Fact]
    public void Covers_lift_off_the_closed_book_and_lie_flat_when_open()
    {
        var stack = new PageStack(new Spreads(6));
        // Front cover: on top of the closed book, then flat on the left (just its own board).
        Assert.Equal((P(2, 3), P(1, 0)), stack.SheetPiles(Spreads.ClosedFront));
        Assert.Equal((Pile.Empty, P(1, 3)), stack.Under(Spreads.ClosedFront));
        // Back cover: flat on the right, then on top of the closed book on the left.
        Assert.Equal((P(1, 0), P(2, 3)), stack.SheetPiles(stack.Spreads.LastOpen));
        Assert.Equal((P(1, 3), Pile.Empty), stack.Under(stack.Spreads.LastOpen));
        Assert.Equal((P(2, 3), P(1, 0)), stack.TurnPiles(new Turn(0, 1, false, false)));
        Assert.Equal((P(1, 0), P(2, 3)), stack.TurnPiles(new Turn(1, 0, false, false)));
    }

    [Fact]
    public void A_pile_height_adds_boards_and_sheets()
    {
        Assert.Equal(2 * 4f + 3 * 0.5f, P(2, 3).Height(4f, 0.5f));
        Assert.Equal(0f, Pile.Empty.Height(4f, 0.5f));
    }

    [Fact]
    public void Spreads_and_sheets_outside_the_book_throw()
    {
        var stack = new PageStack(new Spreads(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => stack.Left(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => stack.Piles(stack.Spreads.Count));
        Assert.Throws<ArgumentOutOfRangeException>(() => stack.SheetPiles(stack.Spreads.ClosedBack));
    }
}
