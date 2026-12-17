using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>Initial migration only: existing prefabs are reused, preserving subsequent visual edits.</summary>
public static class ConfigureEncounterPrefabs
{
    public const string Folder="Assets/Prefabs/DrillGame/Encounters";
    private static TMP_FontAsset font;
    private static readonly List<Transform> pulse=new();
    private static T Get<T>(SerializedObject data,string field)where T:Object=>data.FindProperty(field).objectReferenceValue as T;

    [MenuItem("Drill/Setup editable encounter prefabs")]
    public static string Setup()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var director=Object.FindFirstObjectByType<RunEncounterDirector>(FindObjectsInactive.Include);
        if(director==null)throw new InvalidOperationException("Open DrillGame first.");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Prefabs/DrillGame","Encounters");
        var data=new SerializedObject(director);font=Get<TMP_FontAsset>(data,"encounterFont");
        var names=new[]{"Reward Fork","Cargo Rescue","Unstable Deposit","Relay Challenge"};
        var fields=new[]{"forkPrefab","cargoPrefab","unstablePrefab","mechanismPrefab"};
        for(int kind=0;kind<names.Length;kind++)
        {
            string path=Folder+"/"+names[kind]+".prefab";
            var prefab=AssetDatabase.LoadAssetAtPath<RunEncounterView>(path);
            if(prefab==null)
            {
                var root=new GameObject(names[kind]);
                try
                {
                    pulse.Clear();var view=root.AddComponent<RunEncounterView>();
                    var objectives=new List<GameObject>();TMP_Text status=null;SpriteRenderer warning=null,cracks=null;
                    if(kind==0)
                    {
                        var coins=Objective(root,"Coins (-1, 0)",new Vector2(-3,0));objectives.Add(coins);
                        Icon(coins,"Coin",Get<Sprite>(data,"coinSprite"),Color.white,1.65f,true);
                        Label(coins,"Reward label","+6",Color.yellow,new Vector2(0,1.45f));
                        var xp=Objective(root,"Experience (1, 0)",new Vector2(3,0));objectives.Add(xp);
                        Icon(xp,"Crystal",Get<Sprite>(data,"forkCrystalSprite")??Get<Sprite>(data,"experienceSprite"),Color.white,3.6f,true);
                        Label(xp,"Reward label","+4 XP",Color.cyan,new Vector2(0,1.45f));
                    }
                    else if(kind==1)
                    {
                        var cargo=Objective(root,"Cargo (0, 0)",Vector2.zero);objectives.Add(cargo);
                        Icon(cargo,"Container",Get<Sprite>(data,"cargoSprite"),Color.white,2.85f,true);
                        var offsets=new[]{Vector2.left*3,Vector2.right*3,Vector2.down*3};
                        for(int i=0;i<offsets.Length;i++)
                        {
                            var cell=Objective(root,"Lock "+(i+1),offsets[i]);objectives.Add(cell);
                            Icon(cell,"Relay",Get<Sprite>(data,"relaySprite")??Get<Sprite>(data,"markerSprite"),new Color(1,.7f,.25f),1.44f,true);
                        }
                        status=Label(root,"Progress and reward","0/3  +6 МОНЕТ",Color.white,new Vector2(0,1.45f));
                    }
                    else if(kind==2)
                    {
                        var cell=Objective(root,"Deposit (0, 0)",Vector2.zero);objectives.Add(cell);
                        warning=Icon(cell,"Unstable crystal",Get<Sprite>(data,"unstableDepositSprite")??Get<Sprite>(data,"markerSprite"),new Color(1,.35f,.12f),2.7f,true);
                        status=Label(root,"Countdown","!",new Color(1,.6f,.15f),new Vector2(0,1.1f));
                        var frames=data.FindProperty("crackSprites");
                        if(frames.arraySize>0)
                        {
                            cracks=Icon(cell,"Crack overlay",frames.GetArrayElementAtIndex(0).objectReferenceValue as Sprite,Color.white,2.82f,false);
                            cracks.sortingOrder=13;cracks.enabled=false;
                        }
                    }
                    else
                    {
                        for(int i=0;i<3;i++)
                        {
                            var cell=Objective(root,"Relay "+(i+1),new Vector2((i-1)*3,0));objectives.Add(cell);
                            Icon(cell,"Relay",Get<Sprite>(data,"relaySprite")??Get<Sprite>(data,"markerSprite"),Color.white,2.16f,true);
                        }
                        status=Label(root,"Timer and reward","0/3  +6 МОНЕТ",Color.cyan,new Vector2(0,1.45f));
                    }
                    var viewData=new SerializedObject(view);
                    var groups=viewData.FindProperty("objectives");groups.arraySize=objectives.Count;
                    for(int i=0;i<groups.arraySize;i++)groups.GetArrayElementAtIndex(i).objectReferenceValue=objectives[i];
                    viewData.FindProperty("statusLabel").objectReferenceValue=status;
                    viewData.FindProperty("warning").objectReferenceValue=warning;viewData.FindProperty("cracks").objectReferenceValue=cracks;
                    var framesOut=viewData.FindProperty("crackFrames");var framesIn=data.FindProperty("crackSprites");
                    framesOut.arraySize=kind==2?framesIn.arraySize:0;
                    for(int i=0;i<framesOut.arraySize;i++)framesOut.GetArrayElementAtIndex(i).objectReferenceValue=framesIn.GetArrayElementAtIndex(i).objectReferenceValue;
                    var animated=viewData.FindProperty("pulsing");animated.arraySize=pulse.Count;
                    for(int i=0;i<pulse.Count;i++)animated.GetArrayElementAtIndex(i).objectReferenceValue=pulse[i];
                    viewData.ApplyModifiedPropertiesWithoutUndo();
                    prefab=PrefabUtility.SaveAsPrefabAsset(root,path).GetComponent<RunEncounterView>();
                }
                finally{Object.DestroyImmediate(root);}
            }
            data.FindProperty(fields[kind]).objectReferenceValue=prefab;
        }
        data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(director);AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(director.gameObject.scene);EditorSceneManager.SaveScene(director.gameObject.scene);
        return "Four editable encounter prefabs bound; existing prefab edits preserved.";
    }
    private static GameObject Objective(GameObject root,string name,Vector2 offset)
    {
        var obj=new GameObject(name);obj.transform.SetParent(root.transform,false);obj.transform.localPosition=offset;return obj;
    }
    private static SpriteRenderer Icon(GameObject parent,string name,Sprite sprite,Color tint,float size,bool animate)
    {
        var obj=new GameObject(name);obj.transform.SetParent(parent.transform,false);obj.transform.localPosition=new Vector3(0,0,-.2f);
        var renderer=obj.AddComponent<SpriteRenderer>();renderer.sprite=sprite;renderer.color=tint;renderer.sortingOrder=12;
        float max=sprite!=null?Mathf.Max(sprite.bounds.size.x,sprite.bounds.size.y):1;
        obj.transform.localScale=Vector3.one*(size/Mathf.Max(.001f,max));if(animate)pulse.Add(obj.transform);return renderer;
    }
    private static TextMeshPro Label(GameObject parent,string name,string text,Color color,Vector2 offset)
    {
        var obj=new GameObject(name);obj.transform.SetParent(parent.transform,false);obj.transform.localPosition=new Vector3(offset.x,offset.y,-.3f);
        var label=obj.AddComponent<TextMeshPro>();if(font!=null)label.font=font;
        label.text=text;label.fontSize=10;label.alignment=TextAlignmentOptions.Center;label.color=color;
        label.textWrappingMode=TextWrappingModes.NoWrap;label.rectTransform.sizeDelta=new Vector2(7,1.1f);label.sortingOrder=20;return label;
    }
}
