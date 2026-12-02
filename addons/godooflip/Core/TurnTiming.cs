using System;

namespace Godoodads.Flip.Core;

/// <summary>
/// The turn's progress over its time (brief godooflip §4.2, card flp-m3-turn-framerate): sine in-out,
/// optionally in steps at a set framerate, like hand-made pixel animation.
/// </summary>
public static class TurnTiming
{
    /// <summary>
    /// The progress at time <paramref name="t"/> (0 to 1 of the turn) for a turn of
    /// <paramref name="duration"/> seconds. With <paramref name="framesPerSecond"/> above 0, the time
    /// advances in round(duration·fps) steps (at least 1), and each step holds the pose at its end: the page
    /// moves as soon as the turn starts, and the last step is the landed page.
    /// </summary>
    public static float Progress(float t, float duration, float framesPerSecond)
    {
        t = Math.Clamp(t, 0f, 1f);
        int steps = Steps(duration, framesPerSecond);
        if (steps > 0)
            t = MathF.Ceiling(t * steps - 1e-4f) / steps; // the small bias keeps float noise at a step boundary in that step
        return Ease(t);
    }

    /// <summary>The number of steps in a turn, or 0 when it moves every frame.</summary>
    public static int Steps(float duration, float framesPerSecond)
    {
        if (framesPerSecond <= 0 || duration <= 0)
            return 0;
        return Math.Max(1, (int)MathF.Round(duration * framesPerSecond));
    }

    /// <summary>Sine in-out, as Godot's Tween with TransitionType.Sine and EaseType.InOut.</summary>
    public static float Ease(float t) => (1f - MathF.Cos(MathF.PI * t)) / 2f;
}
