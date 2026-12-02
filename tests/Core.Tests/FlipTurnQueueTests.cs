using System;
using System.Collections.Generic;
using Godoodads.Flip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooflip §4.4 and §8: queued calls never skip or double a page.
public class FlipTurnQueueTests
{
    /// <summary>Runs every waiting turn to the end and returns them.</summary>
    private static List<Turn> Drain(TurnQueue queue)
    {
        var turns = new List<Turn>();
        while (queue.StartNext() is { } turn)
        {
            turns.Add(turn);
            queue.Finish();
        }
        return turns;
    }

    [Fact]
    public void Next_on_the_closed_front_cover_opens_the_book()
    {
        var queue = new TurnQueue(new Spreads(4));
        Assert.True(queue.Next());
        var turn = queue.StartNext()!.Value;
        Assert.Equal(new Turn(0, 1, false, false), turn);
        Assert.Equal(TurnDirection.Forward, turn.Direction);
        Assert.Equal(0, turn.Sheet);
        Assert.Null(queue.StartNext()); // busy
        queue.Finish();
        Assert.Equal(1, queue.Current);
    }

    [Fact]
    public void Next_and_previous_never_close_the_book()
    {
        var spreads = new Spreads(4); // open spreads 1..3
        var queue = new TurnQueue(spreads, spreads.LastOpen);
        queue.Next();
        Assert.Empty(Drain(queue));
        Assert.Equal(spreads.LastOpen, queue.Current);

        queue = new TurnQueue(spreads, Spreads.FirstOpen);
        queue.Previous();
        Assert.Empty(Drain(queue));
        Assert.Equal(Spreads.FirstOpen, queue.Current);
    }

    [Fact]
    public void Previous_on_the_closed_back_cover_opens_it_at_the_end()
    {
        var spreads = new Spreads(4);
        var queue = new TurnQueue(spreads, spreads.ClosedBack);
        queue.Previous();
        Assert.Equal(new[] { new Turn(spreads.ClosedBack, spreads.LastOpen, false, false) }, Drain(queue));
        queue = new TurnQueue(spreads, spreads.ClosedBack);
        queue.Open();
        Assert.Equal(spreads.LastOpen, Drain(queue)[0].To);
    }

    [Fact]
    public void Close_turns_page_by_page_and_hurries_all_but_the_last()
    {
        var queue = new TurnQueue(new Spreads(8), 3);
        queue.Close(toFront: true);
        var turns = Drain(queue);
        Assert.Equal(new[] { new Turn(3, 2, true, false), new Turn(2, 1, true, false), new Turn(1, 0, false, false) }, turns);
        Assert.Equal(Spreads.ClosedFront, queue.Current);
    }

    [Fact]
    public void Calls_during_a_turn_wait_and_are_hurried_while_more_follow()
    {
        var queue = new TurnQueue(new Spreads(10), 1);
        queue.Next();
        var first = queue.StartNext()!.Value;
        Assert.False(first.Hurried);
        Assert.True(queue.Next());
        Assert.True(queue.Next());
        queue.Finish();
        Assert.Equal(new[] { new Turn(2, 3, true, false), new Turn(3, 4, false, false) }, Drain(queue));
    }

    [Fact]
    public void Calls_that_will_do_nothing_do_not_hurry_the_last_real_turn()
    {
        var spreads = new Spreads(10); // LastOpen = 6
        var queue = new TurnQueue(spreads, spreads.LastOpen - 2);
        queue.Next();
        queue.StartNext(); // 4 → 5
        queue.Next();      // 5 → 6
        queue.Next();      // nothing: Next never closes the book
        queue.Finish();
        Assert.Equal(new[] { new Turn(5, 6, false, false) }, Drain(queue));
    }

    [Fact]
    public void The_cap_drops_extra_calls()
    {
        var queue = new TurnQueue(new Spreads(20), 1);
        queue.Next();
        queue.StartNext();
        Assert.True(queue.Next());
        Assert.True(queue.Next());
        Assert.True(queue.Next());
        Assert.False(queue.Next());
        Assert.Equal(3, queue.Pending);
        queue.Finish();
        Assert.Equal(3, Drain(queue).Count);
        Assert.Equal(5, queue.Current);
    }

    [Fact]
    public void An_instant_go_to_snaps_after_the_current_turn()
    {
        var spreads = new Spreads(20);
        var queue = new TurnQueue(spreads, 1);
        queue.Next();
        queue.StartNext();
        queue.GoTo(8, animated: false);
        queue.Finish();
        Assert.Equal(new[] { new Turn(2, 8, false, true) }, Drain(queue));
        queue.GoTo(99, animated: false);
        Assert.Equal(spreads.ClosedBack, Drain(queue)[0].To);
    }

    [Fact]
    public void Clear_drops_waiting_calls_but_the_active_turn_lands()
    {
        var queue = new TurnQueue(new Spreads(10), 1);
        queue.Next();
        queue.StartNext();
        queue.Next();
        queue.Clear();
        queue.Finish();
        Assert.Empty(Drain(queue));
        Assert.Equal(2, queue.Current);
        Assert.Throws<InvalidOperationException>(() => queue.Finish());
    }

    /// <summary>The spread a call leads to, as a book reader expects it (the model the queue must match).</summary>
    private static int Expected(Spreads s, int current, int call, int arg) => call switch
    {
        0 => current == 0 ? 1 : Math.Min(current >= s.LastOpen ? current : current + 1, s.ClosedBack),
        1 => current == s.ClosedBack ? s.LastOpen : current <= 1 ? current : current - 1,
        2 => current == 0 ? 1 : current == s.ClosedBack ? s.LastOpen : current,
        3 => arg % 2 == 0 ? 0 : s.ClosedBack,
        _ => Math.Clamp(arg, 0, s.ClosedBack),
    };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(12)]
    public void Random_calls_during_turns_end_on_the_right_spread_one_page_at_a_time(int pages)
    {
        var random = new Random(pages * 7919 + 1);
        var spreads = new Spreads(pages);
        for (int run = 0; run < 200; run++)
        {
            var queue = new TurnQueue(spreads, random.Next(spreads.Count));
            int expected = queue.Current;
            for (int step = 0; step < 30; step++)
            {
                int call = random.Next(6), arg = random.Next(-2, spreads.Count + 2);
                bool accepted = call switch
                {
                    0 => queue.Next(),
                    1 => queue.Previous(),
                    2 => queue.Open(),
                    3 => queue.Close(arg % 2 == 0),
                    4 => queue.GoTo(arg, animated: true),
                    _ => queue.GoTo(arg, animated: false),
                };
                if (accepted)
                    expected = Expected(spreads, expected, call, arg);

                // Sometimes let a turn run, sometimes keep clicking during it.
                if (random.Next(3) == 0 && queue.Active == null)
                    queue.StartNext();
                if (random.Next(2) == 0 && queue.Active != null)
                    Check(queue, spreads);
            }
            if (queue.Active != null)
                Check(queue, spreads);
            foreach (var turn in Drain(queue))
                Assert.True(turn.Instant || Math.Abs(turn.To - turn.From) == 1, $"{turn}");
            Assert.Equal(expected, queue.Current);
        }
    }

    private static void Check(TurnQueue queue, Spreads spreads)
    {
        var turn = queue.Active!.Value;
        Assert.Equal(queue.Current, turn.From);
        Assert.True(spreads.IsValid(turn.To));
        Assert.True(turn.Instant || Math.Abs(turn.To - turn.From) == 1, $"{turn}");
        queue.Finish();
    }
}
