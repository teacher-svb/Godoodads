using System;
using System.Collections.Generic;
using Godoodads.Flip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooflip §4.1 and §8: which faces each spread shows, and the sheets between them.
public class FlipSpreadTests
{
    private static Face C(int page) => Face.Content(page);
    private static readonly Face FrontOut = new(FaceKind.FrontCoverOutside);
    private static readonly Face FrontIn = new(FaceKind.FrontCoverInside);
    private static readonly Face BackIn = new(FaceKind.BackCoverInside);
    private static readonly Face BackOut = new(FaceKind.BackCoverOutside);

    private static void AssertSpreads(int pages, params (Face Left, Face Right)[] expected)
    {
        var spreads = new Spreads(pages);
        Assert.Equal(expected.Length, spreads.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Left, spreads.Left(i));
            Assert.Equal(expected[i].Right, spreads.Right(i));
        }
    }

    [Fact]
    public void No_pages() => AssertSpreads(0,
        (Face.None, FrontOut), (FrontIn, BackIn), (BackOut, Face.None));

    [Fact]
    public void One_page_faces_a_blank_before_the_back_cover() => AssertSpreads(1,
        (Face.None, FrontOut), (FrontIn, C(1)), (Face.Blank, BackIn), (BackOut, Face.None));

    [Fact]
    public void Two_pages() => AssertSpreads(2,
        (Face.None, FrontOut), (FrontIn, C(1)), (C(2), BackIn), (BackOut, Face.None));

    [Fact]
    public void Three_pages() => AssertSpreads(3,
        (Face.None, FrontOut), (FrontIn, C(1)), (C(2), C(3)), (Face.Blank, BackIn), (BackOut, Face.None));

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(40)]
    [InlineData(41)]
    public void Every_page_shows_once_odd_pages_on_the_right(int pages)
    {
        var spreads = new Spreads(pages);
        Assert.Equal((pages + 1) / 2 + 1, spreads.LastOpen);
        var seen = new HashSet<int>();
        for (int s = Spreads.FirstOpen; s <= spreads.LastOpen; s++)
        {
            foreach (var (face, right) in new[] { (spreads.Left(s), false), (spreads.Right(s), true) })
            {
                if (face.Kind != FaceKind.Page)
                    continue;
                Assert.True(seen.Add(face.Page), $"page {face.Page} twice");
                Assert.Equal(face.Page % 2 == 1, right);
                Assert.Equal(s, spreads.SpreadOfPage(face.Page));
            }
        }
        Assert.Equal(pages, seen.Count);
        Assert.Equal(pages % 2 == 1, spreads.Left(spreads.LastOpen) == Face.Blank);
    }

    [Fact]
    public void A_sheet_has_a_page_and_its_reverse()
    {
        var spreads = new Spreads(5);
        Assert.Equal((FrontOut, FrontIn), spreads.Sheet(0));
        Assert.True(spreads.IsCoverSheet(0));
        Assert.Equal((C(1), C(2)), spreads.Sheet(1));
        Assert.Equal((C(3), C(4)), spreads.Sheet(2));
        Assert.Equal((C(5), Face.Blank), spreads.Sheet(3));
        Assert.False(spreads.IsCoverSheet(3));
        Assert.Equal((BackIn, BackOut), spreads.Sheet(4));
        Assert.True(spreads.IsCoverSheet(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => spreads.Sheet(5));
    }

    [Fact]
    public void Under_a_turning_sheet_lie_the_pages_on_either_side()
    {
        var spreads = new Spreads(6);
        Assert.Equal((C(2), C(5)), spreads.Under(2));
        Assert.Equal((Face.None, C(1)), spreads.Under(0));
        Assert.Equal((C(6), Face.None), spreads.Under(spreads.LastOpen));
    }

    [Fact]
    public void Bad_input_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Spreads(-1));
        var spreads = new Spreads(4);
        Assert.Throws<ArgumentOutOfRangeException>(() => spreads.Left(spreads.Count));
        Assert.Throws<ArgumentOutOfRangeException>(() => spreads.SpreadOfPage(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => spreads.SpreadOfPage(5));
    }
}
