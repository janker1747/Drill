using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class WorkstationPalette
{
    public static readonly Color32 Ink = new(29, 26, 32, 255);
    public static readonly Color32 Face = new(48, 42, 53, 255);
    public static readonly Color32 Well = new(38, 33, 42, 255);
    public static readonly Color32 Rim = new(117, 119, 88, 255);
    public static readonly Color32 Olive = new(177, 174, 133, 255);
    public static readonly Color32 Orange = new(224, 126, 38, 255);
    public static readonly Color32 Amber = new(255, 195, 98, 255);
    public static readonly Color32 Selected = new(105, 58, 33, 255);
    public static readonly Color32 Cream = new(241, 231, 201, 255);
    public static readonly Color32 Scrim = new(29, 26, 32, 205);

    public static void ApplyText(Transform root)
    {
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            text.color = Cream;
    }

    public static void ApplyHubPanels(Transform root)
    {
        foreach (var panel in root.GetComponentsInChildren<HubPanelGraphic>(true))
            panel.WorkstationTheme = true;
    }

    public static void ApplyMonitor(Transform monitor)
    {
        if (monitor == null) return;
        var screen = monitor.Find("Screen");
        var bezel = monitor.Find("Bezel");
        if (bezel != null && bezel.TryGetComponent<Image>(out var bezelImage))
            bezelImage.enabled = false;
        if (screen != null && screen.TryGetComponent<Image>(out var screenImage))
        {
            screenImage.enabled = false;
            var surface = new GameObject("Workshop monitor frame", typeof(RectTransform), typeof(CrusherPixelPanel));
            var rect = (RectTransform)surface.transform;
            rect.SetParent(monitor, false);
            rect.SetSiblingIndex(screen.GetSiblingIndex());
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var frame = surface.GetComponent<CrusherPixelPanel>();
            frame.Style = CrusherPixelPanel.PanelStyle.Frame;
            frame.raycastTarget = false;
        }
        ApplyText(monitor);
        foreach (var panel in monitor.GetComponentsInChildren<CrusherPixelPanel>(true))
        {
            panel.WorkshopTheme = true;
            if (panel.TryGetComponent<Selectable>(out var selectable) && selectable.targetGraphic == panel)
            {
                if (!panel.TryGetComponent<WorkshopPanelFeedback>(out _))
                    panel.gameObject.AddComponent<WorkshopPanelFeedback>();
                if (panel.Style == CrusherPixelPanel.PanelStyle.Button)
                {
                    var label = panel.GetComponentInChildren<TMP_Text>(true);
                    if (label != null) label.color = Ink;
                }
            }
        }
    }
}
