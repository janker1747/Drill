using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One depth scale for the last descent, its record, and nearby token milestones.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class HubDepthRuler : MaskableGraphic
{
    private const int VisibleMilestones = 3;
    private const int Segments = 20;
    private static readonly Color32 UpcomingToken = new(213, 203, 169, 255);

    private enum MarkerState { Upcoming, Next, Claimed }

    [SerializeField, Range(0, 1)] private float ratio;
    private readonly int[] depths = new int[VisibleMilestones];
    private readonly MarkerState[] states = new MarkerState[VisibleMilestones];
    private readonly TMP_Text[] labels = new TMP_Text[VisibleMilestones];
    private TMP_Text tokenWallet;
    private int glintFrame = -1;
    private int markerCount;
    private float startDepth, endDepth = 1, lastDepth, bestDepth;

    public float Ratio
    {
        get => ratio;
        set
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, ratio)) return;
            ratio = value;
            SetVerticesDirty();
        }
    }

    public void ConfigureLegend(TMP_Text recordLabel)
    {
        var parent = rectTransform.parent as RectTransform;
        if (parent == null || recordLabel == null || tokenWallet != null || recordLabel.rectTransform.parent != parent) return;

        // The labels and the balance share the existing depth readout below the last-run numbers.
        rectTransform.anchorMin = new Vector2(.08f, .033f);
        rectTransform.anchorMax = new Vector2(.92f, .108f);
        rectTransform.offsetMin = rectTransform.offsetMax = Vector2.zero;

        Pin(recordLabel.rectTransform, new Vector2(.08f, .21f), new Vector2(.54f, .278f));
        recordLabel.alignment = TextAlignmentOptions.Left;
        recordLabel.fontSizeMax = 14;

        tokenWallet = NewLabel(parent, "Depth token balance", recordLabel);
        tokenWallet.alignment = TextAlignmentOptions.Right;
        tokenWallet.color = WorkstationPalette.Cream;
        tokenWallet.fontSize = tokenWallet.fontSizeMax = 14;
        Pin(tokenWallet.rectTransform, new Vector2(.54f, .21f), new Vector2(.92f, .278f));
        for (int i = 0; i < labels.Length; i++)
            labels[i] = NewLabel(rectTransform, "Token milestone " + (i + 1), recordLabel);
    }

    public void ShowProgress(RockProgression profile)
    {
        var milestones = RockProgression.DepthTokenMilestones;
        int nextDepth = profile.NextDepthTokenMilestone;
        int nextIndex = 0;
        while (nextIndex < milestones.Count && milestones[nextIndex] != nextDepth) nextIndex++;

        // Keep the preceding landmark and the upcoming goals in view as the player gets deeper.
        int first = Mathf.Clamp(nextIndex - 1, 0, Mathf.Max(0, milestones.Count - VisibleMilestones));
        markerCount = Mathf.Min(VisibleMilestones, milestones.Count - first);
        if (markerCount > 0)
        {
            int minimum = milestones[first], maximum = milestones[first + markerCount - 1];
            float margin = Mathf.Max(30f, (maximum - minimum) * .14f);
            startDepth = first == 0 ? 0f : Mathf.Max(0f, minimum - margin);
            endDepth = maximum + margin;
        }

        lastDepth = profile.HasLastRun ? profile.LastDepth : 0f;
        bestDepth = profile.BestDepth;
        Ratio = bestDepth > 0f ? lastDepth / bestDepth : 0f;

        if (tokenWallet != null)
            tokenWallet.text = DrillLanguage.Choose($"ЖЕТОНЫ {profile.DepthTokenBalance}", $"TOKENS {profile.DepthTokenBalance}");
        for (int i = 0; i < labels.Length; i++)
        {
            bool shown = i < markerCount;
            if (shown)
            {
                int depth = milestones[first + i];
                depths[i] = depth;
                states[i] = profile.IsDepthTokenClaimed(depth) ? MarkerState.Claimed
                    : depth == nextDepth ? MarkerState.Next : MarkerState.Upcoming;
                if (labels[i] != null)
                {
                    string reward = RockProgression.TokenReward(depth) > 1 ? " x2" : "";
                    labels[i].text = DrillLanguage.Choose($"{depth} м", $"{depth} m") + reward;
                    labels[i].color = MarkerColor(states[i]);
                }
            }
            if (labels[i] != null) labels[i].gameObject.SetActive(shown);
        }
        PlaceLabels();
        SetVerticesDirty();
    }

    // Five short steps of reflected light across the next stamped token.
    private void Update()
    {
        if (markerCount == 0 || !Application.isPlaying) return;
        int frame = Mathf.FloorToInt(Time.unscaledTime * 14f) % 42;
        if (frame > 4) frame = -1;
        if (frame == glintFrame) return;
        glintFrame = frame;
        SetVerticesDirty();
    }

    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        PlaceLabels();
    }

    private void PlaceLabels()
    {
        if (markerCount == 0) return;
        var r = rectTransform.rect;
        if (r.width < 18 || r.height <= 0) return;

        const float gap = 2f;
        float labelWidth = Mathf.Min(74f, (r.width - gap * (markerCount + 1)) / markerCount);
        float labelHeight = Mathf.Clamp(r.height * 1.18f, 9f, 18f);
        float left = r.xMin + labelWidth * .5f;
        for (int i = 0; i < markerCount; i++)
        {
            var label = labels[i];
            if (label == null) continue;
            float right = r.xMax - labelWidth * .5f - (markerCount - i - 1) * (labelWidth + gap);
            float x = Mathf.Clamp(DepthX(r, depths[i]), left, right);
            label.rectTransform.localPosition = new Vector3(x, r.yMax + 1 + labelHeight * .5f, 0);
            label.rectTransform.sizeDelta = new Vector2(labelWidth, labelHeight);
            label.fontSize = label.fontSizeMax = labelHeight;
            left = x + labelWidth + gap;
        }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var r = rectTransform.rect;
        float step = TrackLength(r) / Segments;
        if (step <= 0) return;

        float filled = markerCount == 0 ? ratio : Mathf.InverseLerp(startDepth, endDepth, lastDepth);
        float trackHeight = Mathf.Max(2, r.height * .42f);
        for (int i = 0; i < Segments; i++)
        {
            var cell = new Rect(r.xMin + 4 + i * step, r.center.y - trackHeight * .5f,
                Mathf.Max(.1f, step - 1), trackHeight);
            Quad(mesh, cell, WorkstationPalette.Rim);
            float fill = Mathf.Clamp01(filled * Segments - i);
            if (fill <= 0) continue;
            cell.width *= fill;
            Quad(mesh, cell, WorkstationPalette.Olive);
        }

        if (bestDepth > 0f)
        {
            float record = DepthX(r, bestDepth), y = r.center.y - trackHeight * .5f - 2;
            Quad(mesh, new Rect(record - 3, y, 6, 2), WorkstationPalette.Amber);
            Quad(mesh, new Rect(record - 1, y + 2, 2, 2), WorkstationPalette.Amber);
        }
        for (int i = 0; i < markerCount; i++) DrawMarker(mesh, r, depths[i], states[i]);
    }

    private void DrawMarker(VertexHelper mesh, Rect r, int depth, MarkerState state)
    {
        float x = DepthX(r, depth), y = r.center.y;
        float unit = Mathf.Clamp(r.height * .125f, 1.1f, 2.2f);
        if (depth % 1000 == 0) unit *= 1.12f;
        var tint = MarkerColor(state);
        // Industrial token stamp, with an open centre for upcoming markers and a horizontal slot when claimed.
        Quad(mesh, new Rect(x - 2 * unit, y - 3 * unit, 4 * unit, 6 * unit), tint);
        Quad(mesh, new Rect(x - 3 * unit, y - 2 * unit, 6 * unit, 4 * unit), tint);
        if (state == MarkerState.Claimed)
            Quad(mesh, new Rect(x - 1.5f * unit, y - .5f * unit, 3 * unit, unit), WorkstationPalette.Ink);
        else
        {
            Quad(mesh, new Rect(x - 2 * unit, y - 1.5f * unit, 4 * unit, 3 * unit), WorkstationPalette.Ink);
            if (state == MarkerState.Next)
            {
                Quad(mesh, new Rect(x - .5f * unit, y - .5f * unit, unit, unit), tint);
                if (glintFrame >= 0)
                    Quad(mesh, new Rect(x + (glintFrame - 2.5f) * unit, y + 1.5f * unit, unit, unit), Color.white);
            }
        }
    }

    private static Color32 MarkerColor(MarkerState state) => state switch
    {
        MarkerState.Claimed => WorkstationPalette.Cream,
        MarkerState.Next => WorkstationPalette.Amber,
        _ => UpcomingToken
    };

    private static float TrackLength(Rect r) => r.width - 8;
    private float DepthX(Rect r, float depth) => r.xMin + 4 + TrackLength(r) * Mathf.InverseLerp(startDepth, endDepth, depth);

    private static TMP_Text NewLabel(RectTransform parent, string name, TMP_Text style)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(parent, false);
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = Vector2.one * .5f;
        text.font = style.font;
        text.fontSharedMaterial = style.fontSharedMaterial;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 8;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private static void Pin(RectTransform rect, Vector2 minimum, Vector2 maximum)
    {
        rect.anchorMin = minimum;
        rect.anchorMax = maximum;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void Quad(VertexHelper mesh, Rect r, Color tint)
    {
        int start = mesh.currentVertCount;
        Color32 c = tint * color;
        mesh.AddVert(new Vector2(r.xMin, r.yMin), c, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMin, r.yMax), c, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMax), c, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMin), c, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start + 2, start + 3, start);
    }
}
