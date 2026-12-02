using System;
using Godot;

namespace Godoodads.Flip.Core;

/// <summary>
/// The turning page's grid (brief godooflip §4.2): (columns + 1) × (rows + 1) points in page UV space,
/// row by row from the top, each row from the spine (u = 0) to the outer edge (u = 1). Each cell is two
/// triangles. Triangles are ordered by row, then by increasing u, so where a curled row folds over itself
/// its outer part, which is nearer the viewer, is drawn last.
/// </summary>
public static class PageGrid
{
    public const int DefaultColumns = 24;
    public const int DefaultRows = 12;

    public static int PointIndex(int column, int row, int columns) => row * (columns + 1) + column;

    public static Vector2[] Uvs(int columns, int rows)
    {
        Check(columns, rows);
        var uvs = new Vector2[(columns + 1) * (rows + 1)];
        for (int j = 0; j <= rows; j++)
        for (int i = 0; i <= columns; i++)
            uvs[PointIndex(i, j, columns)] = new Vector2(i / (float)columns, j / (float)rows);
        return uvs;
    }

    /// <summary>
    /// Triangle indices, six per cell: (top left, top right, bottom left) and (top right, bottom right,
    /// bottom left). Every triangle has the same winding on the flat page.
    /// </summary>
    public static int[] Indices(int columns, int rows)
    {
        Check(columns, rows);
        var indices = new int[columns * rows * 6];
        int n = 0;
        for (int j = 0; j < rows; j++)
        for (int i = 0; i < columns; i++)
        {
            int a = PointIndex(i, j, columns), b = a + 1, c = PointIndex(i, j + 1, columns), d = c + 1;
            indices[n++] = a; indices[n++] = b; indices[n++] = c;
            indices[n++] = b; indices[n++] = d; indices[n++] = c;
        }
        return indices;
    }

    private static void Check(int columns, int rows)
    {
        if (columns < 1 || rows < 1)
            throw new ArgumentOutOfRangeException(nameof(columns), "A page grid needs at least one column and one row.");
    }
}
