using Godot;

namespace Godoodads.Flip;

/// <summary>
/// The edge of a layer in a half's pile (brief godooflip §4.1 Thickness): a band under it, as tall as the
/// layer, with a line every two pixels for the sheets' edges (paper) or plain (a cover board).
/// </summary>
public partial class StackEdge : Control
{
    private Color _colour = new(0.84f, 0.8f, 0.7f);
    private Color _lines = new(0.7f, 0.65f, 0.55f);

    /// <summary>Draw a line every two pixels (paper sheets); off for a plain band (a cover board).</summary>
    public bool Lines { get; set; } = true;

    public StackEdge()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void SetColours(Color colour, Color lines)
    {
        if (colour == _colour && lines == _lines)
            return;
        _colour = colour;
        _lines = lines;
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (Size.Y <= 0)
            return;
        DrawRect(new Rect2(Vector2.Zero, Size), _colour);
        if (!Lines)
            return;
        for (float y = 1; y < Size.Y; y += 2)
            DrawLine(new Vector2(0, y + 0.5f), new Vector2(Size.X, y + 0.5f), _lines, 1);
    }
}
