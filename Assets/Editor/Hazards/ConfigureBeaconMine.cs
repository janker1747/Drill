using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ConfigureBeaconMine
{
    public const string BeaconPath = "Assets/Art/Hazards/Turrets/Beacon.png";
    public const string SignalPath = "Assets/Art/Hazards/Turrets/Beacon-Signal.png";

    [MenuItem("Drill/Setup turret beacon signal")]
    public static void Setup()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        var component = UnityEngine.Object.FindFirstObjectByType<RockTurrets>(FindObjectsInactive.Include);
        if (component == null) throw new InvalidOperationException("Open the game scene first.");
        var beacon = AssetDatabase.LoadAssetAtPath<Sprite>(BeaconPath);
        var signal = AssetDatabase.LoadAssetAtPath<Sprite>(SignalPath);
        var data = new SerializedObject(component);
        var bodies = data.FindProperty("bodies");
        if (bodies.arraySize == 0) bodies.arraySize = 6;
        bodies.GetArrayElementAtIndex(0).objectReferenceValue = beacon;
        data.FindProperty("signalSprite").objectReferenceValue = signal;
        data.ApplyModifiedPropertiesWithoutUndo();
        var tutorial = UnityEngine.Object.FindFirstObjectByType<FirstRunTutorial>(FindObjectsInactive.Include);
        if (tutorial != null)
        {
            var tutorialData = new SerializedObject(tutorial);
            tutorialData.FindProperty("beaconIllustration").objectReferenceValue = beacon;
            tutorialData.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
        EditorSceneManager.SaveScene(component.gameObject.scene);
    }
}
