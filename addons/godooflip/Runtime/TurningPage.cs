using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Flip;

/// <summary>
/// The page in the air (brief godooflip §4.2): a <see cref="PageGrid"/> mesh moved by
/// <c>flip_page.gdshader</c>. Its position is the top of the spine. The book sets the textures, the
/// shape and the progress; this node only forwards them to the shader.
/// </summary>
public partial class TurningPage : MeshInstance2D
{
    public const string ShaderPath = "res://addons/godooflip/Resources/flip_page.gdshader";

    /// <summary>Margin around the book for the canvas rect, in page sizes: the lifted page rises above it.</summary>
    private const float CullMargin = 1f;

    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>(ShaderPath) };
    private Vector2 _pageSize = new(400, 560);

    public TurningPage()
    {
        Material = _material;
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
    }

    public Vector2 PageSize
    {
        get => _pageSize;
        set
        {
            _pageSize = value;
            _material.SetShaderParameter("page_size", value);
            UpdateCullRect();
        }
    }

    public float Progress
    {
        get => _material.GetShaderParameter("progress").AsSingle();
        set => _material.SetShaderParameter("progress", value);
    }

    public TurnDirection Direction
    {
        get => _material.GetShaderParameter("backward").AsBool() ? TurnDirection.Backward : TurnDirection.Forward;
        set => _material.SetShaderParameter("backward", value == TurnDirection.Backward);
    }

    public void SetShape(TurnShape shape)
    {
        _material.SetShaderParameter("peak_bend", shape.PeakBend);
        _material.SetShaderParameter("row_delay", shape.RowDelay);
        _material.SetShaderParameter("curl", (int)shape.Curl);
        _material.SetShaderParameter("lift", shape.Lift);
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
    }
}
