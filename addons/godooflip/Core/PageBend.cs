using System;
using Godot;

namespace Godoodads.Flip.Core;

/// <summary>Which corner of the turning page leads (brief godooflip §4.2).</summary>
public enum CurlMode
{
    TopFirst,
    BottomFirst,
    Straight,
}

/// <summary>Forward turns a page from right to left (to the next spread), backward from left to right.</summary>
public enum TurnDirection
{
    Forward,
    Backward,
}

/// <summary>
/// How a page bends while it turns. <see cref="PeakBend"/> is the total bend over the page's width
/// halfway through the turn, in radians (0 gives a rigid page, as for covers). <see cref="RowDelay"/>
/// is how far behind the trailing row starts, as a share of the turn (0 to 0.9). <see cref="Lift"/>
/// is how far the page's height above the book moves it up on screen, per unit of height.
/// </summary>
public readonly record struct TurnShape(float PeakBend, float RowDelay, CurlMode Curl, float Lift)
{
    public const float MaxRowDelay = 0.9f;

    public static TurnShape Default => new(1.2f, 0.3f, CurlMode.TopFirst, 0.15f);

    /// <summary>A cover: no bend, no curl.</summary>
    public static TurnShape Rigid(float lift) => new(0f, 0f, CurlMode.Straight, lift);
}

/// <summary>A point of the turning page on screen, and which side of the page faces the viewer there.</summary>
public readonly record struct PagePoint(Vector2 Position, float CosPhi)
{
    /// <summary>True where the page's front faces the viewer; false where its back does.</summary>
    public bool ShowsFront => CosPhi > 0f;
}

/// <summary>
/// The turning page (brief godooflip §4.2). A row of the page is a curve that leaves the spine at the
/// angle θ₀ and bends at a constant rate k, so its angle at arc length s is φ(s) = θ₀ + k·s: a circular
/// arc, with x along the book and z towards the viewer. The M2 vertex shader uses the same formulas;
/// this class is the reference its tests check.
/// </summary>
public static class PageBend
{
    /// <summary>
    /// The point at arc length <paramref name="s"/> from the spine: x = (sin(θ₀ + ks) − sin θ₀)/k,
    /// z = (cos θ₀ − cos(θ₀ + ks))/k. Written with sin(b)/b and (1 − cos b)/b for b = k·s, so it has no
    /// division by k and no jump as k → 0, where it becomes the straight page (s·cos θ₀, s·sin θ₀).
    /// </summary>
    public static Vector2 Point(float theta0, float k, float s)
    {
        float b = k * s;
        float sinc = Sinc(b);
        float versine = Mathf.Sin(b / 2f) * Sinc(b / 2f); // (1 − cos b) / b
        float c = Mathf.Cos(theta0);
        float n = Mathf.Sin(theta0);
        return new Vector2(s * (c * sinc - n * versine), s * (c * versine + n * sinc));
    }

    /// <summary>The page's angle at arc length s: φ(s) = θ₀ + k·s.</summary>
    public static float Angle(float theta0, float k, float s) => theta0 + k * s;

    /// <summary>sin(x)/x, with its series near 0.</summary>
    public static float Sinc(float x) => Mathf.Abs(x) < 1e-3f ? 1f - x * x / 6f : Mathf.Sin(x) / x;

    /// <summary>
    /// The progress of one row, from the turn's progress <paramref name="p"/> (0 to 1). The leading row
    /// (the top for <see cref="CurlMode.TopFirst"/>) starts at once and lands at 1 − delay; the trailing
    /// row starts at the delay and lands at 1. <paramref name="row"/> runs from 0 (top) to 1 (bottom).
    /// </summary>
    public static float RowProgress(float p, float row, float delay, CurlMode curl)
    {
        if (curl == CurlMode.Straight)
            return Mathf.Clamp(p, 0f, 1f); // no leading row, so the delay does not apply
        delay = Mathf.Clamp(delay, 0f, TurnShape.MaxRowDelay);
        float lag = curl == CurlMode.TopFirst ? row : 1f - row;
        return Mathf.Clamp((p - delay * lag) / (1f - delay), 0f, 1f);
    }

    /// <summary>
    /// Angle at the spine and bend rate for a row at progress <paramref name="r"/>. Forward, θ₀ runs from
    /// 0 (flat on the right) to π (flat on the left); backward from π to 0. The bend rises and falls with
    /// sin(πr), with its sign chosen so the outer edge trails the spine, as paper does in the air.
    /// </summary>
    public static (float Theta0, float K) Pose(float r, TurnDirection direction, float peakBend, float width)
    {
        float bend = peakBend * Mathf.Sin(Mathf.Pi * r) / width;
        return direction == TurnDirection.Forward
            ? (Mathf.Pi * r, -bend)
            : (Mathf.Pi * (1f - r), bend);
    }

    /// <summary>
    /// The screen position of the page point at <paramref name="uv"/> (0..1 across and down the page)
    /// at progress <paramref name="p"/>, relative to the top of the spine, and the face it shows. Height
    /// above the book lifts the point up the screen by <see cref="TurnShape.Lift"/>.
    /// </summary>
    public static PagePoint Project(Vector2 uv, Vector2 pageSize, float p, TurnDirection direction, TurnShape shape)
    {
        float r = RowProgress(p, uv.Y, shape.RowDelay, shape.Curl);
        var (theta0, k) = Pose(r, direction, shape.PeakBend, pageSize.X);
        float s = uv.X * pageSize.X;
        var xz = Point(theta0, k, s);
        return new PagePoint(new Vector2(xz.X, uv.Y * pageSize.Y - shape.Lift * xz.Y), Mathf.Cos(Angle(theta0, k, s)));
    }
}
