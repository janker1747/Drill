using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class HubDepartureSetup
{
    public const string PrefabPath = "Assets/Prefabs/DrillGame/HubCarrier.prefab";
    [MenuItem("Tools/Drill/Unify Hub Carrier")]
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        var world = Object.FindFirstObjectByType<HubWorld>(FindObjectsInactive.Include);
        if (world == null) throw new InvalidOperationException("Open the scene with the existing hub.");
        Directory.CreateDirectory("Tests/HubDeparture/Before");
        EditorSceneManager.SaveScene(world.gameObject.scene, "Tests/HubDeparture/Before/DrillGame-open.unity", true);
        Undo.RegisterFullObjectHierarchyUndo(world.gameObject, "Unify hub carrier");
        var model = world.transform.Find("Solid carrier");
        if (model == null)
        {
            model = new GameObject("Solid carrier").transform;
            model.SetParent(world.transform, false);
        }
        foreach (var renderer in world.GetComponentsInChildren<SpriteRenderer>(true))
            if (renderer.transform.parent == world.transform) renderer.transform.SetParent(model, true);
        SaveAssembly(model.gameObject);
        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(world.gameObject.scene);
    }

    public static void SaveAssembly(GameObject model)
    {
        // This visual prefab has no scene references; HubWorld retains controller bindings outside it.
        PrefabUtility.SaveAsPrefabAssetAndConnect(model, PrefabPath, InteractionMode.AutomatedAction);
    }
}
