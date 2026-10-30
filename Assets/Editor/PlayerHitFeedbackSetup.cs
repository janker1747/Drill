using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class PlayerHitFeedbackSetup
{
    public const string MaterialPath="Assets/Art/Effects/PlayerHitFlash.mat";
    [MenuItem("Tools/Drill/Configure Player Hit Feedback")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var player=Object.FindFirstObjectByType<PlayerSystem>();
        var scene=EditorSceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/DrillGame.unity"||player==null)throw new InvalidOperationException("Open DrillGame first.");
        if(!AssetDatabase.IsValidFolder("Assets/Art/Effects"))AssetDatabase.CreateFolder("Assets/Art","Effects");
        var material=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/PlayerHitFlash.shader");
        if(shader==null||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("HitFlash shader must compile first.");
        if(material==null){material=new Material(shader);AssetDatabase.CreateAsset(material,MaterialPath);}
        var feedback=player.GetComponent<PlayerHitFeedback>()??player.gameObject.AddComponent<PlayerHitFeedback>();
        var data=new SerializedObject(feedback);
        data.FindProperty("player").objectReferenceValue=player;
        data.FindProperty("pause").objectReferenceValue=player.GetComponent<RunPauseController>();
        var sources=player.GetComponentsInChildren<SpriteRenderer>(true).Where(r=>r.name=="body"||r.name=="Face"||r.name=="Drill"||r.name=="LeftWheel"||r.name=="RightWheel").ToArray();
        if(sources.Length!=5)throw new InvalidOperationException("Expected the player's original five vehicle parts.");
        var parts=data.FindProperty("parts");parts.arraySize=sources.Length;
        for(int i=0;i<sources.Length;i++)
        {
            var source=sources[i];var old=source.transform.Find("Damage Flash");if(old!=null)Object.DestroyImmediate(old.gameObject);
            var go=new GameObject("Damage Flash");go.layer=source.gameObject.layer;go.transform.SetParent(source.transform,false);
            var overlay=go.AddComponent<SpriteRenderer>();overlay.sprite=source.sprite;overlay.sharedMaterial=material;
            overlay.sortingLayerID=source.sortingLayerID;overlay.sortingOrder=source.sortingOrder+10;
            overlay.maskInteraction=source.maskInteraction;overlay.spriteSortPoint=source.spriteSortPoint;overlay.enabled=false;
            var part=parts.GetArrayElementAtIndex(i);part.FindPropertyRelative("source").objectReferenceValue=source;part.FindPropertyRelative("overlay").objectReferenceValue=overlay;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Debug.Log("Player hit feedback saved: 75ms white flash, 150ms bounded slowdown; original vehicle materials preserved.");
    }
}
