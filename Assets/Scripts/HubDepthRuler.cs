using UnityEngine;
using UnityEngine.UI;

/// <summary>Last-run depth relative to the saved best. Rebuilds only when its data or size changes.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class HubDepthRuler : MaskableGraphic
{
    [SerializeField, Range(0, 1)] private float ratio;
    public float Ratio { get => ratio; set { value = Mathf.Clamp01(value); if (Mathf.Approximately(value, ratio)) return; ratio = value; SetVerticesDirty(); } }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear(); var r = rectTransform.rect;
        const int count = 20; float step = (r.width - 7) / count;
        if (step <= 0) return;
        for (int i = 0; i < count; i++)
        {
            Rect cell = new Rect(r.xMin + i * step, r.yMin + 1, Mathf.Max(.1f, step - 1), Mathf.Max(1, r.height - 2));
            Quad(mesh, cell, new Color32(11, 53, 76, 255));
            float fill = Mathf.Clamp01(ratio * count - i);
            if (fill > 0) { cell.width *= fill; Quad(mesh, cell, new Color32(27, 220, 235, 255)); }
        }
        // Fixed amber endpoint is the saved best; the cyan segments show the last run.
        float x = r.xMax - 5, y = r.center.y;
        Quad(mesh, new Rect(x - 3, y + 1, 6, 2), new Color32(255, 191, 46, 255));
        Quad(mesh, new Rect(x - 2, y, 4, 1), new Color32(255, 191, 46, 255));
        Quad(mesh, new Rect(x - 1, y - 2, 2, 2), new Color32(238, 139, 10, 255));
    }
    private void Quad(VertexHelper mesh, Rect r, Color tint)
    {
        int start = mesh.currentVertCount; Color32 c = tint * color;
        mesh.AddVert(new Vector2(r.xMin, r.yMin), c, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMin, r.yMax), c, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMax), c, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMin), c, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2); mesh.AddTriangle(start + 2, start + 3, start);
    }
}
