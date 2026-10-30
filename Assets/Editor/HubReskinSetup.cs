using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Applies the approved scanner skin in place; outer authored layout is never rebuilt.</summary>
public static class HubReskinSetup
{
    private static readonly Color Pale = new Color32(223, 243, 251, 255), Gold = new Color32(255, 194, 55, 255);
    private static TMP_FontAsset font;
    private sealed class FrozenRect
    {
        public RectTransform target;
        public Vector2 size, position, min, max, pivot;
        public Vector3 scale;
        public FrozenRect(RectTransform r)
        { target = r; size = r.sizeDelta; position = r.anchoredPosition; min = r.anchorMin; max = r.anchorMax; pivot = r.pivot; scale = r.localScale; }
        public bool Matches() => Vector2.Distance(size, target.sizeDelta) < .01f && Vector2.Distance(position, target.anchoredPosition) < .01f &&
            min == target.anchorMin && max == target.anchorMax && pivot == target.pivot && scale == target.localScale;
    }

    [MenuItem("Tools/Drill/Apply Scanner Hub Skin")]
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        var view = Object.FindFirstObjectByType<HubView>(FindObjectsInactive.Include);
        if (view == null || view.GetComponent<HubSceneLayout>()?.IsConfigured != true)
            throw new InvalidOperationException("The authored hub layout must be configured first.");
        Directory.CreateDirectory("Tests/HubReskin/Before");
        if (!File.Exists("Tests/HubReskin/Before/DrillGame-before-reskin.unity"))
            EditorSceneManager.SaveScene(view.gameObject.scene, "Tests/HubReskin/Before/DrillGame-before-reskin.unity", true);
        if (!File.Exists("Tests/HubReskin/Before/reference.json"))
            File.Copy("Tests/HubAuthoredLayout/reference.json", "Tests/HubReskin/Before/reference.json");
        Undo.RegisterFullObjectHierarchyUndo(view.gameObject, "Apply scanner hub skin");
        Canvas.ForceUpdateCanvases();
        var data = new SerializedObject(view);
        RectTransform RectField(string name) => (RectTransform)data.FindProperty(name).objectReferenceValue;
        TMP_Text TextField(string name) => (TMP_Text)data.FindProperty(name).objectReferenceValue;
        var fields = new[] { "shade", "design", "header", "walletRect", "shopRect", "upgradeRect", "rocksTitle", "statsRect", "startRect", "pilotRect", "badge" };
        var frozen = fields.Select(RectField).Where(r => r != null).Select(r => new FrozenRect(r)).ToList();
        var slots = data.FindProperty("slots");
        for (int i = 0; i < slots.arraySize; i++)
        {
            var r = (RectTransform)slots.GetArrayElementAtIndex(i).FindPropertyRelative("rect").objectReferenceValue;
            frozen.Add(new FrozenRect(r));
        }
        frozen.Add(new FrozenRect((RectTransform)((RectTransform)slots.GetArrayElementAtIndex(0).FindPropertyRelative("rect").objectReferenceValue).parent));
        font = DrillUiFont.Load();
        foreach (var label in view.GetComponentsInChildren<TMP_Text>(true))
        { label.font = font; label.fontSharedMaterial = font.material; label.raycastTarget = false; }
        foreach (var name in new[] { "header", "walletRect", "shopRect", "upgradeRect", "badge" })
        {
            var r = RectField(name); if (r == null) continue;
            Skin(r, HubPanelGraphic.PanelStyle.Panel);
            foreach (var label in r.GetComponentsInChildren<TMP_Text>(true)) label.color = Pale;
        }
        Skin(RectField("startRect"), HubPanelGraphic.PanelStyle.Primary);
        foreach (var label in RectField("startRect").GetComponentsInChildren<TMP_Text>(true)) label.color = Pale;
        TextField("wallet").color = Gold;
        for (int i = 0; i < slots.arraySize; i++)
        {
            var r = (RectTransform)slots.GetArrayElementAtIndex(i).FindPropertyRelative("rect").objectReferenceValue;
            Skin(r, HubPanelGraphic.PanelStyle.Brackets);
        }
        var stats = RectField("statsRect"); Skin(stats, HubPanelGraphic.PanelStyle.Panel);
        var oldBacking = stats.Find("Statistics backing")?.GetComponent<Image>();
        if (oldBacking != null) oldBacking.enabled = false;
        var depth = TextField("lastDepth"); var coins = TextField("lastCoins");
        var title = TextField("statsTitle"); var best = TextField("bestDepth"); var record = TextField("record");
        var left = Child(stats, "Depth readout"); Anchors(left, .035f, .28f, .485f, .78f);
        var right = Child(stats, "Earnings readout"); Anchors(right, .515f, .28f, .965f, .78f);
        Skin(left, HubPanelGraphic.PanelStyle.Inset); Skin(right, HubPanelGraphic.PanelStyle.Inset);
        depth.transform.SetParent(left, false); coins.transform.SetParent(right, false);
        Anchors(depth.rectTransform, .25f, .04f, .96f, .61f);
        Anchors(coins.rectTransform, .25f, .04f, .96f, .61f);
        Typography(depth, 21, 13, Pale, TextAlignmentOptions.Left);
        Typography(coins, 21, 13, Gold, TextAlignmentOptions.Left);
        var depthCaption = Label(left, "Metric label", "ГЛУБИНА", 9, Pale);
        var coinsCaption = Label(right, "Metric label", "ЗАРАБОТАНО", 9, Pale);
        Anchors(depthCaption.rectTransform, .25f, .60f, .96f, .94f);
        Anchors(coinsCaption.rectTransform, .25f, .60f, .96f, .94f);
        var drill = Object.FindFirstObjectByType<PlayerSystem>(FindObjectsInactive.Include)
            .GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Drill").sprite;
        var drillIcon = Icon(left, "Drill icon", drill);
        MenuViewport.Pin(drillIcon.rectTransform, new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(24, -8), Vector2.one * 22);
        // Keep the atlas drill tip, with a few flat UI bands forming a readable full drill at small sizes.
        Metal(left, "Drill stem", new Vector2(24, 14), new Vector2(6, 7));
        Metal(left, "Drill band 0", new Vector2(24, 10), new Vector2(14, 3));
        Metal(left, "Drill band 1", new Vector2(24, 6), new Vector2(20, 3));
        Metal(left, "Drill band 2", new Vector2(24, 2), new Vector2(24, 3));
        var coin = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Economy/Coin.png");
        var pile = Child(right, "Coin pile");
        MenuViewport.Pin(pile, new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(24, 0), new Vector2(38, 34));
        var places = new[] { new Vector2(-9, -6), new Vector2(7, -6), new Vector2(0, 8) };
        for (int i = 0; i < places.Length; i++)
            MenuViewport.Pin(Icon(pile, "Coin " + i, coin).rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), places[i], Vector2.one * 19);
        Anchors(title.rectTransform, .035f, .80f, .64f, .99f);
        Typography(title, 10, 7, Pale, TextAlignmentOptions.Left);
        var badge = Child(stats, "Record badge"); Anchors(badge, .65f, .81f, .965f, .99f);
        Skin(badge, HubPanelGraphic.PanelStyle.Badge);
        record.transform.SetParent(badge, false); Anchors(record.rectTransform, .03f, .06f, .97f, .94f);
        Typography(record, 8.5f, 6, Gold, TextAlignmentOptions.Center);
        Anchors(best.rectTransform, .08f, .145f, .92f, .275f);
        Typography(best, 8.5f, 7, Pale, TextAlignmentOptions.Center);
        var rulerRect = Child(stats, "Depth ruler"); Anchors(rulerRect, .08f, .055f, .92f, .135f);
        if (rulerRect.GetComponent<CanvasRenderer>() == null) rulerRect.gameObject.AddComponent<CanvasRenderer>();
        var ruler = rulerRect.GetComponent<HubDepthRuler>(); if (ruler == null) ruler = rulerRect.gameObject.AddComponent<HubDepthRuler>();
        ruler.color = Color.white; ruler.raycastTarget = false;
        data.FindProperty("telemetryLayout").boolValue = true;
        data.FindProperty("depthRuler").objectReferenceValue = ruler;
        data.FindProperty("recordBadge").objectReferenceValue = badge.gameObject;
        data.ApplyModifiedPropertiesWithoutUndo();
        badge.gameObject.SetActive(!string.IsNullOrEmpty(record.text));
        Canvas.ForceUpdateCanvases();
        if (frozen.Any(r => !r.Matches()))
            throw new InvalidOperationException("Outer layout changed: " + string.Join(", ", frozen.Where(r => !r.Matches()).Select(r => r.target.name)));
        // Intentional changes are confined to the inside of the existing statistics rectangle.
        HubSceneLayoutPreview.CaptureReference(view);
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        EditorSceneManager.SaveScene(view.gameObject.scene);
        File.WriteAllText("Tests/HubReskin/Setup-results.txt", "PASS " + frozen.Count + " authored outer rectangles and grid cells preserved.\nPASS in-place scanner skin saved.\n");
    }

    private static HubPanelGraphic Skin(RectTransform rect, HubPanelGraphic.PanelStyle style)
    {
        var old = rect.GetComponent<Image>(); if (old != null) Undo.DestroyObjectImmediate(old);
        if (rect.GetComponent<CanvasRenderer>() == null) rect.gameObject.AddComponent<CanvasRenderer>();
        var panel = rect.GetComponent<HubPanelGraphic>();
        if (panel == null) panel = rect.gameObject.AddComponent<HubPanelGraphic>();
        panel.Style = style; panel.color = Color.white;
        var button = rect.GetComponent<Button>(); panel.raycastTarget = button != null;
        if (button != null)
        {
            button.targetGraphic = panel; button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = new Color(.88f, .93f, 1);
            colors.highlightedColor = Color.white; colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.65f, .77f, .9f);
            colors.disabledColor = new Color(.35f, .4f, .46f);
            colors.colorMultiplier = 1; colors.fadeDuration = .06f; button.colors = colors;
        }
        return panel;
    }
    private static RectTransform Child(Transform parent, string name)
    {
        var rect = parent.Find(name) as RectTransform;
        if (rect == null) { rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false); }
        return rect;
    }
    private static void Anchors(RectTransform rect, float x0, float y0, float x1, float y1)
    {
        rect.anchorMin = new Vector2(x0, y0); rect.anchorMax = new Vector2(x1, y1); rect.pivot = new Vector2(.5f, .5f);
        rect.localScale = Vector3.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
    private static Image Icon(Transform parent, string name, Sprite sprite)
    {
        var rect = Child(parent, name); var image = rect.GetComponent<Image>();
        if (image == null) image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite; image.color = Color.white; image.preserveAspect = true; image.raycastTarget = false;
        return image;
    }
    private static TMP_Text Label(Transform parent, string name, string text, float size, Color color)
    {
        var rect = Child(parent, name); var label = rect.GetComponent<TextMeshProUGUI>();
        if (label == null) label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text; Typography(label, size, size - 2, color, TextAlignmentOptions.Left); return label;
    }
    private static void Metal(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var plate = Icon(parent, name, null); plate.color = new Color32(87, 108, 133, 255); plate.preserveAspect = false;
        MenuViewport.Pin(plate.rectTransform, new Vector2(0, .5f), new Vector2(.5f, .5f), position, size);
        var light = Icon(plate.transform, "Edge", null); light.color = new Color32(182, 201, 217, 255); light.preserveAspect = false;
        MenuViewport.Pin(light.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(size.x - 2, 1));
    }
    private static void Typography(TMP_Text label, float size, float minimum, Color color, TextAlignmentOptions alignment)
    {
        label.font = font; label.fontSharedMaterial = font.material; label.fontSize = label.fontSizeMax = size;
        label.fontSizeMin = minimum; label.enableAutoSizing = true; label.color = color;
        label.alignment = alignment; label.raycastTarget = false; label.margin = Vector4.zero;
        label.textWrappingMode = TextWrappingModes.NoWrap;
    }
}
