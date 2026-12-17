using UnityEngine;

/// <summary>Converts screen insets to Canvas units, without changing the gameplay Canvas scale.</summary>
public static class MenuViewport
{
    public static Rect SafeRect(RectTransform host)
    {
        var canvas=host.GetComponentInParent<Canvas>();
        if(canvas==null)return ToLocal(host.rect,Screen.safeArea,new Vector2(Screen.width,Screen.height));
        var root=canvas.rootCanvas;var rootRect=(RectTransform)root.transform;
        // Device Simulator and the native Editor screen can report different sizes.
        // Normalize the simulated safe area against the Canvas's actual viewport.
        Rect pixels=root.pixelRect,safe=Screen.safeArea;
        if(pixels.width<1||pixels.height<1)return host.rect;
        safe.position-=pixels.position;
        Rect local=ToLocal(rootRect.rect,safe,pixels.size);
        var min=host.InverseTransformPoint(rootRect.TransformPoint(local.min));
        var max=host.InverseTransformPoint(rootRect.TransformPoint(local.max));
        return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
    }

    public static Rect ToLocal(Rect host, Rect safePixels, Vector2 screenPixels)
    {
        float width = Mathf.Max(1, screenPixels.x), height = Mathf.Max(1, screenPixels.y);
        float left = Mathf.Clamp01(safePixels.xMin / width), right = Mathf.Clamp01(safePixels.xMax / width);
        float bottom = Mathf.Clamp01(safePixels.yMin / height), top = Mathf.Clamp01(safePixels.yMax / height);
        return Rect.MinMaxRect(host.xMin + host.width * left, host.yMin + host.height * bottom,
            host.xMin + host.width * Mathf.Max(left, right), host.yMin + host.height * Mathf.Max(bottom, top));
    }

    public static void Pin(RectTransform target, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        if (target == null) return;
        target.anchorMin = target.anchorMax = anchor;
        target.pivot = pivot;
        target.localScale = Vector3.one;
        target.localRotation = Quaternion.identity;
        target.sizeDelta = size;
        target.anchoredPosition = position;
    }

    public static void Fit(RectTransform design, Rect area, Vector2 dimensions)
    {
        Pin(design, new Vector2(.5f, .5f), new Vector2(.5f, .5f), area.center, dimensions);
        float scale = Mathf.Max(.001f, Mathf.Min(area.width / dimensions.x, area.height / dimensions.y));
        design.localScale = Vector3.one * scale;
    }

    public static Rect Inset(Rect area, float padding)
    {
        padding = Mathf.Min(padding, Mathf.Min(area.width, area.height) * .1f);
        return new Rect(area.x + padding, area.y + padding,
            Mathf.Max(1, area.width - padding * 2), Mathf.Max(1, area.height - padding * 2));
    }
}
