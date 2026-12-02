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
        _page.Position = new Vector2(view.X / 2, (view.Y - PageSize.Y) / 2);
        await CheckShading();
        await CheckCastShadow(view);
        await CheckStacks();
        await CheckHinge();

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

    /// <summary>
    /// Shading (cards flp-m3-spine-shadow, flp-m3-curl-shading) on white faces with a straight curl, so
    /// every row has the same progress: nothing darkens at rest; mid-turn, the curl shading matches
    /// 1 + s·(|cos φ| − 1) for a light from the viewer, and the spine shadow matches 1 − its alpha.
    /// Points under a fold are skipped.
    /// </summary>
    private async Task CheckShading()
    {
        _page.SetFaces(Solid(Colors.White), Solid(Colors.White));
        var shape = TurnShape.Default with { Curl = CurlMode.Straight };
        _page.SetShape(shape);
        _page.Direction = TurnDirection.Forward;
        var gradient = FlipBookStyle.DefaultSpineShadow();
        const float width = 0.2f, strength = 0.5f;

        async Task Check(string name, float p, Func<PagePoint, float, float> expected)
        {
            _page.Progress = p;
            var image = await Shot();
            int points = 0, wrong = 0;
            for (float v = 0.1f; v < 0.95f; v += 0.1f)
            for (float u = 0.025f; u < 1f; u += 0.05f)
            {
                var point = PageBend.Project(new Vector2(u, v), PageSize, p, TurnDirection.Forward, shape);
                if (FoldsOver(u, v, p, TurnDirection.Forward, shape, point.Position))
                    continue;
                var pixel = (Vector2I)(_page.Position + point.Position).Round();
                if (!DrawnNear(image, pixel, 0) || Mathf.Abs(point.CosPhi) < 0.2f)
                    continue; // edge-on slivers: rounding lands beside the page
                points++;
                float want = expected(point, u);
                float got = image.GetPixelv(pixel).R;
                if (Mathf.Abs(got - want) > 0.06f)
                {
                    wrong++;
                    if (wrong <= 4)
                        GD.Print($"  {name} p={p:0.0} u={u:0.000} v={v:0.0}: {got:0.00}, expected {want:0.00}");
                }
            }
            bool ok = points > 20 && wrong == 0;
            _failed |= !ok;
            GD.Print($"{(ok ? "ok  " : "FAIL")} shading {name,-20} p={p:0.0}: {points} points, {wrong} off");
        }

        _page.SetShading(gradient, width, strength, Mathf.DegToRad(25));
        await Check("all, at rest", 0f, (_, _) => 1f);
        await Check("all, landed", 1f, (_, _) => 1f);

        _page.SetShading(null, 0, strength, 0);
        await Check("curl only", 0.5f, (pt, _) => 1 + strength * (Mathf.Abs(pt.CosPhi) - 1));

        _page.SetShading(gradient, width, 0, 0);
        await Check("spine shadow only", 0.5f, (_, u) => u < width ? 1 - gradient.Sample(u / width).A : 1f);
    }

    /// <summary>
    /// Cast shadow (card flp-m3-cast-shadow) on a white book over a grey background: none at rest; mid-turn
    /// it lies where Core's points drop onto the book (x + offset·z on their row) wherever the page does
    /// not cover them, and nothing outside the book changes.
    /// </summary>
    private async Task CheckCastShadow(Vector2 view)
    {
        RenderingServer.SetDefaultClearColor(new Color(0.5f, 0.5f, 0.5f));
        var book = new ColorRect { Color = Colors.White, Position = _page.Position - new Vector2(PageSize.X, 0), Size = new Vector2(2 * PageSize.X, PageSize.Y) };
        AddChild(book);
        MoveChild(book, 0);
        _page.SetFaces(Solid(Front), Solid(Back));
        _page.SetShading(null, 0, 0, 0);
        var shape = TurnShape.Default with { Curl = CurlMode.Straight };
        _page.SetShape(shape);
        _page.Direction = TurnDirection.Forward;
        const float offset = 0.8f; // far enough that much of the shadow falls beside the page, where it can be seen
        _page.SetCastShadow(new Color(0, 0, 0, 0.5f), offset);
        var bookRect = new Rect2I((Vector2I)book.Position.Round(), (Vector2I)book.Size.Round());

        static bool IsPage(Color c) => (c.R > 0.5f && c.G < 0.3f) || (c.B > 0.5f && c.G < 0.3f);

        // Returns (book pixels darkened, background pixels changed) over a grid.
        (int dark, int outside) Count(Image image)
        {
            int dark = 0, outside = 0;
            for (int y = 0; y < image.GetHeight(); y += 3)
            for (int x = 0; x < image.GetWidth(); x += 3)
            {
                var c = image.GetPixel(x, y);
                if (IsPage(c))
                    continue;
                bool inBook = bookRect.Grow(-1).HasPoint(new Vector2I(x, y));
                if (inBook && c.R < 0.97f)
                    dark++;
                else if (!bookRect.Grow(1).HasPoint(new Vector2I(x, y)) && Mathf.Abs(c.R - 0.5f) > 0.02f)
                    outside++;
            }
            return (dark, outside);
        }

        foreach (float rest in new[] { 0f, 1f })
        {
            _page.Progress = rest;
            var (dark, outside) = Count(await Shot());
            bool ok = dark == 0 && outside == 0;
            _failed |= !ok;
            GD.Print($"{(ok ? "ok  " : "FAIL")} cast shadow at rest p={rest:0}: {dark} book pixels darkened, {outside} background pixels changed");
        }

        _page.Progress = 0.5f;
        var image = await Shot();
        var (midDark, midOutside) = Count(image);
        int expected = 0, found = 0;
        for (float v = 0.15f; v < 0.86f; v += 0.1f)
        for (float u = 0.3f; u < 0.8f; u += 0.1f)
        {
            var point = PageBend.Project(new Vector2(u, v), PageSize, 0.5f, TurnDirection.Forward, shape);
            float z = (v * PageSize.Y - point.Position.Y) / shape.Lift;
            if (z / PageSize.X < 0.25f)
                continue; // still faint there
            var at = (Vector2I)(_page.Position + new Vector2(point.Position.X + offset * z, v * PageSize.Y)).Round();
            if (!bookRect.Grow(-2).HasPoint(at) || IsPage(image.GetPixelv(at)))
                continue;
            expected++;
            if (image.GetPixelv(at).R < 0.8f)
                found++;
        }
        bool midOk = midDark > 200 && midOutside == 0 && expected > 5 && found == expected;
        _failed |= !midOk;
        GD.Print($"{(midOk ? "ok  " : "FAIL")} cast shadow mid-turn: {midDark} book pixels darkened, {midOutside} background pixels changed, {found}/{expected} predicted points in shadow");

        // Never darker than one layer, in either direction through the whole turn: where a row's shadow
        // folds back over itself (backward turns), the folded part must not darken twice.
        _page.SetCastShadow(new Color(0, 0, 0, 0.5f), 0.3f);
        foreach (var direction in new[] { TurnDirection.Forward, TurnDirection.Backward })
        {
            _page.SetShape(TurnShape.Default);
            _page.Direction = direction;
            float darkest = 1f;
            for (int step = 1; step < 20; step++)
            {
                _page.Progress = step / 20f;
                var shot = await Shot();
                for (int y = bookRect.Position.Y + 2; y < Math.Min(bookRect.End.Y - 2, shot.GetHeight()); y += 2)
                for (int x = bookRect.Position.X + 2; x < Math.Min(bookRect.End.X - 2, shot.GetWidth()); x += 2)
                {
                    var c = shot.GetPixel(x, y);
                    if (!IsPage(c))
                        darkest = Mathf.Min(darkest, c.R);
                }
            }
            bool ok = darkest > 0.5f - 0.03f;
            _failed |= !ok;
            GD.Print($"{(ok ? "ok  " : "FAIL")} cast shadow single layer, {direction}: darkest book pixel {darkest:0.00} (one layer at alpha 0.5 is 0.50)");
        }

        // A back cover closing has a page only on the left: nothing right of the spine may darken.
        _page.SetShadowExtent(-1, 0);
        _page.SetShape(TurnShape.Rigid(TurnShape.Default.Lift));
        _page.Direction = TurnDirection.Forward;
        int beside = 0;
        foreach (float p in new[] { 0.3f, 0.45f, 0.55f })
        {
            _page.Progress = p;
            var shot = await Shot();
            int spine = (int)_page.Position.X;
            for (int y = bookRect.Position.Y + 2; y < Math.Min(bookRect.End.Y - 2, shot.GetHeight()); y += 2)
            for (int x = spine + 2; x < Math.Min(bookRect.End.X - 2, shot.GetWidth()); x += 2)
            {
                var c = shot.GetPixel(x, y);
                if (!IsPage(c) && c.R < 0.97f)
                    beside++;
            }
        }
        bool clipOk = beside == 0;
        _failed |= !clipOk;
        GD.Print($"{(clipOk ? "ok  " : "FAIL")} cast shadow clipped to the pages under the sheet: {beside} pixels darkened beside them");
        _page.SetShadowExtent(-1, 1);

        _page.SetCastShadow(new Color(0, 0, 0, 0), offset);
        book.QueueFree();
        RenderingServer.SetDefaultClearColor(Colors.Black);
    }

    /// <summary>
    /// Thickness (card flp-m3-sheet-lift): a sheet lifting off a 10 px stack and landing on a 20 px one
    /// covers exactly the rect of the page it left at p = 0 and of the page it lands on at p = 1.
    /// </summary>
    private async Task CheckStacks()
    {
        RenderingServer.SetDefaultClearColor(Colors.Black);
        _page.SetFaces(Solid(Front), Solid(Back));
        _page.SetShading(null, 0, 0, 0);
        _page.SetShape(TurnShape.Default);
        _page.Direction = TurnDirection.Forward;
        _page.SetStacks(10, 20, 0, 0);
        foreach (var (p, stack, right) in new[] { (0f, 10, true), (1f, 20, false) })
        {
            _page.Progress = p;
            var image = await Shot();
            int x = (int)(_page.Position.X + (right ? 0.5f : -0.5f) * PageSize.X);
            int top = (int)_page.Position.Y - stack, bottom = (int)(_page.Position.Y + PageSize.Y) - stack;
            bool Lit(int y) => image.GetPixel(x, y) is var c && (c.R > 0.5f || c.B > 0.5f);
            bool ok = !Lit(top - 2) && Lit(top + 1) && Lit(bottom - 2) && !Lit(bottom + 1);
            _failed |= !ok;
            GD.Print($"{(ok ? "ok  " : "FAIL")} stacks p={p:0}: page spans y {top}..{bottom} on the {(right ? "right" : "left")} ({stack} px stack)");
        }
        _page.SetStacks(0, 0, 0, 0);
    }

    /// <summary>
    /// Spine strip (card flp-m3-spine-strip): a rigid cover turning on its edge of a 12 px spine starts on
    /// the right board (6 px off the middle) and lands on the left one, never covering the strip at rest.
    /// </summary>
    private async Task CheckHinge()
    {
        RenderingServer.SetDefaultClearColor(Colors.Black);
        _page.SetFaces(Solid(Front), Solid(Back));
        _page.SetShape(TurnShape.Rigid(TurnShape.Default.Lift));
        _page.Direction = TurnDirection.Forward;
        _page.SetHinge(6, -6);
        foreach (var (p, right) in new[] { (0f, true), (1f, false) })
        {
            _page.Progress = p;
            var image = await Shot();
            int spine = (int)_page.Position.X, y = (int)(_page.Position.Y + PageSize.Y / 2);
            int side = right ? 1 : -1;
            bool Lit(int x) => image.GetPixel(x, y) is var c && (c.R > 0.5f || c.B > 0.5f);
            bool ok = !Lit(spine + side * 3) && Lit(spine + side * 8) && Lit(spine + side * (6 + (int)PageSize.X - 2)) && !Lit(spine + side * (6 + (int)PageSize.X + 2));
            _failed |= !ok;
            GD.Print($"{(ok ? "ok  " : "FAIL")} hinge p={p:0}: the cover lies on the {(right ? "right" : "left")} board, clear of the spine strip");
        }
        _page.SetHinge(0, 0);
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
