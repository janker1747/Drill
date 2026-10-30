using System;
using UnityEngine;

/// <summary>Fits the scene-authored hub as one composition without rewriting its child layout.</summary>
[DisallowMultipleComponent]
public sealed class HubSceneLayout : MonoBehaviour
{
    [Serializable]
    private sealed class AuthoredRect
    {
        public RectTransform target;
        public Vector2 size, pivot, offset;
        public Vector3 scale;

        public static AuthoredRect Capture(RectTransform target, RectTransform root, Vector2 origin)
        {
            if (target == null) return null;
            return new AuthoredRect
            {
                target = target, size = target.rect.size, pivot = target.pivot,
                offset = (Vector2)root.InverseTransformPoint(target.position) - origin,
                scale = target.localScale
            };
        }

        public void Apply(Vector2 anchor, Vector2 origin, float factor)
        {
            if (target == null) return;
            target.anchorMin = target.anchorMax = anchor;
            target.pivot = pivot; target.sizeDelta = size;
            target.localScale = scale * factor;
            target.anchoredPosition = origin + offset * factor;
        }
    }

    [SerializeField] private Vector2 referenceCanvasSize;
    [SerializeField] private float referenceMenuTop;
    [SerializeField] private AuthoredRect panel, content, portrait, contact;
    [SerializeField] private RectTransform gridCover;

    public bool IsConfigured => referenceCanvasSize.x > 0 && referenceCanvasSize.y > 0 && panel?.target != null;
    public Vector2 ReferenceCanvasSize => referenceCanvasSize;
    public float MaximumHeightFraction => referenceMenuTop / Mathf.Max(1, referenceCanvasSize.y);
    public Vector2 ReferencePanelSize => panel != null ? Vector2.Scale(panel.size, (Vector2)panel.scale) : Vector2.zero;

    public void Capture(RectTransform panelRect, RectTransform contentRect, RectTransform portraitRect,
        RectTransform contactRect, RectTransform opaqueCover)
    {
        var root = (RectTransform)transform;
        referenceCanvasSize = root.rect.size;
        Vector2 bottom = new Vector2(root.rect.center.x, root.rect.yMin);
        panel = AuthoredRect.Capture(panelRect, root, bottom);
        content = AuthoredRect.Capture(contentRect, root, bottom);
        portrait = AuthoredRect.Capture(portraitRect, root, root.rect.max);
        contact = AuthoredRect.Capture(contactRect, root, root.rect.max);
        var corners = new Vector3[4]; panelRect.GetWorldCorners(corners);
        referenceMenuTop = root.InverseTransformPoint(corners[2]).y - root.rect.yMin;
        gridCover = opaqueCover;
    }

    public void Apply(Rect safe)
    {
        if (!IsConfigured) return;
        var root = (RectTransform)transform;
        // One factor preserves the authored aspect and caps menu height at its reference screen share.
        float factor = Mathf.Max(.001f, Mathf.Min(safe.width / referenceCanvasSize.x, safe.height / referenceCanvasSize.y));
        Vector2 bottom = new Vector2(safe.center.x - root.rect.center.x, safe.yMin - root.rect.yMin);
        panel.Apply(new Vector2(.5f, 0), bottom, factor);
        // The console surface fills tablet side space; controls keep their aspect.
        panel.target.sizeDelta=new Vector2(safe.width/Mathf.Max(.001f,panel.scale.x*factor),panel.size.y);
        content?.Apply(new Vector2(.5f, 0), bottom, factor);
        Vector2 topRight = safe.max - root.rect.max;
        portrait?.Apply(Vector2.one, topRight, factor);
        contact?.Apply(Vector2.one, topRight, factor);
        if (gridCover != null)
        {
            // A wide window can have side space around the compact monitor; keep rocks hidden there too.
            gridCover.anchorMin = Vector2.zero; gridCover.anchorMax = new Vector2(1, 0);
            gridCover.pivot = new Vector2(.5f, 0); gridCover.localScale = Vector3.one;
            gridCover.anchoredPosition = Vector2.zero;
            gridCover.sizeDelta = new Vector2(0, bottom.y + referenceMenuTop * factor);
        }
    }
}
