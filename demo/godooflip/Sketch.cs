using Godot;

namespace Godoodads.Demo.Flip;

/// <summary>A journal page drawn in code: a small map.</summary>
[Tool]
public partial class Sketch : Control
{
    public override void _Draw()
    {
        var ink = new Color(0.25f, 0.2f, 0.15f);
        var c = Size / 2;
        DrawArc(c, Size.X * 0.3f, 0, Mathf.Tau, 48, ink, 2, true);
        DrawPolyline(new[] { c + new Vector2(-150, 120), c + new Vector2(-40, 30), c + new Vector2(20, 60), c + new Vector2(140, -110) }, new Color(0.2f, 0.35f, 0.6f), 4, true);
        DrawString(ThemeDB.FallbackFont, new Vector2(32, 52), "Day 3: the river", HorizontalAlignment.Left, -1, 20, ink);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }
}
