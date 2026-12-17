using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BackgroundScrollSetup
{
    private const string TexturePath = "Assets/Art/Terrain/Background/BackSoilHighRes.png";
    private const string DepthTextureFolder = "Assets/Art/Terrain/DepthLayers/";
    private const string MaterialPath = "Assets/Art/Terrain/Background/BackScrolling.mat";
    private const string RequestPath = "Temp/BackgroundScrollSetup.request";

    [InitializeOnLoadMethod]
    private static void Initialize() => EditorApplication.delayCall += ApplyRequest;

    private static void ApplyRequest()
    {
        if (!File.Exists(RequestPath) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath) == null) return;
        if (SceneManager.GetActiveScene().path != "Assets/Scenes/DrillGame.unity") return;
        Configure();
        File.Delete(RequestPath);
    }

    [MenuItem("Tools/Drill/Configure Back Background")]
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            SceneManager.GetActiveScene().path != "Assets/Scenes/DrillGame.unity") return;
        var player = Object.FindFirstObjectByType<PlayerMovement>();
        var camera = Camera.main;
        if (player == null || camera == null) return;
        var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
        if (importer == null) return;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath).width / 24f;
        importer.spritePivot = new Vector2(0.5f, 0.5f);
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.isReadable = false;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        foreach (string platform in new[] { "Android", "WebGL", "Standalone" })
        {
            var platformSettings = importer.GetPlatformTextureSettings(platform);
            platformSettings.maxTextureSize = 2048;
            platformSettings.overridden = false;
            importer.SetPlatformTextureSettings(platformSettings);
        }
        importer.SaveAndReimport();
        var shader = Shader.Find("Drill/Scrolling Background");
        if (shader == null) throw new System.InvalidOperationException("Background shader was not imported.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        material.shader = shader;
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        var back = GameObject.Find("Back");
        if (back == null) back = new GameObject("Back");
        Undo.RegisterFullObjectHierarchyUndo(back, "Configure scrolling background");
        back.transform.SetParent(null, true);
        back.transform.position = new Vector3(camera.transform.position.x, camera.transform.position.y, 1f);
        back.transform.rotation = Quaternion.identity;
        var renderer = back.GetComponent<SpriteRenderer>();
        if (renderer == null) renderer = Undo.AddComponent<SpriteRenderer>(back);
        renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TexturePath);
        renderer.sharedMaterial = material;
        renderer.drawMode = SpriteDrawMode.Simple;
        renderer.sortingOrder = -100;
        renderer.color = Color.white;
        var scroll = back.GetComponent<BackgroundScroll>();
        if (scroll == null) scroll = Undo.AddComponent<BackgroundScroll>(back);
        var serialized = new SerializedObject(scroll);
        serialized.FindProperty("player").objectReferenceValue = player.transform;
        serialized.FindProperty("worldCamera").objectReferenceValue = camera;
        serialized.FindProperty("followOffset").vector2Value = (Vector2)(camera.transform.position - player.transform.position);
        serialized.FindProperty("cellSize").vector2Value = player.CellSize;
        serialized.FindProperty("gridColor").colorValue = new Color(0.72f, 0.48f, 0.28f, 0.55f);
        serialized.FindProperty("gridWidth").floatValue = 0.09f;
        var layers = serialized.FindProperty("depthLayers");
        if (layers.arraySize == 0)
        {
            layers.arraySize = 4;
            SetDepthLayer(layers, 0, 5000, "VeinedSlate", new Color(.32f,.36f,.26f,.24f));
            SetDepthLayer(layers, 1, 7000, "FossilSoil", new Color(.26f,.39f,.43f,.27f));
            SetDepthLayer(layers, 2, 10000, "AmethystDepth", new Color(.36f,.31f,.50f,.24f));
            SetDepthLayer(layers, 3, 15000, "EmberBasalt", new Color(.44f,.30f,.30f,.24f));
        }
        serialized.ApplyModifiedProperties();
        scroll.RefreshBackground();
        EditorUtility.SetDirty(material);
        EditorSceneManager.MarkSceneDirty(back.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(back.scene);
        File.WriteAllText("Temp/BackgroundScrollSetup.result", "Back configured and scene saved.");
        Selection.activeGameObject = back;
    }

    private static void SetDepthLayer(SerializedProperty layers, int index, float depth, string name, Color grid)
    {
        var entry = layers.GetArrayElementAtIndex(index);
        entry.FindPropertyRelative("depth").floatValue = depth;
        entry.FindPropertyRelative("soil").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Texture2D>(DepthTextureFolder + name + ".png");
        entry.FindPropertyRelative("grid").colorValue = grid;
    }

    [MenuItem("Tools/Drill/Configure Back Background", true)]
    private static bool CanConfigure() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        SceneManager.GetActiveScene().path == "Assets/Scenes/DrillGame.unity";
}
