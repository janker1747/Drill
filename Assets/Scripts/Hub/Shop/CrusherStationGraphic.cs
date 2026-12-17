using UnityEngine;
using UnityEngine.UI;

// Two meshes on the existing UI material. No texture, tween or particle allocations per rock.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CrusherStationGraphic : MaskableGraphic
{
    private static readonly Color32 Steel = new(87, 100, 133, 255), Edge = new(169, 186, 212, 255);
    private static readonly Color32 Ink = new(17, 15, 34, 255), Recess = new(36, 38, 57, 255);
    private int frame;
    private float progress;
    private bool belt;
    private float sparkUntil;

    internal void SetProgress(float amount)
    {
        progress = Mathf.Clamp01(amount);
        SetVerticesDirty();
    }

    internal void Feed(float elapsed, bool spark = false)
    {
        if (spark) sparkUntil = elapsed + .19f;
        if (elapsed == 0) sparkUntil = 0;
        int next = Mathf.FloorToInt(elapsed * 24);
        if (belt && next == frame && !spark) return;
        belt = true;
        frame = next;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (belt)
        {
            Conveyor(vh, -1);
            Conveyor(vh, 1);
            if (frame < sparkUntil * 24)
            {
                for (int i = 0; i < 6; i++)
                {
                    int age = (frame + 3*i) % 7;
                    int x = (i % 2 == 0 ? 1 : -1) * (9 + age * (i % 3 + 1));
                    Box(vh, x, 47 + age * (5 + i % 2) - age * age / 2, 2, 2,
                        age < 3 ? WorkstationPalette.Cream : WorkstationPalette.Amber);
                }
            }
            return;
        }

        const int length = 184;
        int filled = Mathf.RoundToInt(length * progress);
        Box(vh, -101, 2, length + 2, 10, WorkstationPalette.Rim);
        Box(vh, -100, 3, length, 8, Ink);
        Box(vh, -100, 4, filled, 6, WorkstationPalette.Orange);
        Box(vh, -100, 8, filled, 2, WorkstationPalette.Amber);
        for (int i = 1; i < 20; i++)
            Box(vh, -100 + Mathf.RoundToInt(length * i / 20f), 3, 1, i % 5 == 0 ? 8 : 3, Ink);
        Box(vh, -101 + filled, 1, 3, 12, WorkstationPalette.Cream);
    }

    private void Conveyor(VertexHelper vh, int side)
    {
        int left = side < 0 ? -94 : 19;
        Box(vh, left, 65, 75, 12, Ink);
        Box(vh, left + 2, 67, 71, 8, Recess);
        Box(vh, left + 1, 75, 73, 2, Steel);
        for (int i = 0; i < 7; i++)
            Box(vh, left + 2 + i * 10 + (10 - frame * 2 * side % 10) % 10, 75, 3, 2, Edge);
        for (int i = 0; i < 4; i++)
        {
            int x = left + 7 + 20 * i;
            Box(vh, x - 4, 68, 8, 6, Steel);
            Box(vh, x - 3, 67, 6, 8, Steel);
            Box(vh, x - 2, 69, 4, 4, Ink);
            float angle = -side * frame * .39f;
            Box(vh, x - 1 + Mathf.RoundToInt(3 * Mathf.Cos(angle)),
                70 + Mathf.RoundToInt(3 * Mathf.Sin(angle)), 2, 2, Edge);
        }
        Box(vh, left + 4, 64, 67, 2, WorkstationPalette.Orange);
    }

    private static void Box(VertexHelper vh, int x, int y, int width, int height, Color32 tint)
    {
        if (width <= 0) return;
        int i = vh.currentVertCount;
        vh.AddVert(new Vector3(x, y), tint, Vector2.zero);
        vh.AddVert(new Vector3(x, y + height), tint, Vector2.zero);
        vh.AddVert(new Vector3(x + width, y + height), tint, Vector2.zero);
        vh.AddVert(new Vector3(x + width, y), tint, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }
}
