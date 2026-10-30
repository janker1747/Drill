using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Edits the existing menu in place; preserves sprites, listeners and gameplay bindings.</summary>
public static class MenuLayoutSetup
{
    [MenuItem("Tools/Drill/Polish Menu Layout")]
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before saving menu changes.");
        var ui = Object.FindFirstObjectByType<UIPlayer>(FindObjectsInactive.Include);
        var view = Object.FindFirstObjectByType<HubView>(FindObjectsInactive.Include);
        if (ui == null || view == null) throw new InvalidOperationException("Open the existing DrillGame scene.");
        Directory.CreateDirectory("Tests/MenuLayout/Before");
        string backup = "Tests/MenuLayout/Before/DrillGame-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity";
        EditorSceneManager.SaveScene(ui.gameObject.scene, backup, true);
        Undo.RegisterFullObjectHierarchyUndo(ui.gameObject, "Polish menu layout");
        Full((RectTransform)ui.transform, 0, 0);
        ui.GetComponent<Canvas>().pixelPerfect = true;
        var scaler = ui.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        // Existing HUD coordinates use this reference; each menu fits its own safe area uniformly.
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .5f;
        StyleHub(view, Object.FindFirstObjectByType<RockEconomy>().Catalog);
        foreach (string name in new[] { "Rock Economy Controls", "Rock Economy Controls/Rock Shop", "MetaProgressionMenu" })
        {
            var rect = ui.transform.Find(name) as RectTransform;
            if (rect != null) Full(rect, 0, 0);
        }
        Canvas.ForceUpdateCanvases();
        view.Layout();
        foreach (var layout in ui.GetComponentsInChildren<ShopWindowLayout>(true)) layout.Refresh();
        foreach (var layout in ui.GetComponentsInChildren<MetaUpgradeWindowLayout>(true)) layout.Refresh();
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(ui.gameObject.scene);
    }

    public static void StyleHub(HubView view, RockCatalog catalog)
    {
        var root = (RectTransform)view.transform;
        Full(root, 0, 0);
        var design = root.Find("Preparation layout");
        if (design == null) return;
        FillText(design.Find("Header/Title"), 10, 3, 16, 12);
        var coin = design.Find("Wallet/Coin") as RectTransform;
        MenuViewport.Pin(coin, new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(18, 0), new Vector2(20, 20));
        var value = design.Find("Wallet/Value").GetComponent<TMP_Text>();
        Full(value.rectTransform, 0, 3);
        value.rectTransform.offsetMin = new Vector2(32, 3); value.rectTransform.offsetMax = new Vector2(-8, -3);
        Font(value, 15, 9); value.alignment = TextAlignmentOptions.MidlineRight;
        foreach (var name in new[] { "Shop", "Workshop", "Begin descent" })
        {
            var button = design.Find(name).GetComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(.94f, .97f, 1);
            colors.selectedColor = new Color(1, .92f, .76f);
            colors.pressedColor = new Color(.70f, .78f, .88f);
            colors.disabledColor = new Color(.48f, .51f, .56f);
            colors.fadeDuration = .08f; button.colors = colors;
            FillText(button.transform.Find("Label"), 12, 6, name == "Begin descent" ? 18 : 16, 12);
        }
        var serialized = new SerializedObject(view);
        var slots = serialized.FindProperty("slots");
        int[] required = { 1, 2, 3, 9 };
        for (int i = 0; i < slots.arraySize; i++)
        {
            var slot = slots.GetArrayElementAtIndex(i);
            var rect = slot.FindPropertyRelative("rect").objectReferenceValue as RectTransform;
            var icon = slot.FindPropertyRelative("icon").objectReferenceValue as Image;
            var empty = slot.FindPropertyRelative("empty").objectReferenceValue as TMP_Text;
            var frame = rect.GetComponent<Image>();
            if (frame.sprite != null && frame.sprite.border == Vector4.zero) { frame.type = Image.Type.Simple; frame.preserveAspect = true; }
            else { frame.type = Image.Type.Sliced; frame.preserveAspect = false; }
            Inset(rect, "Slot backing", 8, new Color32(23, 31, 42, 255));
            icon.type = Image.Type.Simple; icon.preserveAspect = true;
            Full(empty.rectTransform, 6, 6); Font(empty, 24, 24);
            empty.color = new Color32(155, 172, 196, 255);
            if (!Application.isPlaying)
            {
                var type = i < required.Length ? catalog.Find(required[i]) : null;
                icon.sprite = type != null && type.RockSprites.Length > 0 ? type.RockSprites[0] : null;
                icon.enabled = icon.sprite != null; empty.gameObject.SetActive(type == null);
            }
        }
        var stats = design.Find("Last run") as RectTransform;
        Inset(stats, "Statistics backing", 7, new Color32(25, 34, 46, 255));
        Label(stats, "Title", new Vector2(.04f, .77f), new Vector2(.64f, .98f), 12, 9);
        Label(stats, "Record", new Vector2(.64f, .77f), new Vector2(.96f, .98f), 10, 8);
        Label(stats, "Depth", new Vector2(.04f, .25f), new Vector2(.48f, .74f), 13, 11);
        Label(stats, "Earned", new Vector2(.52f, .25f), new Vector2(.96f, .74f), 13, 11);
        Label(stats, "Best", new Vector2(.04f, .03f), new Vector2(.96f, .24f), 10, 8);
        var portrait = root.Find("Pilot contact image").GetComponent<Image>();
        portrait.preserveAspect = true; portrait.type = Image.Type.Simple;
        FillText(root.Find("Pilot contact badge/Caption"), 5, 2, 14, 9);
        EditorUtility.SetDirty(view);
    }

    private static void Inset(RectTransform parent, string name, float padding, Color color)
    {
        var rect = parent.Find(name) as RectTransform;
        if (rect == null) { rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); rect.SetParent(parent, false); }
        Full(rect, padding, padding); rect.SetAsFirstSibling();
        var image = rect.GetComponent<Image>(); image.color = color; image.raycastTarget = false;
    }
    private static void Full(RectTransform rect, float x, float y)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f);
        rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
        rect.offsetMin = new Vector2(x, y); rect.offsetMax = new Vector2(-x, -y);
    }
    private static void Font(TMP_Text text, float size, float minimum)
    {
        text.fontSize = text.fontSizeMax = size; text.fontSizeMin = minimum;
        text.enableAutoSizing = minimum < size;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }
    private static void FillText(Transform target, float x, float y, float size, float minimum)
    { if (target == null) return; var text = target.GetComponent<TMP_Text>(); Full(text.rectTransform, x, y); Font(text, size, minimum); }
    private static void Label(RectTransform parent, string name, Vector2 min, Vector2 max, float size, float minimum)
    {
        var text = parent.Find(name).GetComponent<TMP_Text>(); var rect = text.rectTransform;
        rect.anchorMin = min; rect.anchorMax = max; rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one;
        Font(text, size, minimum);
    }
}
