using System;
using Godoodads.Flip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooflip §4.1 (thickness): content sheets on each side, and where a turning sheet lies.
public class FlipPageStackTests
{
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
    public void Every_spread_keeps_all_sheets()
    {
        foreach (int pages in new[] { 0, 1, 2, 5, 6, 11 })
        {
            var stack = new PageStack(new Spreads(pages));
            for (int s = 0; s < stack.Spreads.Count; s++)
                Assert.Equal(stack.Sheets, stack.Left(s) + stack.Right(s));
        }
    }

    [Fact]
    public void A_content_sheet_lifts_off_the_top_of_one_stack_and_lands_on_top_of_the_other()
    {
        var stack = new PageStack(new Spreads(6));
        // Sheet after spread 2 (pages 3 and 4): on the right it tops a stack of 2, on the left one of 2.
        Assert.Equal((2, 2), stack.SheetHeights(2));
        Assert.Equal((1, 1), stack.Under(2)); // the other sheets while it is in the air
        Assert.Equal((2, 2), stack.TurnHeights(new Turn(2, 3, false, false)));
        // The first content sheet: from the top of the full right stack down to the empty left.
        Assert.Equal((3, 1), stack.SheetHeights(1));
        Assert.Equal((3, 1), stack.TurnHeights(new Turn(1, 2, false, false)));
        Assert.Equal((1, 3), stack.TurnHeights(new Turn(2, 1, false, false)));
    }

    [Fact]
    public void Covers_lie_on_all_the_sheets_or_on_none()
    {
        var stack = new PageStack(new Spreads(6));
        Assert.Equal((3, 0), stack.SheetHeights(Spreads.ClosedFront)); // front cover: on the full right stack, then flat on the left
        Assert.Equal((0, 3), stack.SheetHeights(stack.Spreads.LastOpen)); // back cover: flat on the right, then on the full left stack
        Assert.Equal((0, 3), stack.Under(Spreads.ClosedFront));
        Assert.Equal((3, 0), stack.Under(stack.Spreads.LastOpen));
    }

    [Fact]
    public void Spreads_and_sheets_outside_the_book_throw()
    {
        var stack = new PageStack(new Spreads(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => stack.Left(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => stack.Left(stack.Spreads.Count));
        Assert.Throws<ArgumentOutOfRangeException>(() => stack.SheetHeights(stack.Spreads.ClosedBack));
    }
}
