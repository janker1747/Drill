using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class RunUISetup
{
    private const string RequestPath = "Temp/RunUISetup.request";
    private const string FullHeartPath = "Assets/Art/UI/Hud/HeartFull.png";
    private const string EmptyHeartPath = "Assets/Art/UI/Hud/HeartEmpty.png";
    private static readonly Color Ink = new(0.10f, 0.065f, 0.045f, 1f);
    private static readonly Color Light = new(1f, 0.93f, 0.80f, 1f);
    private static readonly Color Accent = new(1f, 0.55f, 0.15f, 1f);

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.delayCall += ApplyRequest;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += ApplyRequest;
        };
    }

    private static void ApplyRequest()
    {
        if (!File.Exists(RequestPath) || !CanConfigure()) return;
        Configure();
        File.Delete(RequestPath);
    }

    [MenuItem("Tools/Drill/Configure Run UI", true)]
    private static bool CanConfigure() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        SceneManager.GetActiveScene().path == "Assets/Scenes/DrillGame.unity";

    [MenuItem("Tools/Drill/Configure Run UI")]
    public static void Configure()
    {
        if (!CanConfigure()) return;
        var player = Object.FindFirstObjectByType<PlayerSystem>();
        var ui = Object.FindFirstObjectByType<UIPlayer>();
        if (player == null || ui == null) throw new System.InvalidOperationException("Player and Player UI are required.");
        Directory.CreateDirectory("Assets/Art/UI/Hud");
        CreateHeart(FullHeartPath, false);
        CreateHeart(EmptyHeartPath, true);
        Sprite full = AssetDatabase.LoadAssetAtPath<Sprite>(FullHeartPath);
        Sprite empty = AssetDatabase.LoadAssetAtPath<Sprite>(EmptyHeartPath);
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        Undo.RegisterFullObjectHierarchyUndo(ui.gameObject, "Configure health and game over UI");
        ui.transform.localScale = Vector3.one;

        RectTransform hud = Rect("Run HUD", ui.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        TMP_Text depth = Text("Depth", hud, font, "Глубина: 0 м", 42, Light);
        Place(depth.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(440f, 82f));
        depth.alignment = TextAlignmentOptions.Center;
        RectTransform health = Rect("Health", hud, Vector2.one, Vector2.one, new Vector2(-34f, -36f), new Vector2(190f, 84f));
        health.pivot = Vector2.one;
        var icons = new Image[PlayerSystem.MaxHealthValue];
        for (int i = 0; i < icons.Length; i++)
        {
            var icon = Image("Heart " + (i + 1), health, Color.white);
            Place(icon.rectTransform, Vector2.one, Vector2.one, new Vector2(-i * 84f - 40f, -40f), new Vector2(76f, 76f));
            icon.sprite = full;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icons[i] = icon;
        }

        var shade = Image("Game Over", ui.transform, new Color(0.02f, 0.012f, 0.008f, 0.87f));
        Place(shade.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        shade.raycastTarget = true;
        var card = Image("Card", shade.transform, Ink);
        Place(card.rectTransform, new Vector2(0.1f, 0.5f), new Vector2(0.9f, 0.5f), Vector2.zero, new Vector2(0f, 660f));
        var edge = Image("Accent", card.transform, Accent);
        Place(edge.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), new Vector2(0f, 8f));
        edge.raycastTarget = false;
        var title = Text("Title", card.transform, font, "ЗАБЕГ ОКОНЧЕН", 54, Light);
        Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -76f), new Vector2(-64f, 84f));
        title.alignment = TextAlignmentOptions.Center;
        TMP_Text depthValue = Metric(card.transform, font, "Depth", "Глубина", "0 м", -202f);
        TMP_Text blocksValue = Metric(card.transform, font, "Blocks", "Разрушено блоков", "0", -298f);
        TMP_Text levelValue = Metric(card.transform, font, "Level", "Уровень", "1", -394f);
        var buttonImage = Image("Restart", card.transform, Accent);
        Place(buttonImage.rectTransform, new Vector2(0.12f, 0f), new Vector2(0.88f, 0f), new Vector2(0f, 104f), new Vector2(0f, 104f));
        var button = buttonImage.GetComponent<Button>();
        if (button == null) button = buttonImage.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.86f, 0.62f);
        colors.pressedColor = new Color(0.70f, 0.62f, 0.48f);
        button.colors = colors;
        var label = Text("Label", button.transform, font, "RESTART", 44, Ink);
        Place(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;

        var serialized = new SerializedObject(ui);
        serialized.FindProperty("playerSystem").objectReferenceValue = player;
        serialized.FindProperty("healthIcons").arraySize = icons.Length;
        for (int i = 0; i < icons.Length; i++) serialized.FindProperty("healthIcons").GetArrayElementAtIndex(i).objectReferenceValue = icons[i];
        serialized.FindProperty("fullHeart").objectReferenceValue = full;
        serialized.FindProperty("emptyHeart").objectReferenceValue = empty;
        serialized.FindProperty("depthText").objectReferenceValue = depth;
        serialized.FindProperty("gameOverRoot").objectReferenceValue = shade.gameObject;
        serialized.FindProperty("finalDepthText").objectReferenceValue = depthValue;
        serialized.FindProperty("finalBlocksText").objectReferenceValue = blocksValue;
        serialized.FindProperty("finalLevelText").objectReferenceValue = levelValue;
        serialized.FindProperty("restartButton").objectReferenceValue = button;
        serialized.ApplyModifiedProperties();
        var playerSerialized = new SerializedObject(player);
        playerSerialized.FindProperty("rockSpawner").objectReferenceValue = Object.FindFirstObjectByType<RockGridSpawner>();
        playerSerialized.ApplyModifiedProperties();
        if (Object.FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        ui.RefreshDisplay();
        Canvas.ForceUpdateCanvases();
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(ui.gameObject.scene);
        File.WriteAllText("Temp/RunUISetup.result", "Health, depth and game over UI configured; scene saved.");
    }

    private static TMP_Text Metric(Transform parent, TMP_FontAsset font, string name, string label, string value, float y)
    {
        RectTransform row = Rect(name + " Row", parent, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, y), new Vector2(-88f, 74f));
        var text = Text("Label", row, font, label, 36, Light);
        Place(text.rectTransform, Vector2.zero, new Vector2(0.72f, 1f), Vector2.zero, Vector2.zero);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        var number = Text("Value", row, font, value, 46, Accent);
        Place(number.rectTransform, new Vector2(0.73f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
        number.alignment = TextAlignmentOptions.MidlineRight;
        return number;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 position, Vector2 size)
    {
        Transform existing = parent.Find(name);
        var rect = existing != null ? existing.GetComponent<RectTransform>() :
            new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = 5;
        Place(rect, min, max, position, size);
        return rect;
    }

    private static void Place(RectTransform rect, Vector2 min, Vector2 max, Vector2 position, Vector2 size)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    private static Image Image(string name, Transform parent, Color color)
    {
        var rect = Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var image = rect.GetComponent<Image>();
        if (image == null) image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, string value, int size, Color color)
    {
        var rect = Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var text = rect.GetComponent<TextMeshProUGUI>();
        if (text == null) text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.65f;
        text.fontSizeMax = size;
        return text;
    }

    private static void CreateHeart(string path, bool empty)
    {
        string[] mask = { "................", "..XXXX....XXXX..", ".XXXXXX..XXXXXX.", "XXXXXXXXXXXXXXXX",
            "XXXXXXXXXXXXXXXX", "XXXXXXXXXXXXXXXX", ".XXXXXXXXXXXXXX.", ".XXXXXXXXXXXXXX.",
            "..XXXXXXXXXXXX..", "...XXXXXXXXXX...", "....XXXXXXXX....", ".....XXXXXX.....",
            "......XXXX......", ".......XX.......", "................", "................" };
        var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        bool Filled(int x, int y) => x >= 0 && x < 16 && y >= 0 && y < 16 && mask[y][x] == 'X';
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < 64; x++)
        {
            int px = x / 4, py = 15 - y / 4;
            Color color = Color.clear;
            if (Filled(px, py))
            {
                bool border = !Filled(px - 1, py) || !Filled(px + 1, py) || !Filled(px, py - 1) || !Filled(px, py + 1);
                color = empty ? (border ? new Color(0.55f, 0.42f, 0.32f, 1f) : new Color(0.20f, 0.14f, 0.10f, 0.8f)) :
                    border ? new Color(0.23f, 0.08f, 0.06f) : new Color(0.96f, 0.26f, 0.31f);
                if (!empty && !border && px < 5 && py < 5) color = new Color(1f, 0.72f, 0.63f);
            }
            texture.SetPixel(x, y, color);
        }
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
    }
}
