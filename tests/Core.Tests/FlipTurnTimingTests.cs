using System.Collections.Generic;
using System.Linq;
using Godoodads.Flip.Core;
using Xunit;

namespace Godoodads.Tests;

// Card flp-m3-turn-framerate: the turn's progress over time, smooth or stepped.
public class FlipTurnTimingTests
{
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.25f, 0.1464466f)]
    [InlineData(0.5f, 0.5f)]
    [InlineData(1f, 1f)]
    public void At_zero_fps_the_progress_is_sine_in_out(float t, float expected)
    {
        Assert.Equal(expected, TurnTiming.Progress(t, 0.7f, 0f), 5);
    }

    [Fact]
    public void Smooth_progress_changes_with_every_frame()
    {
        Assert.NotEqual(TurnTiming.Progress(0.40f, 0.7f, 0f), TurnTiming.Progress(0.41f, 0.7f, 0f));
    }

    [Theory]
    [InlineData(0.7f, 12f, 8)]   // 8.4 → 8
    [InlineData(0.5f, 12f, 6)]
    [InlineData(0.28f, 8f, 2)]   // a hurried turn: fewer steps
    [InlineData(0.05f, 6f, 1)]   // never fewer than one
    public void Stepped_progress_takes_one_value_per_step(float duration, float fps, int steps)
    {
        Assert.Equal(steps, TurnTiming.Steps(duration, fps));
        var values = new List<float>();
        for (int i = 0; i <= 1000; i++)
            values.Add(TurnTiming.Progress(i / 1000f, duration, fps));

        Assert.Equal(0f, values[0]);
        Assert.Equal(1f, values[^1]);
        for (int i = 1; i < values.Count; i++)
            Assert.True(values[i] >= values[i - 1], $"decreases at {i}");
        // Steps holds plus the landed page at t = 1.
        Assert.Equal(steps + 1, values.Distinct().Count());
    }

    [Fact]
    public void Each_step_shows_the_eased_pose_of_its_end()
    {
        // 4 steps: t in (0.25, 0.5] holds the pose at t = 0.5, and the last step is the landed page.
        Assert.Equal(TurnTiming.Ease(0.5f), TurnTiming.Progress(0.3f, 0.5f, 8f), 6);
        Assert.Equal(TurnTiming.Ease(0.5f), TurnTiming.Progress(0.5f, 0.5f, 8f), 6);
        Assert.Equal(1f, TurnTiming.Progress(0.8f, 0.5f, 8f), 6);
    }

    [Fact]
    public void The_page_moves_as_soon_as_the_turn_starts()
    {
        Assert.True(TurnTiming.Progress(0.01f, 0.7f, 12f) > 0f);
        // A single-step turn (a short hurried one) goes straight to the landed pose, not a frozen page.
        Assert.Equal(1f, TurnTiming.Progress(0.01f, 0.28f, 4f));
    }

    [Fact]
    public void Time_outside_the_turn_is_clamped()
    {
        Assert.Equal(0f, TurnTiming.Progress(-0.5f, 0.7f, 12f));
        Assert.Equal(1f, TurnTiming.Progress(1.5f, 0.7f, 0f));
    }
}
