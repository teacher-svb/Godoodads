using Godoodads.Flip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooflip §4.5: which sound a turn plays.
public class FlipTurnSoundTests
{
    private static Turn T(int from, int to, bool instant = false) => new(from, to, Hurried: false, Instant: instant);

    [Fact]
    public void Turns_inside_the_book_play_the_page_sound()
    {
        var spreads = new Spreads(6); // spreads 0..5, closed back = 5
        Assert.Equal(TurnSound.Page, TurnSounds.For(T(1, 2), spreads));
        Assert.Equal(TurnSound.Page, TurnSounds.For(T(4, 3), spreads));
    }

    [Fact]
    public void Leaving_a_closed_spread_opens_and_landing_on_one_closes()
    {
        var spreads = new Spreads(6);
        Assert.Equal(TurnSound.CoverOpen, TurnSounds.For(T(0, 1), spreads));
        Assert.Equal(TurnSound.CoverOpen, TurnSounds.For(T(spreads.ClosedBack, spreads.LastOpen), spreads));
        Assert.Equal(TurnSound.CoverClose, TurnSounds.For(T(1, 0), spreads));
        Assert.Equal(TurnSound.CoverClose, TurnSounds.For(T(spreads.LastOpen, spreads.ClosedBack), spreads));
    }

    [Fact]
    public void Instant_jumps_are_silent()
    {
        var spreads = new Spreads(6);
        Assert.Equal(TurnSound.None, TurnSounds.For(T(1, 3, instant: true), spreads));
        Assert.Equal(TurnSound.None, TurnSounds.For(T(0, 3, instant: true), spreads));
    }

    [Fact]
    public void A_book_without_pages_opens_and_closes()
    {
        var spreads = new Spreads(0); // closed front, one open spread, closed back
        Assert.Equal(TurnSound.CoverOpen, TurnSounds.For(T(0, 1), spreads));
        Assert.Equal(TurnSound.CoverClose, TurnSounds.For(T(1, 2), spreads));
    }
}
