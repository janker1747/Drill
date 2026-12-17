using UnityEngine;

/// <summary>Five progress segments along the rear edge of the drill's body sprite.</summary>
public sealed class PlayerExperienceContour : MonoBehaviour
{
    // Points in the 44 × 45 body sprite, measured from the top left.
    private static readonly Vector2[] RearEdge =
    {
        new(3.5f, 6.4f), new(4.5f, 4.5f), new(7f, 2.6f),
        new(37f, 2.6f), new(39.5f, 4.5f), new(40.5f, 6.4f)
    };
    private const int SegmentCount = 5;
    private readonly LineRenderer[] fills = new LineRenderer[SegmentCount];
    private readonly Vector3[] points = new Vector3[RearEdge.Length];
    private readonly float[] distances = new float[RearEdge.Length];
    private float length, gap;

    public Vector3 WorldTarget => transform.TransformPoint(At(length * .5f));

    public void Initialize(SpriteRenderer body)
    {
        Sprite sprite = body.sprite;
        float pixel = sprite.rect.width / (44f * sprite.pixelsPerUnit);
        for (int i = 0; i < RearEdge.Length; i++)
        {
            Vector2 normalized = new(RearEdge[i].x / 44f, 1f - RearEdge[i].y / 45f);
            Vector2 position = (Vector2.Scale(normalized, sprite.rect.size) - sprite.pivot) / sprite.pixelsPerUnit;
            points[i] = new Vector3(position.x, position.y, 0f);
            if (i > 0) distances[i] = distances[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }
        length = distances[distances.Length - 1];
        gap = pixel * .85f;
        for (int i = 0; i < SegmentCount; i++)
        {
            var track = CreateLine(body, "Track " + (i + 1), pixel * 2.3f, new Color32(22, 37, 49, 255), 5);
            SetRange(track, SegmentStart(i), SegmentEnd(i));
            fills[i] = CreateLine(body, "Fill " + (i + 1), pixel * 1.55f, new Color32(94, 233, 255, 255), 6);
        }
        SetProgress(0f);
    }

    public void SetProgress(float progress)
    {
        float total = Mathf.Clamp01(progress) * SegmentCount;
        for (int i = 0; i < SegmentCount; i++)
        {
            float fill = Mathf.Clamp01(total - i);
            fills[i].enabled = fill > 0f;
            if (fill > 0f)
                SetRange(fills[i], SegmentStart(i), Mathf.Lerp(SegmentStart(i), SegmentEnd(i), fill));
        }
    }

    private float SegmentStart(int index) => index * length / SegmentCount + gap * .5f;
    private float SegmentEnd(int index) => (index + 1) * length / SegmentCount - gap * .5f;

    private void SetRange(LineRenderer line, float start, float end)
    {
        int count = 2;
        for (int i = 1; i < points.Length - 1; i++)
            if (distances[i] > start && distances[i] < end) count++;
        line.positionCount = count;
        line.SetPosition(0, At(start));
        int index = 1;
        for (int i = 1; i < points.Length - 1; i++)
            if (distances[i] > start && distances[i] < end) line.SetPosition(index++, points[i]);
        line.SetPosition(index, At(end));
    }

    private Vector3 At(float distance)
    {
        for (int i = 1; i < points.Length; i++)
            if (distance <= distances[i])
                return Vector3.Lerp(points[i - 1], points[i], Mathf.InverseLerp(distances[i - 1], distances[i], distance));
        return points[points.Length - 1];
    }

    private LineRenderer CreateLine(SpriteRenderer body, string objectName, float width, Color color, int order)
    {
        var line = new GameObject(objectName, typeof(LineRenderer)).GetComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.useWorldSpace = false;
        line.sharedMaterial = body.sharedMaterial;
        line.alignment = LineAlignment.TransformZ;
        line.startWidth = line.endWidth = width;
        line.startColor = line.endColor = color;
        line.sortingLayerID = body.sortingLayerID;
        line.sortingOrder = body.sortingOrder + order;
        return line;
    }
}
