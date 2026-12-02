using System;
using System.Threading.Tasks;
using Godot;
using Godoodads.Flip;
using Godoodads.Flip.Core;

namespace Godoodads.Demo.Flip;

/// <summary>
/// Windowed check that <c>flip_page.gdshader</c> draws the page where <see cref="PageBend"/> puts it
/// (card flp-m2-page-shader). Run with a window, not headless (the headless renderer draws nothing):
/// <c>$GODOT --path . res://demo/godooflip/tools/shader_check.tscn</c>. It prints its results and quits
/// with exit code 1 when a check fails.
/// </summary>
public partial class ShaderCheck : Node2D
{
    private static readonly Vector2 PageSize = new(300, 420);
    private static readonly Color Front = new(1, 0, 0);
    private static readonly Color Back = new(0, 0, 1);

    private TurningPage _page;
    private bool _failed;

    public override async void _Ready()
    {
        RenderingServer.SetDefaultClearColor(Colors.Black);
        _page = new TurningPage { PageSize = PageSize };
        _page.SetFaces(Solid(Front), Solid(Back));
        AddChild(_page);
        var view = GetViewportRect().Size;
        _page.Position = new Vector2(view.X / 2, (view.Y - PageSize.Y) / 2);

        foreach (var curl in Enum.GetValues<CurlMode>())
        foreach (var direction in Enum.GetValues<TurnDirection>())
            await CheckTurn(TurnShape.Default with { Curl = curl }, direction);
        await CheckCulling(view);

        GD.Print(_failed ? "shader_check: FAILED" : "shader_check: all checks passed");
        GetTree().Quit(_failed ? 1 : 0);
    }

    private static ImageTexture Solid(Color colour)
    {
        var image = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
        image.Fill(colour);
        return ImageTexture.CreateFromImage(image);
    }

    private async Task<Image> Shot()
    {
        for (int i = 0; i < 2; i++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return GetViewport().GetTexture().GetImage();
    }

    /// <summary>
    /// At progress 0 to 1, every interior page point Core computes must be covered by page pixels, and
    /// show the face Core expects. Points near the fold (|cos φ| below 0.2) are not checked for face, and a
    /// point may be covered by another part of the page where it folds over: those are counted apart.
    /// </summary>
    private async Task CheckTurn(TurnShape shape, TurnDirection direction)
    {
        _page.SetShape(shape);
        _page.Direction = direction;
        int points = 0, missing = 0, wrongFace = 0, folded = 0;
        for (int step = 0; step <= 10; step++)
        {
            float p = step / 10f;
            _page.Progress = p;
            var image = await Shot();
            for (float v = 0.05f; v < 1f; v += 0.1f)
            for (float u = 0.05f; u < 1f; u += 0.1f)
            {
                var point = PageBend.Project(new Vector2(u, v), PageSize, p, direction, shape);
                var pixel = (Vector2I)(_page.Position + point.Position).Round();
                if (pixel.X < 0 || pixel.Y < 0 || pixel.X >= image.GetWidth() || pixel.Y >= image.GetHeight())
                    continue;
                points++;
                var c = image.GetPixelv(pixel);
                if (c.R < 0.5f && c.B < 0.5f)
                {
                    // Nearly edge-on, the page is a sliver a pixel or two wide, and rounding the exact
                    // position can land beside it: accept page pixels within 2 px there.
                    if (!DrawnNear(image, pixel, 2))
                    {
                        missing++;
                        if (missing <= 6)
                            GD.Print($"  missing p={p:0.0} u={u:0.00} v={v:0.00} at {pixel} cos φ={point.CosPhi:0.00}");
                    }
                    continue;
                }
                if (Mathf.Abs(point.CosPhi) < 0.2f)
                    continue;
                bool front = c.R > 0.5f;
                if (front != point.ShowsFront)
                {
                    // Another part of the same row may lie on top where the page folds over.
                    if (FoldsOver(u, v, p, direction, shape, point.Position))
                        folded++;
                    else
                        wrongFace++;
                }
            }
        }
        bool ok = missing == 0 && wrongFace == 0;
        _failed |= !ok;
        GD.Print($"{(ok ? "ok  " : "FAIL")} {direction,-8} {shape.Curl,-11}: {points} points, {missing} not drawn, {wrongFace} wrong face, {folded} under a fold");
    }

    private static bool DrawnNear(Image image, Vector2I at, int radius)
    {
        for (int dy = -radius; dy <= radius; dy++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            var q = at + new Vector2I(dx, dy);
            if (q.X < 0 || q.Y < 0 || q.X >= image.GetWidth() || q.Y >= image.GetHeight())
                continue;
            var c = image.GetPixelv(q);
            if (c.R > 0.5f || c.B > 0.5f)
                return true;
        }
        return false;
    }

    /// <summary>True when a point further out along the same row lands within 2 pixels of this one.</summary>
    private static bool FoldsOver(float u, float v, float p, TurnDirection direction, TurnShape shape, Vector2 at)
    {
        for (float other = u + 0.01f; other <= 1f; other += 0.01f)
        {
            if (PageBend.Project(new Vector2(other, v), PageSize, p, direction, shape).Position.DistanceTo(at) < 2f)
                return true;
        }
        return false;
    }

    /// <summary>The node's own rect off screen to the right, the page curled onto the screen: it must still be drawn.</summary>
    private async Task CheckCulling(Vector2 view)
    {
        _page.SetShape(TurnShape.Default);
        _page.Direction = TurnDirection.Forward;
        _page.Progress = 1f;
        _page.Position = new Vector2(view.X + 10, (view.Y - PageSize.Y) / 2);
        var image = await Shot();
        int lit = 0;
        for (int y = 0; y < image.GetHeight(); y += 2)
        for (int x = 0; x < image.GetWidth(); x += 2)
            if (image.GetPixel(x, y).B > 0.5f)
                lit++;
        bool ok = lit > 1000;
        _failed |= !ok;
        GD.Print($"{(ok ? "ok  " : "FAIL")} culling: node rect off screen, page on screen: {lit} sampled pixels drawn");
    }
}
