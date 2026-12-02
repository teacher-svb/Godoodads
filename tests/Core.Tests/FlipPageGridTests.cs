using System;
using System.Linq;
using Godot;
using Godoodads.Flip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooflip §4.2: the turning page's grid and its triangle order.
public class FlipPageGridTests
{
    [Fact]
    public void Points_run_row_by_row_from_the_spine()
    {
        var uvs = PageGrid.Uvs(4, 2);
        Assert.Equal(15, uvs.Length);
        Assert.Equal(new Vector2(0, 0), uvs[0]);
        Assert.Equal(new Vector2(1, 0), uvs[4]);
        Assert.Equal(new Vector2(0, 0.5f), uvs[5]);
        Assert.Equal(new Vector2(1, 1), uvs[14]);
    }

    [Fact]
    public void Every_cell_is_two_triangles_with_the_same_winding()
    {
        const int columns = 5, rows = 3;
        var uvs = PageGrid.Uvs(columns, rows);
        var indices = PageGrid.Indices(columns, rows);
        Assert.Equal(columns * rows * 6, indices.Length);
        Assert.All(indices, i => Assert.InRange(i, 0, uvs.Length - 1));
        float area = 0;
        for (int t = 0; t < indices.Length; t += 3)
        {
            var (a, b, c) = (uvs[indices[t]], uvs[indices[t + 1]], uvs[indices[t + 2]]);
            float cross = (b - a).Cross(c - a);
            Assert.True(cross > 0, $"triangle {t / 3}");
            area += cross / 2;
        }
        Assert.Equal(1f, area, 4); // the triangles tile the page exactly once
    }

    [Fact]
    public void Triangles_go_by_row_then_outward_so_the_outer_part_of_a_fold_is_drawn_last()
    {
        const int columns = 6, rows = 4;
        var uvs = PageGrid.Uvs(columns, rows);
        var indices = PageGrid.Indices(columns, rows);
        var keys = Enumerable.Range(0, indices.Length / 3)
            .Select(t => new[] { indices[3 * t], indices[3 * t + 1], indices[3 * t + 2] }.Select(i => uvs[i]))
            .Select(points => (Row: points.Min(p => p.Y), U: points.Min(p => p.X)))
            .ToArray();
        for (int t = 1; t < keys.Length; t++)
            Assert.True(keys[t].Row > keys[t - 1].Row || (keys[t].Row == keys[t - 1].Row && keys[t].U >= keys[t - 1].U), $"triangle {t}");
    }

    [Fact]
    public void An_empty_grid_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PageGrid.Uvs(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => PageGrid.Indices(3, 0));
    }
}
