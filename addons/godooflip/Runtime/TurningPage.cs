using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Flip;

/// <summary>
/// The page in the air (brief godooflip §4.2): a <see cref="PageGrid"/> mesh moved by
/// <c>flip_page.gdshader</c>, with its cast shadow, the same mesh moved by <c>flip_shadow.gdshader</c>,
/// drawn behind it. Its position is the top of the spine. The book sets the textures, the shape, the
/// shading and the progress; this node only forwards them to the shaders.
/// </summary>
public partial class TurningPage : MeshInstance2D
{
    public const string ShaderPath = "res://addons/godooflip/Resources/flip_page.gdshader";
    public const string ShadowShaderPath = "res://addons/godooflip/Resources/flip_shadow.gdshader";

    /// <summary>Margin around the book for the canvas rect, in page sizes: the lifted page rises above it.</summary>
    private const float CullMargin = 1f;

    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>(ShaderPath) };
    private readonly GradientTexture1D _spineShadow = new() { Width = 64 };
    private readonly ShaderMaterial _shadowMaterial = new() { Shader = GD.Load<Shader>(ShadowShaderPath) };
    private readonly MeshInstance2D _shadow;
    private Vector2 _pageSize = new(400, 560);

    public TurningPage()
    {
        Material = _material;
        // Behind the page, but in its z index: above the resting pages.
        _shadow = new MeshInstance2D { Name = "Shadow", Material = _shadowMaterial, ShowBehindParent = true, Visible = false };
        AddChild(_shadow, @internal: InternalMode.Back);
        Build(PageGrid.DefaultColumns, PageGrid.DefaultRows);
    }

    /// <summary>Rebuilds the grid. More cells give a smoother curl.</summary>
    public void Build(int columns, int rows)
    {
        var uvs = PageGrid.Uvs(columns, rows);
        var vertices = new Vector2[uvs.Length];
        for (int i = 0; i < uvs.Length; i++)
            vertices[i] = uvs[i] * _pageSize; // replaced by the shader; keeps the mesh's own rect sensible
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = PageGrid.Indices(columns, rows);
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        Mesh = mesh;
        _shadow.Mesh = mesh;
    }

    public Vector2 PageSize
    {
        get => _pageSize;
        set
        {
            _pageSize = value;
            SetBoth("page_size", value);
            UpdateCullRect();
        }
    }

    public float Progress
    {
        get => _material.GetShaderParameter("progress").AsSingle();
        set => SetBoth("progress", value);
    }

    public TurnDirection Direction
    {
        get => _material.GetShaderParameter("backward").AsBool() ? TurnDirection.Backward : TurnDirection.Forward;
        set => SetBoth("backward", value == TurnDirection.Backward);
    }

    public void SetShape(TurnShape shape)
    {
        SetBoth("peak_bend", shape.PeakBend);
        SetBoth("row_delay", shape.RowDelay);
        SetBoth("curl", (int)shape.Curl);
        _material.SetShaderParameter("lift", shape.Lift);
    }

    /// <summary>
    /// Spine shadow and curl shading (§4.2). A null gradient or a zero width turns the spine shadow off;
    /// a zero <paramref name="curlShading"/> turns the curl shading off.
    /// </summary>
    public void SetShading(Gradient spineShadow, float spineShadowWidth, float curlShading, float lightAngle)
    {
        bool spine = spineShadow != null && spineShadowWidth > 0;
        _spineShadow.Gradient = spineShadow;
        _material.SetShaderParameter("spine_shadow", spine ? _spineShadow : null);
        _material.SetShaderParameter("spine_shadow_width", spine ? spineShadowWidth : 0f);
        _material.SetShaderParameter("curl_shading", curlShading);
        _material.SetShaderParameter("light_angle", lightAngle);
    }

    /// <summary>
    /// Stack heights on screen, in pixels (§4.1 Thickness): the sheet lies at <paramref name="start"/> before
    /// its turn and at <paramref name="end"/> after it; the stacks under it are <paramref name="left"/> and
    /// <paramref name="right"/> high, for its cast shadow. All 0 for a flat book.
    /// </summary>
    public void SetStacks(float start, float end, float left, float right)
    {
        _material.SetShaderParameter("stack_from_to", new Vector2(start, end));
        _shadowMaterial.SetShaderParameter("stack_heights", new Vector2(left, right));
    }

    /// <summary>
    /// Where the hinge is, off the middle, when the turn starts and when it lands (§4.3): a cover turns on its
    /// own edge of the spine strip, so its hinge crosses the strip. 0 for pages, which meet in the middle.
    /// </summary>
    public void SetHinge(float start, float end) => SetBoth("hinge_from_to", new Vector2(start, end));

    /// <summary>The shadow cast on the resting pages; a colour with alpha 0 turns it off.</summary>
    public void SetCastShadow(Color colour, float offset)
    {
        _shadowMaterial.SetShaderParameter("shadow_colour", colour);
        _shadowMaterial.SetShaderParameter("shadow_offset", offset);
        _shadow.Visible = colour.A > 0;
    }

    /// <summary>
    /// The pages under the sheet, in page widths from the spine (−1 to 1 for an open spread; 0 on the side
    /// with no page), so the cast shadow never falls beside the book.
    /// </summary>
    public void SetShadowExtent(float left, float right) =>
        _shadowMaterial.SetShaderParameter("book_extent", new Vector2(left, right));

    private void SetBoth(StringName name, Variant value)
    {
        _material.SetShaderParameter(name, value);
        _shadowMaterial.SetShaderParameter(name, value);
    }

    public void SetFaces(Texture2D front, Texture2D back)
    {
        _material.SetShaderParameter("front_texture", front);
        _material.SetShaderParameter("back_texture", back);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationEnterCanvas)
            UpdateCullRect();
    }

    /// <summary>
    /// Godot culls a canvas item by its mesh's rect, not by where the shader moves it (brief §10.1), so the
    /// rect covers both pages and the lift above them.
    /// </summary>
    private void UpdateCullRect()
    {
        if (!IsInsideTree())
            return;
        var margin = _pageSize * CullMargin;
        var rect = new Rect2(-_pageSize.X - margin.X, -margin.Y, 2 * _pageSize.X + 2 * margin.X, _pageSize.Y + 2 * margin.Y);
        RenderingServer.CanvasItemSetCustomRect(GetCanvasItem(), true, rect);
        RenderingServer.CanvasItemSetCustomRect(_shadow.GetCanvasItem(), true, rect);
    }
}
