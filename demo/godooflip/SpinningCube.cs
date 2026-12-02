using Godot;

namespace Godoodads.Demo.Flip;

/// <summary>The journal demo's "game": a cube that spins while the tree runs, so a pause is plain to see.</summary>
public partial class SpinningCube : MeshInstance3D
{
    public override void _Process(double delta)
    {
        RotateY((float)delta * 0.9f);
        RotateX((float)delta * 0.4f);
    }
}
