using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RockPoolRulesSetup
{
    [MenuItem("Tools/Drill/Apply Required Rocks and UI Font")]
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/DrillGame.unity")
            scene = EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        var catalog = AssetDatabase.LoadAssetAtPath<RockCatalog>("Assets/Prefabs/DrillGame/Rock Catalog.asset");
        Configure(catalog);
        DrillUiFont.ApplyToScene(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
    }

    public static void Configure(RockCatalog catalog)
    {
        foreach (int id in new[] { 1, 2, 3, 9 })
        {
            var type = catalog.Find(id);
            if (type == null || type.Prefab == null) throw new InvalidOperationException("Missing required rock " + id);
            var serialized = new SerializedObject(type);
            serialized.FindProperty("requiredInPool").boolValue = true;
            serialized.FindProperty("unlockedByDefault").boolValue = true;
            serialized.FindProperty("enabledByDefault").boolValue = true;
            serialized.FindProperty("purchasable").boolValue = false;
            serialized.FindProperty("unlockPrice").intValue = 0;
            if (type.SpawnWeight <= 0) serialized.FindProperty("spawnWeight").floatValue = .06f;
            if (id == 9)
            {
                serialized.FindProperty("maxHealth").intValue = 2;
                serialized.FindProperty("hitsToBreak").intValue = 2;
                serialized.FindProperty("effectDescription").stringValue = "Всегда разрушается со второго удара независимо от урона. Первый удар оставляет трещину. Базовая порода, всегда в скане.";
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
