using UnityEngine;
using UnityEngine.UI;

/// One mesh on the existing depth readout, no separate overlay over the mine.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class DrillTachometer : MaskableGraphic
{
    private const int Bars = 16;
    private int lit;
    private bool burning;

    public void Read(PlayerSystem player)
    {
        int next = Mathf.Clamp(Mathf.CeilToInt(player.DrillGauge * Bars), 0, Bars);
        if (next == lit && burning == player.IsOverdriving) return;
        lit = next;
        burning = player.IsOverdriving;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        float width = r.width / Bars;
        for (int i = 0; i < Bars; i++)
        {
            float left = r.xMin + i * width;
            float bottom = r.yMin;
            float top = r.yMax - (burning || i >= 12 ? 0 : r.height * (i < 8 ? .28f : .14f));
            float right = left + width * .84f;
            Color32 tint = i >= lit ? new Color32(82, 71, 65, 255) :
                burning ? new Color32(106, 250, 255, 255) :
                i >= 12 ? new Color32(255, 97, 52, 255) : new Color32(255, 182, 53, 255);
            int v = mesh.currentVertCount;
            mesh.AddVert(new Vector3(left, bottom), tint, Vector2.zero);
            mesh.AddVert(new Vector3(left, top), tint, Vector2.zero);
            mesh.AddVert(new Vector3(right, top), tint, Vector2.zero);
            mesh.AddVert(new Vector3(right, bottom), tint, Vector2.zero);
            mesh.AddTriangle(v, v+1, v+2);
            mesh.AddTriangle(v+2, v+3, v);
        }
    }
}
