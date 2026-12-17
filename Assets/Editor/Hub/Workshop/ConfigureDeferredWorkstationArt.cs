using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// One-time migration from scene-owned artwork to local WebGL addressable bundles.
public static class ConfigureDeferredWorkstationArt
{
    public static string ConfigureRunMusic()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/DrillGame.unity" || scene.isDirty) throw new InvalidOperationException("Open the saved DrillGame scene.");
        var audio = UnityEngine.Object.FindFirstObjectByType<GameAudio>(FindObjectsInactive.Include);
        var so = new SerializedObject(audio);
        var clip = so.FindProperty("runMusic");
        if (clip.objectReferenceValue == null) throw new InvalidOperationException("Run music was already migrated or is missing.");
        var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
        var group = GetGroup(settings, "Drill Run Music");
        string guid = Add(settings, group, AssetDatabase.GetAssetPath(clip.objectReferenceValue));
        so.FindProperty("runMusicAddress").stringValue = guid;
        clip.objectReferenceValue = null; so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(audio); EditorSceneManager.MarkSceneDirty(scene); AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save scene.");
        return "Run music moved to an on-demand Addressables group.";
    }
    public static string Run()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/DrillGame.unity" || scene.isDirty)
            throw new InvalidOperationException("Open the saved DrillGame scene before migrating artwork.");
        if (UnityEngine.Object.FindFirstObjectByType<DeferredWorkstationArt>(FindObjectsInactive.Include) != null)
            throw new InvalidOperationException("Workstation artwork was already migrated.");

        var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
        settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
        var shop = GetGroup(settings, "Drill Shop Art");
        var workshop = GetGroup(settings, "Drill Workshop Art");
        var shared = GetGroup(settings, "Drill Shared Art");
        var bindings = new List<DeferredWorkstationArt.Binding>();
        foreach (var graphic in UnityEngine.Object.FindObjectsByType<Graphic>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(graphic);
            var textureProperty = graphic is RawImage ? so.FindProperty("m_Texture") : graphic is WorkstationArtLayer ? so.FindProperty("atlas") : null;
            if (textureProperty == null || textureProperty.objectReferenceValue == null) continue;
            string path = AssetDatabase.GetAssetPath(textureProperty.objectReferenceValue);
            bool inShop = IsChildOfNamed(graphic.transform, "Rock Shop");
            bool inWorkshop = IsChildOfNamed(graphic.transform, "MetaProgressionMenu");
            if ((!inShop && !inWorkshop) || (!path.StartsWith("Assets/Art/Workstation/RockShop-v3/") && !path.StartsWith("Assets/Art/Workstation/Workshop-v4/"))) continue;
            var group = path.EndsWith("/Floor-Wide.png") ? shared : inShop ? shop : workshop;
            string guid = Add(settings, group, path);
            bindings.Add(new DeferredWorkstationArt.Binding { target = graphic, address = guid, group = inShop ? "shop" : "workshop", cutout = graphic is WorkstationArtLayer });
            textureProperty.objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(graphic);
        }
        if (bindings.Count < 15) throw new InvalidOperationException("Unexpected artwork layout: only " + bindings.Count + " bindings found.");
        string mask = Add(settings, shop, "Assets/Art/Workstation/RockShop-v3/Foreground-Alpha.png");
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Workstation/RockShop-v3/Foreground-Cutout.mat");
        material.SetTexture("_CutoutTex", null);
        EditorUtility.SetDirty(material);

        var host = new GameObject("Deferred Workstation Art");
        var loader = host.AddComponent<DeferredWorkstationArt>();
        var loaderData = new SerializedObject(loader);
        var list = loaderData.FindProperty("bindings"); list.arraySize = bindings.Count;
        for (int i = 0; i < bindings.Count; i++)
        {
            var item = list.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("target").objectReferenceValue = bindings[i].target;
            item.FindPropertyRelative("address").stringValue = bindings[i].address;
            item.FindPropertyRelative("group").stringValue = bindings[i].group;
            item.FindPropertyRelative("cutout").boolValue = bindings[i].cutout;
        }
        loaderData.FindProperty("cutoutAddress").stringValue = mask;
        loaderData.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save scene.");
        return "Configured " + bindings.Count + " artwork bindings in shop, workshop and shared groups.";
    }

    private static bool IsChildOfNamed(Transform t, string name)
    {
        for (; t != null; t = t.parent) if (t.name == name) return true;
        return false;
    }

    private static AddressableAssetGroup GetGroup(AddressableAssetSettings settings, string name)
    {
        var g = settings.FindGroup(name) ?? settings.CreateGroup(name, false, false, false, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
        var schema = g.GetSchema<BundledAssetGroupSchema>();
        schema.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kLocalBuildPath);
        schema.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kLocalLoadPath);
        EditorUtility.SetDirty(g);
        return g;
    }

    private static string Add(AddressableAssetSettings settings, AddressableAssetGroup group, string path)
    {
        string guid = AssetDatabase.AssetPathToGUID(path);
        if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Missing artwork " + path);
        var entry = settings.FindAssetEntry(guid) ?? settings.CreateOrMoveEntry(guid, group);
        entry.address = guid;
        return guid;
    }
}
