using System.Collections.Generic;
using Godot;
using Godoodads.Scribe;

namespace Godoodads.Demo.Scribe;

/// <summary>
/// Shows every Markdown element in real labels, saves a screenshot (user argument <c>--shot=path.png</c>), and moves
/// and clicks a real mouse pointer on the first link. Needs a window. Exit code 1 when the click check fails.
/// </summary>
public partial class ElementsCheck : Control
{
    /// <summary>Doesn't open a browser.</summary>
    private partial class QuietLabel : ScribeLabel
    {
        public readonly List<string> Opened = new();
        protected override void OpenInBrowser(string webAddress) => Opened.Add(webAddress);
    }

    public override async void _Ready()
    {
        var plain = AddLabel(0, new MarkdownOptions());
        AddLabel(1, new MarkdownOptions { BaseFontSize = 16, KeepLineBreaks = true });

        for (int frame = 0; frame < 20; frame++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        foreach (string argument in OS.GetCmdlineUserArgs())
            if (argument.StartsWith("--shot="))
                GD.Print("screenshot: ", GetViewport().GetTexture().GetImage().SavePng(argument["--shot=".Length..]));

        var clicked = new List<string>();
        plain.LinkClicked += clicked.Add;
        string tooltip = "";
        Vector2? link = null;
        GetViewport().Notification((int)NotificationVpMouseEnter);   // a virtual display has no pointer of its own
        for (float y = 5; y < plain.Size.Y && link == null; y += 6)
        {
            Move(plain.GlobalPosition + new Vector2(20, y));
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            tooltip = plain.GetTooltip(new Vector2(20, y));
            if (tooltip.Length > 0)
                link = plain.GlobalPosition + new Vector2(20, y);
        }
        if (link is { } at)
            foreach (bool pressed in new[] { true, false })
            {
                GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = at, GlobalPosition = at }, true);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

        const string expected = "https://example.org/Conway%27s_Game";
        bool ok = tooltip == expected && string.Join(" ", clicked) == expected && string.Join(" ", plain.Opened) == expected;
        GD.Print($"tooltip '{tooltip}', clicked '{string.Join(" ", clicked)}', would open '{string.Join(" ", plain.Opened)}'");
        GD.Print(ok ? "elements_check: passed" : "elements_check: FAILED");
        GetTree().Quit(ok ? 0 : 1);
    }

    private QuietLabel AddLabel(int column, MarkdownOptions options)
    {
        var label = new QuietLabel
        {
            TextFile = "res://demo/godooscribe/tools/elements.md",
            Options = options,
            Position = new Vector2(20 + column * 640, 10),
            Size = new Vector2(600, 1060),
        };
        AddChild(label);
        return label;
    }

    // Through Input, as a real pointer: the label emits no hover signal for motion pushed into the viewport.
    private static void Move(Vector2 to)
    {
        Input.ParseInputEvent(new InputEventMouseMotion { Position = to, GlobalPosition = to, Relative = new Vector2(0, 6) });
        Input.FlushBufferedEvents();
    }
}
