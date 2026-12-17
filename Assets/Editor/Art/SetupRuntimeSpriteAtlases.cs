using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

// Explicit, repeatable atlas setup. The scrolling surface sprite is excluded:
// its shader samples the original texture with hardware repeat.
public static class SetupRuntimeSpriteAtlases
{
    private const string Sheet = "Assets/Art/Terrain/DepthLayers/DepthLayerSheet-v1.png";
    private const string Folder = "Assets/Art/Atlases";

    public static string Run()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/DrillGame.unity" || scene.isDirty)
            throw new InvalidOperationException("Open the saved DrillGame scene first.");
        var importer = AssetImporter.GetAtPath(Sheet) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("Depth sheet is not imported.");
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 100;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 512;
#pragma warning disable 618
        importer.spritesheet = new[] {
            Sprite("Depth_Slate", 0, 627), Sprite("Depth_Blue", 627, 627),
            Sprite("Depth_Green", 0, 0), Sprite("Depth_Volcanic", 627, 0)
        };
#pragma warning restore 618
        importer.SaveAndReimport();
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "Atlases");
        var depth = CreateAtlas("Depth Layers", 1024);
        var depthSprites = AssetDatabase.LoadAllAssetsAtPath(Sheet);
        var four = new List<UnityEngine.Object>();
        foreach (var item in depthSprites) if (item is UnityEngine.Sprite) four.Add(item);
        if (four.Count != 4) throw new InvalidOperationException("Expected four depth sprites; got " + four.Count);
        depth.Add(four.ToArray());

        var groups = new Dictionary<string, List<UnityEngine.Object>> {
            { "Gameplay Sprites", new List<UnityEngine.Object>() },
            { "Item Icons", new List<UnityEngine.Object>() },
            { "Hub Sprites", new List<UnityEngine.Object>() }
        };
        foreach (var path in AssetDatabase.GetDependencies(scene.path, true))
        {
            if (!path.StartsWith("Assets/") || path == Sheet || path == "Assets/Art/Terrain/Background/BackSoilHighRes.png") continue;
            var source = AssetImporter.GetAtPath(path) as TextureImporter;
            if (source == null || source.textureType != TextureImporterType.Sprite) continue;
            string group = path.Contains("/cons/") ? "Item Icons" : path.StartsWith("Assets/Art/Hub/") ? "Hub Sprites" : "Gameplay Sprites";
            foreach (var item in AssetDatabase.LoadAllAssetsAtPath(path))
                if (item is UnityEngine.Sprite) groups[group].Add(item);
        }
        var atlases = new List<SpriteAtlas> { depth };
        var report = new System.Text.StringBuilder();
        foreach (var pair in groups)
        {
            if (pair.Value.Count == 0) continue;
            var atlas = CreateAtlas(pair.Key, 2048);
            atlas.Add(pair.Value.ToArray()); atlases.Add(atlas);
            report.AppendLine(pair.Key + ": " + pair.Value.Count + " sprites");
        }
        SpriteAtlasUtility.PackAtlases(atlases.ToArray(), EditorUserBuildSettings.activeBuildTarget);
        var background = UnityEngine.Object.FindFirstObjectByType<BackgroundScroll>(FindObjectsInactive.Include);
        var serialized = new SerializedObject(background);
        serialized.FindProperty("depthAtlas").objectReferenceValue = depth;
        serialized.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(background);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save scene.");
        return "Depth layers: four sprites\n" + report;
    }

    private static SpriteMetaData Sprite(string name, int x, int y) => new SpriteMetaData {
        name = name, rect = new Rect(x, y, 627, 627), alignment = (int)SpriteAlignment.Center, pivot = new Vector2(.5f, .5f)
    };

    // Pack only serialized sprite references, not every unused frame on source sheets.
    public static string RepackUsed()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/DrillGame.unity" || scene.isDirty)
            throw new InvalidOperationException("Open the saved DrillGame scene first.");
        var deps = AssetDatabase.GetDependencies(scene.path, true);
        var used = new HashSet<string>();
        var pattern = new Regex(@"\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-fA-F]{32})", RegexOptions.Compiled);
        foreach (var path in deps)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".unity" && ext != ".prefab" && ext != ".asset" && ext != ".anim" && ext != ".controller" && ext != ".mat") continue;
            if (!File.Exists(path)) continue;
            foreach (Match match in pattern.Matches(File.ReadAllText(path)))
                used.Add(match.Groups[2].Value.ToLowerInvariant() + ":" + match.Groups[1].Value);
        }
        var result = new System.Text.StringBuilder();
        var atlases = new List<SpriteAtlas>();
        foreach (string name in new[] { "Gameplay Sprites", "Item Icons", "Hub Sprites" })
        {
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(Folder + "/" + name + ".spriteatlas");
            var packed = atlas.GetPackables();
            var keep = new List<UnityEngine.Object>();
            foreach (var item in packed)
            {
                string guid; long id;
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item, out guid, out id) && used.Contains(guid.ToLowerInvariant() + ":" + id)) keep.Add(item);
            }
            atlas.Remove(packed); atlas.Add(keep.ToArray()); EditorUtility.SetDirty(atlas);
            atlases.Add(atlas); result.AppendLine(name + ": " + keep.Count + " / " + packed.Length);
        }
        AssetDatabase.SaveAssets();
        SpriteAtlasUtility.PackAtlases(atlases.ToArray(), EditorUserBuildSettings.activeBuildTarget);
        return result.ToString();
    }

    private static SpriteAtlas CreateAtlas(string name, int maxSize)
    {
        string path = Folder + "/" + name + ".spriteatlas";
        if (AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path) != null) throw new InvalidOperationException("Atlas already exists: " + path);
        var atlas = new SpriteAtlas();
        atlas.SetIncludeInBuild(true);
        atlas.SetPackingSettings(new SpriteAtlasPackingSettings { enableRotation = false, enableTightPacking = false, padding = 2 });
        atlas.SetTextureSettings(new SpriteAtlasTextureSettings { readable = false, generateMipMaps = false, sRGB = true, filterMode = FilterMode.Point });
        var platform = new TextureImporterPlatformSettings { maxTextureSize = maxSize, format = TextureImporterFormat.Automatic, overridden = false, textureCompression = TextureImporterCompression.CompressedHQ, compressionQuality = 100 };
        atlas.SetPlatformSettings(platform);
        AssetDatabase.CreateAsset(atlas, path);
        return atlas;
    }
}
