using Godot;

namespace Godoodads.Flip;

/// <summary>
/// A book that turns curled pages (brief godooflip §2). It is a <see cref="Control"/>, so it sits in
/// the game's own UI. It never reads input unless told to, never adds a camera, and keeps working
/// while the tree is paused: <see cref="Node.ProcessMode"/> defaults to Always.
/// The skeleton only draws a placeholder of the open book within its rectangle.
/// </summary>
[Tool]
[GlobalClass]
[Icon("res://addons/godooflip/Editor/flip_book.svg")]
public partial class FlipBook : Control
{
    private static readonly Color PaperColour = new(0.93f, 0.9f, 0.82f);
    private static readonly Color SpineColour = new(0.45f, 0.3f, 0.2f);

    [Export]
    public FlipBookStyle Style { get; set; }

    public FlipBook()
    {
        // Keep turning while the tree is paused (§4.4).
        ProcessMode = ProcessModeEnum.Always;
        CustomMinimumSize = new Vector2(64, 40);
    }

    /// <summary>
    /// <see cref="Node.ProcessMode"/> + 1, stored in scenes and hidden from the inspector. A scene skips
    /// process_mode when it equals the engine's default, Inherit, and the constructor would then turn it
    /// back into Always on load. Godot takes this property's default as 0 (it cannot evaluate a getter),
    /// and the value is never 0, so it is always saved, and it reads ProcessMode live, so it cannot go
    /// stale when code sets ProcessMode.
    /// </summary>
    [Export]
    private int StoredProcessMode
    {
        get => (int)ProcessMode + 1;
        set
        {
            if (value > 0)
                ProcessMode = (ProcessModeEnum)(value - 1);
        }
    }

    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        if (property["name"].AsStringName() == PropertyName.StoredProcessMode)
            property["usage"] = (int)PropertyUsageFlags.Storage;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        DrawRect(rect, PaperColour);
        DrawRect(rect, SpineColour, filled: false, width: 2);
        float spineX = Size.X / 2;
        DrawLine(new Vector2(spineX, 0), new Vector2(spineX, Size.Y), SpineColour, 2);
    }
}
