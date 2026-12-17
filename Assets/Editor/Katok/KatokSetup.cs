using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Changes only the existing pursuer's graphics and adds its visual driver.</summary>
public static class KatokSetup
{
    public const string Art = "Assets/Art/Katok/";
    public const string Prefab = "Assets/Prefabs/DrillGame/Katok-Visual.prefab";
    private sealed class Frame { public Rect rect; public string name; }

    [MenuItem("Tools/Drill/Apply Katok Pursuer Visuals")]
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before configuring Katok.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/DrillGame.unity") throw new InvalidOperationException("Open DrillGame first.");
        var chaser = Object.FindFirstObjectByType<ChazerController>(FindObjectsInactive.Include);
        var player = Object.FindFirstObjectByType<PlayerAnimation>(FindObjectsInactive.Include);
        if (chaser == null || player == null) throw new InvalidOperationException("The existing player and pursuer are required.");
        string originalController = EditorJsonUtility.ToJson(chaser);
        Vector3 originalPosition = chaser.transform.position;
        Quaternion originalRotation = chaser.transform.rotation;
        var rootRenderer = chaser.GetComponent<SpriteRenderer>();
        var material = rootRenderer.sharedMaterial;

        Import("Body", 1, 1, 128, false);
        Import("Roller-Frames", 2, 2, 512, true);
        Import("Beacon-Frames", 3, 1, 256, false);
        var bodyFrames = Load("Body");
        var rollers = Load("Roller-Frames");
        var beacons = Load("Beacon-Frames");
        var left = TrackFrames("LeftWheelRide");
        var right = TrackFrames("RightWheelRide");
        if (rollers.Length != 4 || beacons.Length != 3 || left.Length != 4 || right.Length != 4)
            throw new InvalidOperationException("Expected four roller/tread phases and three beacon phases.");

        var template = new GameObject("Katok Visual");
        template.layer = chaser.gameObject.layer;
        try
        {
            var body = Part(template.transform, "Body", bodyFrames[0], material, new Vector2(0, 0), 0, 2.8125f, 2);
            Part(template.transform, "Left Track", left[0], material, new Vector2(-.95f, .1f), 1, 2.35f, 0);
            Part(template.transform, "Right Track", right[0], material, new Vector2(.95f, .1f), 1, 2.35f, 0);
            Part(template.transform, "Roller", rollers[0], material, new Vector2(0, -1.08f), 1.75f, 0, 1);
            Part(template.transform, "Beacon", beacons[0], material, new Vector2(0, 1.36f), .4375f, 0, 3);
            PrefabUtility.SaveAsPrefabAsset(template, Prefab);
        }
        finally { Object.DestroyImmediate(template); }

        // Only the old renderer-only graphics are replaced; custom gameplay objects survive.
        foreach (Transform child in chaser.transform.Cast<Transform>().ToArray())
        {
            bool oldGraphics = (child.name == "Square" || child.name == "Square (1)") &&
                child.GetComponent<SpriteRenderer>() != null && child.GetComponents<Component>().Length == 2;
            if (oldGraphics || child.name == "Katok Visual") Object.DestroyImmediate(child.gameObject);
        }
        rootRenderer.sprite = null;
        rootRenderer.enabled = false;
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), chaser.transform);
        visual.name = "Katok Visual";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        // Fit the complete assembly into the player's original body/track/drill bounds.
        // The shield aura is an effect, not part of the vehicle footprint.
        var target = LocalBounds(player.transform, player.GetComponentsInChildren<SpriteRenderer>(true)
            .Where(r => r.name == "body" || r.name == "Face" || r.name == "Drill" || r.name == "LeftWheel" || r.name == "RightWheel"));
        var own = LocalBounds(visual.transform, visual.GetComponentsInChildren<SpriteRenderer>());
        float scale = Mathf.Min(target.size.x / own.size.x, target.size.y / own.size.y);
        visual.transform.localScale = Vector3.one * scale;
        visual.transform.localPosition = target.center - own.center * scale;
        PrefabUtility.RecordPrefabInstancePropertyModifications(visual.transform);

        var animation = chaser.GetComponent<KatokAnimation>() ?? chaser.gameObject.AddComponent<KatokAnimation>();
        var data = new SerializedObject(animation);
        Set(data, "controller", chaser);
        Set(data, "playerSystem", player.GetComponent<PlayerSystem>());
        Set(data, "gameCamera", Camera.main);
        foreach (var pair in new[] { ("body", "Body"), ("leftTrack", "Left Track"), ("rightTrack", "Right Track"), ("roller", "Roller"), ("beacon", "Beacon") })
            Set(data, pair.Item1, visual.transform.Find(pair.Item2).GetComponent<SpriteRenderer>());
        SetFrames(data, "leftTrackFrames", left);
        SetFrames(data, "rightTrackFrames", right);
        SetFrames(data, "rollerFrames", rollers);
        SetFrames(data, "beaconFrames", beacons);
        data.ApplyModifiedPropertiesWithoutUndo();
        if (originalController != EditorJsonUtility.ToJson(chaser) || originalPosition != chaser.transform.position || originalRotation != chaser.transform.rotation)
            throw new InvalidOperationException("Pursuer gameplay settings or root pose unexpectedly changed.");
        Directory.CreateDirectory("Docs/Previews/Katok");
        File.WriteAllText("Docs/Previews/Katok/setup.txt", "ChazerController settings and root pose unchanged.\nPlayer footprint: " + target.size +
            "\nKatok footprint: " + LocalBounds(chaser.transform, visual.GetComponentsInChildren<SpriteRenderer>()).size +
            "\nSprites: 4 left tracks + 4 right tracks + 4 roller + 3 beacon, 24 FPS drive.\n");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Katok visuals saved; existing ChazerController movement and combat unchanged.");
    }

    private static void Set(SerializedObject data, string field, Object value) => data.FindProperty(field).objectReferenceValue = value;
    private static void SetFrames(SerializedObject data, string field, Sprite[] frames)
    {
        var array = data.FindProperty(field); array.arraySize = frames.Length;
        for (int i = 0; i < frames.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
    }
    private static Sprite[] Load(string name) => AssetDatabase.LoadAllAssetsAtPath(Art + name + ".png").OfType<Sprite>().OrderBy(x => x.name).ToArray();
    private static Sprite[] TrackFrames(string name)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Art/Player/Animation/WheelAnimation/" + name + ".anim");
        var curve = AnimationUtility.GetObjectReferenceCurveBindings(clip).First(x => x.propertyName == "m_Sprite");
        return AnimationUtility.GetObjectReferenceCurve(clip, curve).Select(x => x.value).OfType<Sprite>().Distinct().ToArray();
    }
    private static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Material material, Vector2 position, float width, float height, int order)
    {
        var go = new GameObject(name); go.layer = parent.gameObject.layer; go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sharedMaterial = material;
        sr.sortingOrder = order; sr.sortingLayerID = parent.GetComponentInParent<SpriteRenderer>()?.sortingLayerID ?? 0;
        go.transform.localPosition = position;
        var size = sprite.bounds.size;
        if (width <= 0) width = height * size.x / size.y;
        if (height <= 0) height = width * size.y / size.x;
        go.transform.localScale = new Vector3(width / size.x, height / size.y, 1);
        return sr;
    }
    public static Bounds LocalBounds(Transform root, IEnumerable<SpriteRenderer> renderers)
    {
        bool first = true; Bounds result = default;
        foreach (var r in renderers)
        {
            if (r.sprite == null) continue;
            var b = r.sprite.bounds;
            for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2)
            {
                Vector3 p = root.InverseTransformPoint(r.transform.TransformPoint(b.center + new Vector3(b.extents.x * x, b.extents.y * y, 0)));
                if (first) { result = new Bounds(p, Vector3.zero); first = false; } else result.Encapsulate(p);
            }
        }
        return result;
    }
    private static void Import(string name, int columns, int rows, int maxSize, bool axlePivot)
    {
        string path = Art + name + ".png";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        var frames = new List<Frame>();
        try
        {
            source.LoadImage(File.ReadAllBytes(path));
            var pixels = source.GetPixels32();
            float halfWidth = 0, halfHeight = 0;
            var centers = new List<Vector2>();
            for (int row = 0; row < rows; row++) for (int col = 0; col < columns; col++)
            {
                var cell = new RectInt(col * source.width / columns, (rows - 1 - row) * source.height / rows,
                    source.width / columns, source.height / rows);
                var b = AlphaBounds(pixels, source.width, cell);
                if (b.width == 0) throw new InvalidOperationException("Empty source sprite: " + name);
                Vector2 center = b.center;
                if (axlePivot)
                {
                    // The axle endcaps stay stationary while teeth move vertically.
                    var cap = AlphaBounds(pixels, source.width, new RectInt(b.x, b.y, Mathf.Max(1, Mathf.RoundToInt(b.width * .12f)), b.height));
                    center.y = cap.center.y;
                }
                centers.Add(center);
                halfWidth = Mathf.Max(halfWidth, center.x - b.xMin, b.xMax - center.x);
                halfHeight = Mathf.Max(halfHeight, center.y - b.yMin, b.yMax - center.y);
            }
            int w = Mathf.CeilToInt(halfWidth + 2) * 2, h = Mathf.CeilToInt(halfHeight + 2) * 2;
            for (int i = 0; i < centers.Count; i++)
                frames.Add(new Frame { name = name + "-" + i, rect = new Rect(Mathf.Round(centers[i].x - w * .5f), Mathf.Round(centers[i].y - h * .5f), w, h) });
        }
        finally { Object.DestroyImmediate(source); }
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 16;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.mipmapEnabled = false; importer.isReadable = false;
        importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.alphaIsTransparency = true;
        importer.filterMode = FilterMode.Point; importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = maxSize;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
#pragma warning disable 0618
        importer.spritesheet = frames.Select(x => new SpriteMetaData { name = x.name, rect = x.rect, alignment = (int)SpriteAlignment.Center, pivot = Vector2.one * .5f }).ToArray();
#pragma warning restore 0618
        importer.SaveAndReimport();
    }
    private static RectInt AlphaBounds(Color32[] pixels, int width, RectInt area)
    {
        int left = area.xMax, right = area.x, bottom = area.yMax, top = area.y;
        for (int y = area.yMin; y < area.yMax; y++) for (int x = area.xMin; x < area.xMax; x++)
        {
            if (pixels[y * width + x].a <= 16) continue;
            left = Mathf.Min(left, x); right = Mathf.Max(right, x + 1); bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y + 1);
        }
        return right > left ? new RectInt(left, bottom, right - left, top - bottom) : default;
    }
}
