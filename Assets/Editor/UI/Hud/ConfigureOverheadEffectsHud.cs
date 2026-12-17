using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ConfigureOverheadEffectsHud
{
    public static string Setup()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/DrillGame.unity"||scene.isDirty)throw new InvalidOperationException("Open the saved game scene first.");
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>(FindObjectsInactive.Include);
        var oldHud=UnityEngine.Object.FindFirstObjectByType<RockEffectsHud>(FindObjectsInactive.Include);
        var oldSerialized=new SerializedObject(oldHud);
        var label=oldSerialized.FindProperty("label").objectReferenceValue as TMP_Text;
        if(player==null||label==null||!(label.transform.parent is RectTransform))throw new InvalidOperationException("Player HUD is not available.");
        var overhead=player.GetComponent<OverheadEffectsHud>();if(overhead==null)overhead=player.gameObject.AddComponent<OverheadEffectsHud>();
        var so=new SerializedObject(overhead);so.FindProperty("player").objectReferenceValue=player;
        so.FindProperty("host").objectReferenceValue=label.transform.parent as RectTransform;
        so.FindProperty("worldCamera").objectReferenceValue=Camera.main;
        so.FindProperty("font").objectReferenceValue=label.font;
        so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(overhead);
        oldSerialized.FindProperty("showStatusText").boolValue=false;oldSerialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(oldHud);
        var reels=UnityEngine.Object.FindFirstObjectByType<KatokReelsView>(FindObjectsInactive.Include);
        if(reels!=null){var rs=new SerializedObject(reels);rs.FindProperty("showStatusPanel").boolValue=false;rs.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(reels);}
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        return "Overhead effects configured; duplicate side labels hidden.";
    }
}
