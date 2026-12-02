using System.Threading.Tasks;
using Godot;
using Godoodads.Flip;
using Godoodads.Flip.Core;

namespace Godoodads.Demo.Flip;

/// <summary>
/// Windowed check that a <see cref="PageSlot"/> renders only when it should (card flp-m2-page-slots),
/// with the tree paused throughout. Run with a window: <c>$GODOT --path . res://demo/godooflip/tools/slot_check.tscn</c>.
/// Prints its results and quits with exit code 1 when a check fails.
/// </summary>
public partial class SlotCheck : Node2D
{
    private const string TickShader = "shader_type canvas_item;\nvoid fragment() { COLOR = vec4(fract(TIME * 3.0), fract(TIME * 7.0), 0.5, 1.0); }";

    private bool _failed;

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        GetTree().Paused = true;

        var slot = new PageSlot();
        slot.SetPageSize(new Vector2I(64, 64));
        AddChild(slot);
        var ticking = new ColorRect { Material = new ShaderMaterial { Shader = new Shader { Code = TickShader } } };
        slot.Show(Face.Content(1), ticking);
        slot.Active = true;
        await Frames(3);

        var a = Grab(slot);
        await Frames(10);
        Report("at rest, paused: no render in 10 frames", Same(a, Grab(slot)));

        slot.Refresh();
        await Frames(1);
        var b = Grab(slot);
        Report("Refresh renders within one frame, paused", !Same(a, b));
        await Frames(PageSlot.SettleFrames + 1);
        b = Grab(slot);
        await Frames(5);
        Report($"and stops after {PageSlot.SettleFrames} frames", Same(b, Grab(slot)));

        ticking.AddToGroup(PageSlot.LiveGroup);
        slot.Refresh();
        await Frames(2);
        var c = Grab(slot);
        await Frames(2);
        Report("a live page renders every frame", !Same(c, Grab(slot)));

        slot.Active = false;
        await Frames(2);
        var d = Grab(slot);
        await Frames(5);
        Report("an inactive slot does not render, even live", Same(d, Grab(slot)));

        // Same frame (brief §6.2): does the main view show the new content in the first frame after it is set?
        var plain = new ColorRect { Color = Colors.Red };
        slot.Show(Face.Content(2), plain)?.QueueFree(); // the slot never frees pages; the owner does
        slot.Active = true;
        var view = new TextureRect { Texture = slot.GetTexture(), Position = new Vector2(100, 100) };
        AddChild(view);
        await Frames(3);
        plain.Color = Colors.Green;
        slot.Refresh();
        await Frames(1);
        var shown = GetViewport().GetTexture().GetImage().GetPixel(130, 130);
        Report($"the first frame after a change shows it on screen (pixel {shown})", shown.G > 0.5f && shown.R < 0.5f);

        // Paper shows through transparent content.
        plain.Color = Colors.Transparent;
        slot.SetPaper(null, Colors.Blue);
        await Frames(2);
        var paper = Grab(slot).GetPixel(32, 32);
        Report($"paper shows behind transparent content (pixel {paper})", paper.B > 0.5f && paper.R < 0.5f);

        GetTree().Paused = false;
        GD.Print(_failed ? "slot_check: FAILED" : "slot_check: all checks passed");
        GetTree().Quit(_failed ? 1 : 0);
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    private static Image Grab(PageSlot slot) => slot.GetTexture().GetImage();

    private static bool Same(Image x, Image y) => System.MemoryExtensions.SequenceEqual<byte>(x.GetData(), y.GetData());

    private void Report(string what, bool ok)
    {
        _failed |= !ok;
        GD.Print($"{(ok ? "ok  " : "FAIL")} {what}");
    }
}
