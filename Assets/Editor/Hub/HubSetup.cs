using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Builds only the owned hub objects; preserves the run, shop and workshop content.</summary>
public static class HubSetup
{
    private const string Art = "Assets/Art/Hub/";
    private const string Ui = "Assets/Art/Hub/UiAssets/";
    private const string Pack = "Assets/Art/UI/PixelUiPack/00.png";
    private static TMP_FontAsset font;
    private static Sprite plate, copper;
    private static readonly Color Light = new Color32(218, 225, 239, 255);
    private static readonly Color Gold = new Color32(255, 192, 62, 255);

    [MenuItem("Tools/Drill/Build Hub")]
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before building the hub.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/DrillGame.unity") scene = EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        Directory.CreateDirectory(Ui);
        font = DrillUiFont.Load();
        var player = Object.FindFirstObjectByType<PlayerSystem>();
        var movement = player.GetComponent<PlayerMovement>();
        var grid = Object.FindFirstObjectByType<RockGridSpawner>();
        var economy = Object.FindFirstObjectByType<RockEconomy>();
        var shop = Object.FindFirstObjectByType<RockShopView>(FindObjectsInactive.Include);
        var workshop = Object.FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);
        var canvas = Object.FindFirstObjectByType<UIPlayer>(FindObjectsInactive.Include);
        if (shop == null || workshop == null) throw new InvalidOperationException("The existing shop and workshop are required.");
        canvas.gameObject.SetActive(true);
        shop.gameObject.SetActive(true);
        workshop.gameObject.SetActive(true);
        var chaser = Object.FindFirstObjectByType<ChazerController>(FindObjectsInactive.Include);
        if (chaser != null) chaser.gameObject.SetActive(true);
        var packTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Pack);
        plate = Slice("Blue Plate", packTexture, new Rect(0, 53, 48, 22), new Vector4(5, 5, 5, 5));
        copper = Slice("Copper Button", packTexture, new Rect(128, 53, 48, 22), new Vector4(5, 5, 5, 5));
        var oldWorld = GameObject.Find("Hub World");
        if (oldWorld != null) Object.DestroyImmediate(oldWorld);
        var oldView = canvas.transform.Find("Hub Preparation");
        if (oldView != null) Object.DestroyImmediate(oldView.gameObject);
        var hub = player.GetComponent<HubController>();
        if (hub == null) hub = player.gameObject.AddComponent<HubController>();
        var serializedGrid = new SerializedObject(grid);
        serializedGrid.FindProperty("hubExitCells").intValue = 5;
        serializedGrid.ApplyModifiedPropertiesWithoutUndo();
        var world = BuildWorld(player, grid);
        var view = BuildView(canvas, player, movement, hub, economy, shop, workshop);
        Set(hub, "player", player); Set(hub, "movement", movement); Set(hub, "grid", grid);
        Set(hub, "shop", shop); Set(hub, "workshop", workshop); Set(hub, "view", view); Set(hub, "world", world);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Directory.CreateDirectory("Tests/Hub");
        File.WriteAllText("Tests/Hub/setup-result.txt", "SUCCESS: grid-aligned hub, native Pixel UI Pack 3 controls, pilot and free launch saved.");
    }

    private static HubWorld BuildWorld(PlayerSystem player, RockGridSpawner grid)
    {
        var root = new GameObject("Hub World");
        root.transform.position = player.transform.position;
        var world = root.AddComponent<HubWorld>();
        var model = new GameObject("Solid carrier"); model.transform.SetParent(root.transform, false);
        var material = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/DrillGame/SimpleRock.prefab").GetComponent<SpriteRenderer>().sharedMaterial;
        string framePath = Art + "HubCarrier-Pixel-v2.png";
        var frame = ImportSprite(framePath, 120f / grid.CellSize.x,
            new Vector2(797f / 1774f, 448.44f / 887f), FilterMode.Point, 2048);
        // The complete silhouette adds the rear and drill around the existing chamber.
        // Register the exit ramp to the grid; do not squeeze the wider canvas into the old width.
        float widthRatio = frame.bounds.size.x / (1774f * grid.CellSize.x / 120f);
        if (Mathf.Abs(widthRatio - 1) > .00001f)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(framePath);
            importer.spritePixelsPerUnit *= widthRatio; importer.SaveAndReimport();
            frame = AssetDatabase.LoadAssetAtPath<Sprite>(framePath);
        }
        var floor = CreateFloor(grid.CellSize.x);
        var deck = WorldSprite("Grid-aligned deck", model.transform, floor, material, -7);
        deck.drawMode = SpriteDrawMode.Tiled;
        deck.size = new Vector2(grid.CellSize.x * 9, grid.CellSize.y * 3.5f);
        deck.transform.localPosition = Vector3.up * (grid.CellSize.y * 1.25f);
        var carrier = WorldSprite("Carrier shell", model.transform, frame, material, -6);
        var left = WorldSprite("Left airlock", model.transform, floor, material, -4);
        var right = WorldSprite("Right airlock", model.transform, floor, material, -4);
        left.transform.localPosition = new Vector3(-grid.CellSize.x * .25f, -grid.CellSize.y, 0);
        right.transform.localPosition = new Vector3(grid.CellSize.x * .25f, -grid.CellSize.y, 0);
        left.transform.localScale = right.transform.localScale = new Vector3(.5f, .4f, 1);
        HubDepartureSetup.SaveAssembly(model);
        Set(world, "carrier", carrier.transform); Set(world, "leftGate", left.transform); Set(world, "rightGate", right.transform);
        Set(world, "background", Object.FindFirstObjectByType<BackgroundScroll>());
        return world;
    }

    private static HubView BuildView(UIPlayer canvas, PlayerSystem player, PlayerMovement movement, HubController hub,
        RockEconomy economy, RockShopView shop, MetaProgressionMenu workshop)
    {
        var root = Rect("Hub Preparation", canvas.transform, Vector2.zero, Vector2.zero);
        Stretch(root);
        root.SetAsFirstSibling();
        var hit = root.gameObject.AddComponent<Image>(); hit.color = Color.clear; hit.raycastTarget = true;
        root.gameObject.AddComponent<CanvasGroup>();
        var view = root.gameObject.AddComponent<HubView>();
        var shade = Rect("Opaque grid cover", root, Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero; shade.anchorMax = new Vector2(1, .62f); shade.offsetMin = shade.offsetMax = Vector2.zero;
        var cover = shade.gameObject.AddComponent<Image>(); cover.color = new Color32(13, 18, 28, 255); cover.raycastTarget = true;
        Set(view, "monitorFrame", HubMonitorSetup.Decorate(shade));
        var design = Rect("Preparation layout", root, Vector2.zero, new Vector2(480, 500));
        design.anchorMin = design.anchorMax = new Vector2(.5f, 0);
        var header = Panel("Header", design, plate);
        Text("Title", header, "ПОДГОТОВКА К СПУСКУ", 16, Light, Vector2.zero, new Vector2(326, 26));
        var walletRect = Panel("Wallet", design, plate);
        var coin = Rect("Coin", walletRect, new Vector2(-40, 0), new Vector2(22, 22)).gameObject.AddComponent<Image>();
        coin.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Economy/Coin.png"); coin.preserveAspect = true; coin.raycastTarget = false;
        var wallet = Text("Value", walletRect, "0", 15, Gold, new Vector2(10, 0), new Vector2(90, 26));
        var shopButton = Button("Shop", design, "МАГАЗИН", 16, copper);
        var upgradeButton = Button("Workshop", design, "УЛУЧШЕНИЯ", 16, plate);
        var rocksTitle = Text("Rocks title", design, "ПОРОДЫ В ЗАБЕГЕ", 15, Light, Vector2.zero, new Vector2(450, 24));
        rocksTitle.alignment = TextAlignmentOptions.Left;
        var baseTitle = Text("Required label", design, "БАЗОВЫЕ: ВСЕГДА", 12, Light, Vector2.zero, new Vector2(450, 20));
        baseTitle.alignment = TextAlignmentOptions.Left;
        var optional = Text("Optional label", design, "ДОПОЛНИТЕЛЬНЫЕ 0/4", 12, Light, Vector2.zero, new Vector2(450, 20));
        optional.alignment = TextAlignmentOptions.Left;
        var serialized = new SerializedObject(view);
        var slots = serialized.FindProperty("slots"); slots.arraySize = 8;
        for (int i = 0; i < 8; i++)
        {
            var button = Button("Rock slot " + i, design, "", 12, plate);
            var label = button.GetComponentInChildren<TMP_Text>(); label.text = "+"; label.fontSize = label.fontSizeMax = 24;
            var icon = Rect("Rock", button.transform, Vector2.zero, new Vector2(58, 58)).gameObject.AddComponent<Image>();
            icon.preserveAspect = true; icon.raycastTarget = false;
            var slot = slots.GetArrayElementAtIndex(i);
            slot.FindPropertyRelative("rect").objectReferenceValue = button.transform;
            slot.FindPropertyRelative("button").objectReferenceValue = button;
            slot.FindPropertyRelative("icon").objectReferenceValue = icon;
            slot.FindPropertyRelative("empty").objectReferenceValue = label;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var stats = Panel("Last run", design, plate);
        var statsTitle = Text("Title", stats, "ПОСЛЕДНИЙ ЗАБЕГ", 12, Light, Vector2.zero, Vector2.zero);
        Normalized(statsTitle.rectTransform, new Vector2(.03f, .76f), new Vector2(.65f, 1));
        var record = Text("Record", stats, "", 10, Gold, Vector2.zero, Vector2.zero);
        Normalized(record.rectTransform, new Vector2(.65f, .76f), new Vector2(.97f, 1));
        var depth = Text("Depth", stats, "ГЛУБИНА\n—", 13, Light, Vector2.zero, Vector2.zero);
        Normalized(depth.rectTransform, new Vector2(.03f, .24f), new Vector2(.48f, .73f));
        var earned = Text("Earned", stats, "ЗАРАБОТАНО\n+0", 13, Gold, Vector2.zero, Vector2.zero);
        Normalized(earned.rectTransform, new Vector2(.52f, .24f), new Vector2(.97f, .73f));
        var best = Text("Best", stats, "РЕКОРД: 0 М", 10, Light, Vector2.zero, Vector2.zero);
        Normalized(best.rectTransform, new Vector2(.03f, .01f), new Vector2(.97f, .22f));
        var launch = Button("Begin descent", design, "НАЧАТЬ СПУСК", 18, copper);
        var instruction = Text("Swipe instruction", design, "ИЛИ СВАЙП ВНИЗ", 11, Light, Vector2.zero, new Vector2(450, 20));
        var portrait = Rect("Pilot contact image", root, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
        portrait.preserveAspect = true; portrait.raycastTarget = false;
        var badge = Panel("Pilot contact badge", root, plate);
        var badgeText = Text("Caption", badge, "ПИЛОТ НА СВЯЗИ", 14, Light, Vector2.zero, Vector2.zero); Stretch(badgeText.rectTransform, 6);
        var definition = PreparePilot(); portrait.sprite = definition.Portrait;
        foreach (var pair in new (string, Object)[] {
            ("player",player),("movement",movement),("economy",economy),("hub",hub),("shop",shop),("pilot",definition),("pilotImage",portrait),
            ("pilotRect",portrait.rectTransform),("badge",badge),("shade",shade),("design",design),("header",header),("walletRect",walletRect),
            ("shopRect",shopButton.transform),("upgradeRect",upgradeButton.transform),("rocksTitle",rocksTitle.rectTransform),("baseTitle",baseTitle.rectTransform),
            ("optionalTitle",optional.rectTransform),("statsRect",stats),("startRect",launch.transform),("instruction",instruction.rectTransform),
            ("wallet",wallet),("optionalCount",optional),("lastDepth",depth),("lastCoins",earned),("bestDepth",best),("record",record),("statsTitle",statsTitle),("launchButton",launch) }) Set(view,pair.Item1,pair.Item2);
        foreach (var path in new[] { "Rock Economy Controls/Open Shop", "Rock Economy Controls/Coin Balance", "Rock Economy Controls/Coin Icon", "Workshop Controls" })
        { var old = canvas.transform.Find(path); if (old != null) old.gameObject.SetActive(false); }
        Set(shop, "openButton", shopButton); Set(workshop, "openButton", upgradeButton);
        var shopPanel = new SerializedObject(shop).FindProperty("panel").objectReferenceValue as GameObject;
        if (shopPanel != null) shopPanel.SetActive(false);
        var workshopGroup = workshop.GetComponent<CanvasGroup>();
        if (workshopGroup != null) { workshopGroup.alpha = 0; workshopGroup.blocksRaycasts = false; workshopGroup.interactable = false; }
        string[] hudNames = { "Run HUD", "Move Timer Background", "Rock Effects HUD" };
        var hud = hudNames.Select(name => canvas.transform.Find(name)).Where(item => item != null).Select(item => item.gameObject).ToArray();
        var vs = new SerializedObject(view); var array = vs.FindProperty("runHud"); array.arraySize = hud.Length;
        for (int i = 0; i < hud.Length; i++) { array.GetArrayElementAtIndex(i).objectReferenceValue = hud[i]; hud[i].SetActive(false); }
        vs.ApplyModifiedPropertiesWithoutUndo();
        MenuLayoutSetup.StyleHub(view, economy.Catalog);
        Canvas.ForceUpdateCanvases();
        view.Layout();
        return view;
    }

    private static PilotDefinition PreparePilot()
    {
        string asset = Ui + "Engineer Pilot.asset";
        var pilot = AssetDatabase.LoadAssetAtPath<PilotDefinition>(asset);
        if (pilot == null) { pilot = ScriptableObject.CreateInstance<PilotDefinition>(); AssetDatabase.CreateAsset(pilot, asset); }
        var standingPilot = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "PilotEngineer-v2.png");
        if (standingPilot != null)
        {
            Set(pilot, "portrait", standingPilot);
            Set(pilot, "fullPortrait", standingPilot);
            return pilot;
        }
        string path = Art + "PilotEngineer-v1.png";
        ImportSprite(path, 100, new Vector2(.5f, .5f), FilterMode.Bilinear, 1024);
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var rect = new Rect(Mathf.Floor(texture.width * 231f / 1024), Mathf.Floor(texture.height * 14f / 1536),
            Mathf.Floor(texture.width * 632f / 1024), Mathf.Floor(texture.height * 1507f / 1536));
        var portrait = Slice("Pilot portrait", texture, rect, Vector4.zero);
        Set(pilot, "portrait", portrait);
        return pilot;
    }
    private static Sprite CreateFloor(float cellSize)
    {
        string path = Art + "HubFloor.png";
        if (!File.Exists(path))
        {
            var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var pixels = new Color32[1024];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                byte shade = (byte)(x == 0 || y == 0 ? 30 : x == 1 || y == 1 ? 84 : 52 + ((x + y) % 11 == 0 ? 2 : 0));
                pixels[y * 32 + x] = new Color32(shade, (byte)(shade + 6), (byte)(shade + 16), 255);
            }
            foreach (int y in new[] { 4, 27 }) foreach (int x in new[] { 4, 27 }) pixels[y * 32 + x] = new Color32(25, 29, 38, 255);
            texture.SetPixels32(pixels); texture.Apply(); File.WriteAllBytes(path, texture.EncodeToPNG()); Object.DestroyImmediate(texture);
        }
        return ImportSprite(path, 32 / cellSize, new Vector2(.5f, .5f), FilterMode.Point, 32);
    }
    private static Sprite ImportSprite(string path, float ppu, Vector2 pivot, FilterMode filter, int maxSize)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = ppu; importer.spritePivot = pivot;
        importer.spriteBorder = Vector4.zero; importer.filterMode = filter; importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true; importer.maxTextureSize = maxSize;
        importer.textureCompression = TextureImporterCompression.Uncompressed; importer.npotScale = TextureImporterNPOTScale.None;
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings); settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteAlignment = (int)SpriteAlignment.Custom; settings.spritePivot = pivot; importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    private static Sprite Slice(string name, Texture2D texture, Rect rect, Vector4 border)
    {
        string path = Ui + name + ".asset";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite != null && sprite.texture == texture && sprite.rect == rect && sprite.border == border) return sprite;
        var replacement = Sprite.Create(texture, rect, new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, border);
        replacement.name = name;
        if (sprite == null) { sprite = replacement; AssetDatabase.CreateAsset(sprite, path); }
        else { EditorUtility.CopySerialized(replacement, sprite); Object.DestroyImmediate(replacement); EditorUtility.SetDirty(sprite); }
        return sprite;
    }
    private static SpriteRenderer WorldSprite(string name, Transform parent, Sprite sprite, Material material, int order)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var renderer = go.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sharedMaterial = material; renderer.sortingOrder = order;
        return renderer;
    }
    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
    }
    private static void Stretch(RectTransform rect, float inset = 0)
    { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.one * inset; rect.offsetMax = Vector2.one * -inset; }
    private static void Normalized(RectTransform rect, Vector2 min, Vector2 max)
    { rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero; }
    private static RectTransform Panel(string name, Transform parent, Sprite sprite)
    {
        var rect = Rect(name, parent, Vector2.zero, Vector2.zero); var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite; image.type = Image.Type.Sliced; image.raycastTarget = false; return rect;
    }
    private static TMP_Text Text(string name, Transform parent, string value, float size, Color color, Vector2 position, Vector2 dimensions)
    {
        var text = Rect(name, parent, position, dimensions).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font; text.text = value; text.fontSize = size; text.color = color;
        text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
        text.enableAutoSizing = true; text.fontSizeMin = Mathf.Max(8, size - 2); text.fontSizeMax = size;
        text.textWrappingMode = TextWrappingModes.Normal; return text;
    }
    private static Button Button(string name, Transform parent, string label, int size, Sprite sprite)
    {
        var rect = Panel(name, parent, sprite); var graphic = rect.GetComponent<Image>(); graphic.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = graphic;
        var colors = button.colors; colors.fadeDuration = 0; colors.pressedColor = new Color(.8f, .8f, .8f); button.colors = colors;
        var text = Text("Label", rect, label, size, Light, Vector2.zero, Vector2.zero); Stretch(text.rectTransform, 7); return button;
    }
    private static void Set(Object target, string field, Object value)
    { var serialized = new SerializedObject(target); serialized.FindProperty(field).objectReferenceValue = value; serialized.ApplyModifiedPropertiesWithoutUndo(); }
}
