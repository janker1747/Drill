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
    private (RectTransform rect, Vector2 min, Vector2 max, Vector2 pivot, Vector2 size, Vector2 position)[] portraitControls;
    private bool wideControls;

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
        contact?.Apply(Vector2.one, topRight, factor);
        float menuHeight = referenceMenuTop * factor;
        if (portrait?.target != null && contact?.target != null)
        {
            float top = root.InverseTransformPoint(contact.target.TransformPoint(contact.target.rect.min)).y - 8;
            float bottomEdge = safe.yMin + menuHeight + 10;
            float width = Mathf.Min(safe.width * .30f, portrait.size.x * portrait.scale.x * factor);
            MenuViewport.Pin(portrait.target, Vector2.one, Vector2.one,
                new Vector2(topRight.x - 8, top - root.rect.yMax), new Vector2(width, Mathf.Max(1, top - bottomEdge)));
            portrait.target.localScale = Vector3.one;
        }
        LayoutControls(root, safe, menuHeight);
        if (gridCover != null)
        {
            // A wide window can have side space around the compact monitor; keep rocks hidden there too.
            gridCover.anchorMin = Vector2.zero; gridCover.anchorMax = new Vector2(1, 0);
            gridCover.pivot = new Vector2(.5f, 0); gridCover.localScale = Vector3.one;
            gridCover.anchoredPosition = Vector2.zero;
            gridCover.sizeDelta = new Vector2(0, bottom.y + menuHeight);
        }
    }

    private void LayoutControls(RectTransform root, Rect safe, float menuHeight)
    {
        if (content?.target == null) return;
        var layout = content.target;
        bool wide = safe.width > safe.height * 1.15f;
        if (wide && portraitControls == null)
        {
            portraitControls = new (RectTransform, Vector2, Vector2, Vector2, Vector2, Vector2)[layout.childCount];
            for (int i = 0; i < layout.childCount; i++)
            {
                var rect = (RectTransform)layout.GetChild(i);
                portraitControls[i] = (rect, rect.anchorMin, rect.anchorMax, rect.pivot, rect.sizeDelta, rect.anchoredPosition);
            }
        }
        if (!wide)
        {
            if (wideControls)
                foreach (var item in portraitControls)
                {
                    item.rect.anchorMin = item.min;
                    item.rect.anchorMax = item.max;
                    item.rect.pivot = item.pivot;
                    item.rect.sizeDelta = item.size;
                    item.rect.anchoredPosition = item.position;
                }
            wideControls = false;
            return;
        }
        wideControls = true;
        const float width = 988, height = 284;
        MenuViewport.Pin(layout, new Vector2(.5f, 0), new Vector2(.5f, .5f),
            new Vector2(safe.center.x - root.rect.center.x, safe.yMin - root.rect.yMin + menuHeight * .5f),
            new Vector2(width, height));
        layout.localScale = Vector3.one * Mathf.Min(safe.width * .86f / width, menuHeight * .93f / height);
        Place("Header", -326, 115, 245, 28);
        Place("Wallet", -88, 115, 103, 28);
        Place("Shop", -359, 65, 200, 54);
        Place("Workshop", -123, 65, 200, 54);
        Place("Rocks title", -241, 19, 270, 28);
        Place("Grid", -241, -34, 440, 81);
        Place("Begin descent", -241, -110, 436, 56);
        Place("Last run", 241, 0, 452, 168);

        void Place(string name, float x, float y, float w, float h)
        {
            var rect = layout.Find(name) as RectTransform;
            if (rect != null)
                MenuViewport.Pin(rect, Vector2.one * .5f, Vector2.one * .5f, new Vector2(x, y), new Vector2(w, h));
        }
    }
}
