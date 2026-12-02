namespace Godoodads.Tests.Flip;

using Godot;
using GdUnit4;
using Godoodads.Flip;
using Godoodads.Flip.Core;
using static GdUnit4.Assertions;

// Brief godooflip §4.2: the turning page node forwards its state to flip_page.gdshader.
[TestSuite]
public class TurningPageTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void The_page_mesh_is_the_core_grid()
    {
        var page = new TurningPage();
        var arrays = page.Mesh.SurfaceGetArrays(0);
        AssertThat(arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array().Length).IsEqual(PageGrid.Uvs(PageGrid.DefaultColumns, PageGrid.DefaultRows).Length);
        AssertThat(arrays[(int)Mesh.ArrayType.Index].AsInt32Array()).IsEqual(PageGrid.Indices(PageGrid.DefaultColumns, PageGrid.DefaultRows));
        page.Build(4, 3);
        AssertThat(page.Mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Index].AsInt32Array().Length).IsEqual(4 * 3 * 6);
        page.Free();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Settings_reach_the_shader_under_the_names_it_declares()
    {
        var page = new TurningPage { PageSize = new Vector2(320, 450), Progress = 0.4f, Direction = TurnDirection.Backward };
        page.SetShape(new TurnShape(2f, 0.5f, CurlMode.BottomFirst, 0.2f));
        var material = (ShaderMaterial)page.Material;
        var declared = new System.Collections.Generic.HashSet<string>();
        foreach (var uniform in material.Shader.GetShaderUniformList())
            declared.Add(uniform.AsGodotDictionary()["name"].AsString());
        foreach (var name in new[] { "front_texture", "back_texture", "page_size", "progress", "backward", "peak_bend", "row_delay", "curl", "lift" })
            AssertThat(declared.Contains(name)).OverrideFailureMessage(name).IsTrue();
        AssertThat(material.GetShaderParameter("page_size").AsVector2()).IsEqual(new Vector2(320, 450));
        AssertThat(page.Progress).IsEqualApprox(0.4f, 1e-6f);
        AssertThat(page.Direction).IsEqual(TurnDirection.Backward);
        AssertThat(material.GetShaderParameter("peak_bend").AsSingle()).IsEqual(2f);
        AssertThat(material.GetShaderParameter("curl").AsInt32()).IsEqual((int)CurlMode.BottomFirst);
        page.Free();
    }
}
