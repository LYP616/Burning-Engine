using System.Collections.Generic;
using UnityEngine;

// The apron curves across the last two boxes. Project the vertices once, so their
// paint follows the contour without intersecting the road or floating over the tires.
internal static class AlderPitMarking
{
    private static readonly float[] Columns = { -7.5f, -7f, -4.8f, -2.4f, 0, 2.4f, 4.8f, 6, 6.4f, 7, 7.5f };
    private static readonly float[] Rows = { -3.4f, -3, -1.5f, 0, 1.5f, 3, 3.4f };

    internal static Mesh Project(Collider road, Vector3 center, Vector2 axes)
    {
        int stride = Rows.Length;
        var points = new Vector3[Columns.Length * stride];
        var outline = new List<int>();
        var paint = new List<int>();
        for (int x = 0; x < Columns.Length; x++)
        for (int z = 0; z < stride; z++)
        {
            var p = center + new Vector3(Columns[x] * axes.x, 0, Rows[z] * axes.y);
            if (road.Raycast(new Ray(p + Vector3.up * 3f, Vector3.down), out var hit, 6f))
                p.y = hit.point.y + .09f;
            int i = x * stride + z;
            points[i] = p;
            if (x == 0 || z == 0) continue;
            bool edge = x == 1 || x == Columns.Length - 1 || z == 1 || z == stride - 1;
            var triangles = edge || Columns[x] == 6.4f ? outline : paint;
            int a = i - stride - 1, b = i - stride, c = i - 1;
            if (axes.x * axes.y < 0f) (b, c) = (c, b);
            triangles.Add(a); triangles.Add(b); triangles.Add(i);
            triangles.Add(i); triangles.Add(c); triangles.Add(a);
        }
        var mesh = new Mesh { name = "Pit box markings", vertices = points, subMeshCount = 2 };
        mesh.SetTriangles(outline, 0);
        mesh.SetTriangles(paint, 1);
        mesh.RecalculateBounds();
        return mesh;
    }
}
