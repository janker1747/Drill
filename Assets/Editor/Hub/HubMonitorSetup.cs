using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Installs the sliced monitor without rebuilding the scene-authored hub menu.</summary>
public static class HubMonitorSetup
{
    public const string SpritePath = "Assets/Art/Hub/HubMonitor-v1.png";
    public const string TopPath = "Assets/Art/Hub/HubMonitor-Top-v1.png";

    [MenuItem("Tools/Drill/Apply Hub Monitor")]
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        var view = Object.FindFirstObjectByType<HubView>(FindObjectsInactive.Include);
        if (view == null) throw new InvalidOperationException("Open the hub scene first.");
        var data = new SerializedObject(view);
        var shade = (RectTransform)data.FindProperty("shade").objectReferenceValue;
        Undo.RegisterFullObjectHierarchyUndo(view.gameObject, "Apply hub monitor");
        data.FindProperty("monitorFrame").objectReferenceValue = Decorate(shade);
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(view.gameObject.scene);
    }

    public static Image Decorate(RectTransform shade)
    {
        AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 512;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        // Freeze the complete corner mechanisms; stretch only the straight central edge segments.
        settings.spriteBorder = new Vector4(420, 360, 420, 360);
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        // The generated exterior corners contain alpha, so retain an opaque backing for the stone grid.
        var backing = shade.GetComponent<Image>();
        backing.sprite = null; backing.type = Image.Type.Simple;
        backing.color = new Color32(9, 13, 21, 255); backing.raycastTarget = true;
        var child = shade.Find("Monitor bezel") as RectTransform;
        if (child == null)
        {
            child = new GameObject("Monitor bezel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
                .GetComponent<RectTransform>();
            child.SetParent(shade, false);
        }
        child.anchorMin = Vector2.zero; child.anchorMax = Vector2.one;
        child.offsetMin = Vector2.one * 4; child.offsetMax = Vector2.one * -4;
        var image = child.GetComponent<Image>();
        image.sprite = BodySprite();
        image.color = Color.white; image.type = Image.Type.Sliced;
        image.fillCenter = true; image.pixelsPerUnitMultiplier = 4;
        image.raycastTarget = false;
        AddContouredTop(child);
        return image;
    }

    private static Sprite BodySprite()
    {
        var source = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        var texture = source.texture;
        // Replace the original straight top and its corner ornaments with the shaped top rail.
        var rect = new Rect(0, 0, texture.width, Mathf.Floor(texture.height * 708f / 1108f));
        var border = new Vector4(source.border.x, source.border.y, source.border.z, 0);
        const string asset = "Assets/Art/Hub/UiAssets/Monitor body.asset";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(asset);
        if (sprite != null && sprite.texture == texture && sprite.rect == rect && sprite.border == border) return sprite;
        var replacement = Sprite.Create(texture, rect, new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
        replacement.name = "Monitor body";
        if (sprite == null) { sprite = replacement; AssetDatabase.CreateAsset(sprite, asset); }
        else { EditorUtility.CopySerialized(replacement, sprite); Object.DestroyImmediate(replacement); EditorUtility.SetDirty(sprite); }
        return sprite;
    }

    private static void AddContouredTop(RectTransform frame)
    {
        AssetDatabase.ImportAsset(TopPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(TopPath);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point; importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 512; importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TopPath);
        // Trim the generator's transparent canvas margins in sprite metadata, preserving the source PNG.
        var rect = new Rect(0, Mathf.Floor(texture.height * 164f / 724f), texture.width,
            Mathf.Ceil(texture.height * 360f / 724f));
        var border = new Vector4(texture.width * 650f / 2172f, rect.height,
            texture.width * 650f / 2172f, 0);
        const string asset = "Assets/Art/Hub/UiAssets/Monitor top.asset";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(asset);
        if (sprite == null || sprite.texture != texture || sprite.rect != rect || sprite.border != border)
        {
            var replacement = Sprite.Create(texture, rect, new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, border);
            replacement.name = "Contoured monitor top";
            if (sprite == null) { sprite = replacement; AssetDatabase.CreateAsset(sprite, asset); }
            else { EditorUtility.CopySerialized(replacement, sprite); Object.DestroyImmediate(replacement); EditorUtility.SetDirty(sprite); }
        }
        var top = frame.Find("Contoured top") as RectTransform;
        if (top == null)
        {
            top = new GameObject("Contoured top", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
                .GetComponent<RectTransform>(); top.SetParent(frame, false);
        }
        top.anchorMin = new Vector2(0, 1); top.anchorMax = Vector2.one; top.pivot = new Vector2(.5f, 0);
        top.localScale = Vector3.one; top.sizeDelta = new Vector2(0, rect.height / 1.25f);
        top.anchoredPosition = new Vector2(0, -16);
        var image = top.GetComponent<Image>(); image.sprite = sprite; image.color = Color.white;
        image.type = Image.Type.Sliced; image.fillCenter = true;
        image.pixelsPerUnitMultiplier = 1.25f; image.raycastTarget = false;
    }
}
