using System.Threading.Tasks;
using Godot;
using Godoodads.Flip;

namespace Godoodads.Demo.Flip;

/// <summary>
/// The journal demo's art, made at load so the repo holds no image files (board decision for M4; brief
/// godooflip §6.6: new art, nothing from the reference): leather covers with a tooled border and title,
/// marbled endpapers and a paper grain.
/// </summary>
public static partial class JournalArt
{
    private static readonly Color Leather = new(0.34f, 0.18f, 0.11f);
    private static readonly Color Gold = new(0.83f, 0.67f, 0.34f);
    private static readonly Vector2I CoverPixels = new(512, 704);

    /// <summary>Fills <paramref name="style"/> with the demo's art; the covers render over the next frames.</summary>
    public static async Task Apply(Node host, FlipBookStyle style)
    {
        style.PaperColour = new Color(0.95f, 0.91f, 0.82f);
        style.PaperTexture = Noise(512, 512, seed: 3, frequency: 0.35f,
            new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { new Color(0.91f, 0.86f, 0.75f), new Color(0.98f, 0.95f, 0.87f) } });
        var marble = Marble();
        style.FrontCoverInside = marble;
        style.BackCoverInside = marble;
        style.CoverColour = Leather;
        style.SpineColour = Leather.Darkened(0.25f);
        style.CoverEdgeColour = Leather.Darkened(0.5f);
        style.FrontCoverOutside = await Render(host, Cover("Expedition\nJournal", emblem: true));
        style.BackCoverOutside = await Render(host, Cover(null, emblem: true));
    }

    /// <summary>Fractal noise coloured through <paramref name="ramp"/>: built at once, unlike NoiseTexture2D.</summary>
    private static ImageTexture Noise(int width, int height, int seed, float frequency, Gradient ramp, bool warp = false)
    {
        var noise = new FastNoiseLite
        {
            Seed = seed,
            NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex,
            Frequency = frequency,
            FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
            FractalOctaves = 4,
            DomainWarpEnabled = warp,
            DomainWarpAmplitude = 60f,
            DomainWarpFrequency = 0.01f,
        };
        var grey = noise.GetImage(width, height, invert: false, in3DSpace: false, normalize: true);
        var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            image.SetPixel(x, y, ramp.Sample(grey.GetPixel(x, y).R));
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>Marbled endpaper: a cream ground with soft blue veins and thin rust lines in warped noise.</summary>
    private static ImageTexture Marble() => Noise(384, 528, seed: 11, frequency: 0.004f, new Gradient
    {
        Offsets = new[] { 0f, 0.35f, 0.47f, 0.5f, 0.53f, 0.65f, 1f },
        Colors = new[]
        {
            new Color(0.86f, 0.82f, 0.72f), new Color(0.84f, 0.8f, 0.7f), new Color(0.5f, 0.6f, 0.72f),
            new Color(0.62f, 0.34f, 0.22f), new Color(0.5f, 0.6f, 0.72f), new Color(0.84f, 0.8f, 0.7f),
            new Color(0.88f, 0.84f, 0.74f),
        },
    }, warp: true);

    /// <summary>A leather cover: grain, a tooled double border, an optional title and a compass emblem.</summary>
    private static Control Cover(string title, bool emblem)
    {
        var root = new Control { Size = CoverPixels };
        root.AddChild(new ColorRect { Color = Leather, Size = CoverPixels });
        root.AddChild(new TextureRect
        {
            Texture = Noise(256, 352, seed: 7, frequency: 0.08f,
                new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { new Color(0, 0, 0, 0.28f), new Color(1, 0.9f, 0.8f, 0.06f) } }),
            Size = CoverPixels,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        });
        root.AddChild(Border(28, 3));
        root.AddChild(Border(40, 1));
        if (title != null)
        {
            var label = new Label
            {
                Text = title,
                HorizontalAlignment = HorizontalAlignment.Center,
                Position = new Vector2(0, 150),
                Size = new Vector2(CoverPixels.X, 160),
            };
            label.AddThemeFontSizeOverride("font_size", 52);
            label.AddThemeColorOverride("font_color", Gold);
            label.AddThemeColorOverride("font_outline_color", Leather.Darkened(0.6f));
            label.AddThemeConstantOverride("outline_size", 6);
            root.AddChild(label);
        }
        if (emblem)
            root.AddChild(new Compass { Position = new Vector2(CoverPixels.X / 2 - 70, title != null ? 380 : 282), Size = new Vector2(140, 140), Ink = Gold });
        return root;
    }

    private static Panel Border(int inset, int width)
    {
        var box = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = Gold, DrawCenter = false };
        box.SetBorderWidthAll(width);
        box.SetCornerRadiusAll(6);
        var panel = new Panel { Position = new Vector2(inset, inset), Size = CoverPixels - 2 * new Vector2I(inset, inset) };
        panel.AddThemeStyleboxOverride("panel", box);
        return panel;
    }

    /// <summary>
    /// Renders <paramref name="content"/> once in an off-screen viewport and returns it as a texture. With a
    /// renderer that cannot read back (headless), the viewport stays and its live texture is used.
    /// </summary>
    private static async Task<Texture2D> Render(Node host, Control content, int frames = 2)
    {
        var viewport = new SubViewport
        {
            Size = CoverPixels,
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        viewport.AddChild(content);
        host.AddChild(viewport);
        for (int i = 0; i < frames; i++)
            await host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = viewport.GetTexture().GetImage();
        if (image == null || image.IsEmpty())
        {
            viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            return viewport.GetTexture();
        }
        viewport.QueueFree();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>A tooled compass rose.</summary>
    private sealed partial class Compass : Control
    {
        public Color Ink { get; set; } = Gold;

        public override void _Draw()
        {
            var c = Size / 2;
            float r = Mathf.Min(Size.X, Size.Y) / 2 - 2;
            DrawArc(c, r, 0, Mathf.Tau, 64, Ink, 2, true);
            DrawArc(c, r * 0.82f, 0, Mathf.Tau, 64, Ink, 1, true);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.Tau / 8 - Mathf.Pi / 2;
                float length = i % 2 == 0 ? r * 0.95f : r * 0.55f;
                var tip = c + Vector2.FromAngle(a) * length;
                var left = c + Vector2.FromAngle(a - Mathf.Pi / 2) * r * 0.12f;
                var right = c + Vector2.FromAngle(a + Mathf.Pi / 2) * r * 0.12f;
                DrawColoredPolygon(new[] { left, tip, right, c }, i % 2 == 0 ? Ink : Ink.Darkened(0.35f));
            }
            DrawCircle(c, r * 0.08f, Ink.Darkened(0.4f));
        }
    }
}
