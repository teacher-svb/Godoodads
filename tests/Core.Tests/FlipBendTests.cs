using System;
using Godot;
using Godoodads.Flip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooflip §4.2 and §8: the turning page's curve, its turn profile, row delay and projection.
public class FlipBendTests
{
    private static readonly Vector2 PageSize = new(480, 680); // a page on a 1080p screen, in pixels

    private static float ArcLength(float theta0, float k, float width, int steps = 4000)
    {
        float length = 0;
        var previous = PageBend.Point(theta0, k, 0);
        for (int i = 1; i <= steps; i++)
        {
            var next = PageBend.Point(theta0, k, width * i / steps);
            length += previous.DistanceTo(next);
            previous = next;
        }
        return length;
    }

    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(0.7, -1.2)]
    [InlineData(1.57, -2.5)]
    [InlineData(2.6, 2.5)]
    [InlineData(3.14159, 0.0)]
    [InlineData(1.0, 6.0)]
    public void The_page_keeps_its_width_along_the_curve(double theta0, double totalBend)
    {
        float width = PageSize.X;
        float length = ArcLength((float)theta0, (float)totalBend / width, width);
        Assert.InRange(length, width * 0.999f, width * 1.001f);
    }

    [Fact]
    public void Point_matches_the_closed_formula_for_a_clear_bend()
    {
        double theta0 = 0.9, k = -1.7 / 480.0;
        foreach (double s in new[] { 0.0, 50, 240, 480 })
        {
            var point = PageBend.Point((float)theta0, (float)k, (float)s);
            double x = (Math.Sin(theta0 + k * s) - Math.Sin(theta0)) / k;
            double z = (Math.Cos(theta0) - Math.Cos(theta0 + k * s)) / k;
            Assert.Equal(x, point.X, 0.01);
            Assert.Equal(z, point.Y, 0.01);
        }
    }

    [Fact]
    public void A_vanishing_bend_gives_the_straight_page_without_a_jump()
    {
        const float theta0 = 1.1f, s = 480f;
        var straight = new Vector2(s * Mathf.Cos(theta0), s * Mathf.Sin(theta0));
        Assert.True(PageBend.Point(theta0, 0f, s).DistanceTo(straight) < 1e-3f);
        Assert.True(PageBend.Point(theta0, 1e-9f, s).DistanceTo(straight) < 1e-3f);
        // Both sides of the series threshold in Sinc (b = k·s = 1e-3) agree.
        var below = PageBend.Point(theta0, 0.99e-3f / s, s);
        var above = PageBend.Point(theta0, 1.01e-3f / s, s);
        Assert.True(below.DistanceTo(above) < 0.01f, $"{below} vs {above}");
    }

    [Theory]
    [InlineData(TurnDirection.Forward)]
    [InlineData(TurnDirection.Backward)]
    public void A_turn_starts_and_ends_flat_within_a_pixel(TurnDirection direction)
    {
        var shape = TurnShape.Default;
        float startSide = direction == TurnDirection.Forward ? 1f : -1f;
        for (float u = 0; u <= 1f; u += 0.125f)
        for (float v = 0; v <= 1f; v += 0.25f)
        {
            var uv = new Vector2(u, v);
            var start = PageBend.Project(uv, PageSize, 0f, direction, shape);
            var end = PageBend.Project(uv, PageSize, 1f, direction, shape);
            var flat = new Vector2(u * PageSize.X, v * PageSize.Y);
            Assert.True(start.Position.DistanceTo(flat with { X = startSide * flat.X }) < 1f, $"start {uv}: {start.Position}");
            Assert.True(end.Position.DistanceTo(flat with { X = -startSide * flat.X }) < 1f, $"end {uv}: {end.Position}");
        }
    }

    [Fact]
    public void At_rest_the_front_shows_before_a_forward_turn_and_the_back_after_it()
    {
        var shape = TurnShape.Default;
        var uv = new Vector2(0.5f, 0.5f);
        Assert.True(PageBend.Project(uv, PageSize, 0f, TurnDirection.Forward, shape).ShowsFront);
        Assert.False(PageBend.Project(uv, PageSize, 1f, TurnDirection.Forward, shape).ShowsFront);
        Assert.False(PageBend.Project(uv, PageSize, 0f, TurnDirection.Backward, shape).ShowsFront);
        Assert.True(PageBend.Project(uv, PageSize, 1f, TurnDirection.Backward, shape).ShowsFront);
    }

    [Fact]
    public void The_outer_edge_trails_the_spine_in_both_directions()
    {
        float width = PageSize.X;
        foreach (float r in new[] { 0.2f, 0.5f, 0.8f })
        {
            var (theta0, k) = PageBend.Pose(r, TurnDirection.Forward, 1.2f, width);
            Assert.True(PageBend.Angle(theta0, k, width) < theta0, $"forward r={r}");
            (theta0, k) = PageBend.Pose(r, TurnDirection.Backward, 1.2f, width);
            Assert.True(PageBend.Angle(theta0, k, width) > theta0, $"backward r={r}");
        }
    }

    [Fact]
    public void A_rigid_page_does_not_bend()
    {
        var (_, k) = PageBend.Pose(0.5f, TurnDirection.Forward, TurnShape.Rigid(0.15f).PeakBend, PageSize.X);
        Assert.Equal(0f, k);
    }

    [Theory]
    [InlineData(CurlMode.TopFirst, 0f, 1f)]
    [InlineData(CurlMode.BottomFirst, 1f, 0f)]
    public void The_leading_row_turns_first_and_every_row_starts_and_lands_together(CurlMode curl, float leading, float trailing)
    {
        const float delay = 0.3f;
        for (float row = 0; row <= 1f; row += 0.25f)
        {
            Assert.Equal(0f, PageBend.RowProgress(0f, row, delay, curl));
            Assert.Equal(1f, PageBend.RowProgress(1f, row, delay, curl));
        }
        float previousLead = 0, previousTrail = 0;
        for (float p = 0.05f; p < 1f; p += 0.05f)
        {
            float lead = PageBend.RowProgress(p, leading, delay, curl);
            float trail = PageBend.RowProgress(p, trailing, delay, curl);
            Assert.True(lead >= trail, $"p={p}");
            Assert.True(lead >= previousLead && trail >= previousTrail, $"not monotonic at p={p}");
            previousLead = lead;
            previousTrail = trail;
        }
        Assert.Equal(1f, PageBend.RowProgress(1f - delay, leading, delay, curl), 5);
        Assert.Equal(0f, PageBend.RowProgress(delay, trailing, delay, curl), 5);
    }

    [Fact]
    public void Straight_curl_moves_every_row_together()
    {
        foreach (float p in new[] { 0.1f, 0.5f, 0.9f })
            Assert.Equal(PageBend.RowProgress(p, 0f, 0.3f, CurlMode.Straight), PageBend.RowProgress(p, 1f, 0.3f, CurlMode.Straight));
        Assert.Equal(0.5f, PageBend.RowProgress(0.5f, 1f, 0.3f, CurlMode.Straight), 5);
    }

    [Fact]
    public void Lift_raises_the_page_on_screen_while_it_is_in_the_air()
    {
        var shape = TurnShape.Default with { Curl = CurlMode.Straight };
        var edge = PageBend.Project(new Vector2(1f, 0.5f), PageSize, 0.5f, TurnDirection.Forward, shape);
        Assert.True(edge.Position.Y < 0.5f * PageSize.Y - 1f, $"{edge.Position}");
        var flat = PageBend.Project(new Vector2(1f, 0.5f), PageSize, 0.5f, TurnDirection.Forward, shape with { Lift = 0f });
        Assert.Equal(0.5f * PageSize.Y, flat.Position.Y, 3);
    }
}
