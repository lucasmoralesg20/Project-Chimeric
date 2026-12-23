using UnityEngine;
using UnityEngine.UI;

// Marco vectorial del HUD. El borde conserva su grosor aunque crezca la barra.
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class HudPlate : MaskableGraphic
{
    public Color edge = new Color(1f, 0.96f, 0.87f, 0.85f);
    [Min(0f)] public float border = 1.5f;
    [Min(0f)] public float slant = 18f;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 0 || r.height <= 0) return;

        float offset = Mathf.Min(slant, r.width * 0.48f);
        float slope = offset / r.height;
        float thickness = Mathf.Min(border, Mathf.Min(r.height, r.width - offset) * 0.45f);
        if (thickness <= 0)
        {
            Corners(mesh, r, offset, color);
            Quad(mesh, 0, 1, 2, 3);
            return;
        }

        // Dos contornos independientes permiten un centro translúcido sin teñir el borde.
        float inset = thickness * (Mathf.Sqrt(1 + slope * slope) + slope);
        Rect inner = Rect.MinMaxRect(r.xMin + inset, r.yMin + thickness,
            r.xMax - inset, r.yMax - thickness);
        Corners(mesh, r, offset, edge);
        Corners(mesh, inner, slope * inner.height, edge);
        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            Quad(mesh, i, next, next + 4, i + 4);
        }
        if (color.a > 0)
        {
            Corners(mesh, inner, slope * inner.height, color);
            Quad(mesh, 8, 9, 10, 11);
        }
    }

    private static void Corners(VertexHelper mesh, Rect r, float dx, Color tint)
    {
        Point(mesh, r.xMin, r.yMin, tint);
        Point(mesh, r.xMin + dx, r.yMax, tint);
        Point(mesh, r.xMax, r.yMax, tint);
        Point(mesh, r.xMax - dx, r.yMin, tint);
    }

    private static void Point(VertexHelper mesh, float x, float y, Color tint)
    {
        mesh.AddVert(new Vector3(x, y), tint, Vector2.zero);
    }

    private static void Quad(VertexHelper mesh, int a, int b, int c, int d)
    {
        mesh.AddTriangle(a, b, c);
        mesh.AddTriangle(a, c, d);
    }
}
