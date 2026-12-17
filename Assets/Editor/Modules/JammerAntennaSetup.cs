using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Exports the native pixel geometry to a matching inventory icon and editable mount prefab.</summary>
public static class JammerAntennaSetup
{
    private const string Art="Assets/Art/PassiveItems";
    public const string PrefabPath="Assets/Prefabs/DrillGame/PassiveItems/11 Jammer Antenna.prefab";
    public const string IconPath=Art+"/Jammer-Antenna.png";
    [MenuItem("Drill/Passive items/Refresh antenna shading")]
    public static void RefreshShading()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        EnsurePrefab();var target=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"/Jammer Antenna.asset");var updated=StackedAntennaVisual.BuildMesh(1);
        EditorUtility.CopySerialized(updated,target);UnityEngine.Object.DestroyImmediate(updated);EditorUtility.SetDirty(target);
        ExportIcon(target,AssetDatabase.LoadAssetAtPath<Material>(Art+"/Jammer Signal.mat"));AssetDatabase.SaveAssets();
        var atlas=AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>("Assets/Art/Atlases/Gameplay Sprites.spriteatlas");
        if(atlas!=null)UnityEditor.U2D.SpriteAtlasUtility.PackAtlases(new[]{atlas},EditorUserBuildSettings.activeBuildTarget);
    }
    public static ArtifactDefinition PrepareDefinition()
    {
        EnsurePrefab();const string path="Assets/Prefabs/DrillGame/Artifacts/item_41.asset";
        var item=AssetDatabase.LoadAssetAtPath<ArtifactDefinition>(path);
        if(item==null){item=ScriptableObject.CreateInstance<ArtifactDefinition>();AssetDatabase.CreateAsset(item,path);}
        var data=new SerializedObject(item);
        if(data.FindProperty("runItemsSetupVersion").intValue<5)
        {
            data.FindProperty("artifactId").stringValue="item_41";data.FindProperty("itemNumber").intValue=41;
            data.FindProperty("displayName").stringValue="Антенна-глушитель";
            data.FindProperty("unlockPrice").intValue=320;data.FindProperty("unlockedByDefault").boolValue=false;data.FindProperty("purchasable").boolValue=true;
            data.FindProperty("stackable").boolValue=true;data.FindProperty("rarity").intValue=(int)ArtifactDefinition.RarityKind.Medium;
            data.FindProperty("selectionWeight").floatValue=.6f;data.FindProperty("buildTags").intValue=(int)ItemBuildTags.Catalyst;data.FindProperty("category").intValue=(int)ItemCategory.Gameplay;
            var ranks=data.FindProperty("ranks");ranks.arraySize=1;ranks.GetArrayElementAtIndex(0).FindPropertyRelative("amount").floatValue=1;
            data.FindProperty("runItemsSetupVersion").intValue=5;
        }
        data.FindProperty("icon").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);
        data.FindProperty("visualPrefab").objectReferenceValue=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(item);return item;
    }
    public static void EnsurePrefab()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        Directory.CreateDirectory(Art);Directory.CreateDirectory("Assets/Prefabs/DrillGame/PassiveItems");
        const string meshPath=Art+"/Jammer Antenna.asset",materialPath=Art+"/Jammer Signal.mat";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if(mesh==null){mesh=StackedAntennaVisual.BuildMesh(1);AssetDatabase.CreateAsset(mesh,meshPath);}
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(material==null){material=new Material(Shader.Find("Drill/PassiveItemLight"));AssetDatabase.CreateAsset(material,materialPath);}
        if(!File.Exists(IconPath))ExportIcon(mesh,material);
        if(File.Exists(PrefabPath))return;
        var root=new GameObject("11 Jammer Antenna");root.SetActive(false);
        try
        {
            var mount=new GameObject("Rear shoulder mounting clamp").transform;mount.SetParent(root.transform,false);mount.localPosition=new Vector3(1.21f,1.08f);mount.localRotation=Quaternion.Euler(0,0,-8);
            var body=new GameObject("Antenna mast and tines").transform;body.SetParent(mount,false);
            var filter=body.gameObject.AddComponent<MeshFilter>();filter.sharedMesh=mesh;
            var renderer=body.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.sortingOrder=5;
            var waves=new LineRenderer[3];
            for(int i=0;i<waves.Length;i++)
            {
                var signal=new GameObject("Short signal wave "+(i+1));signal.transform.SetParent(mount,false);
                var wave=signal.AddComponent<LineRenderer>();wave.sharedMaterial=material;wave.useWorldSpace=false;wave.startWidth=wave.endWidth=.025f;
                wave.sortingOrder=4;wave.numCapVertices=wave.numCornerVertices=0;wave.positionCount=0;wave.enabled=false;waves[i]=wave;
            }
            var generic=root.AddComponent<PassiveItemVisual>();var genericData=new SerializedObject(generic);genericData.FindProperty("itemNumber").intValue=41;genericData.ApplyModifiedPropertiesWithoutUndo();
            var antenna=root.AddComponent<StackedAntennaVisual>();var data=new SerializedObject(antenna);data.FindProperty("mast").objectReferenceValue=filter;
            var array=data.FindProperty("waves");array.arraySize=waves.Length;for(int i=0;i<waves.Length;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=waves[i];data.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(true);PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }
    private static void ExportIcon(Mesh mesh,Material material)
    {
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Camera camera=null;Texture2D pixels=null;
        try
        {
            var subject=new GameObject("Native antenna icon");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(subject,scene);
            subject.AddComponent<MeshFilter>().sharedMesh=mesh;subject.AddComponent<MeshRenderer>().sharedMaterial=material;
            var go=new GameObject("Icon camera");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);camera=go.AddComponent<Camera>();camera.scene=scene;
            camera.orthographic=true;camera.orthographicSize=.75f;camera.aspect=32f/48;camera.backgroundColor=Color.clear;camera.clearFlags=CameraClearFlags.SolidColor;go.transform.position=new Vector3(0,.40625f,-10);
            target=new RenderTexture(32,48,24);camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            pixels=new Texture2D(32,48,TextureFormat.RGBA32,false);pixels.ReadPixels(new Rect(0,0,32,48),0,0);pixels.Apply();File.WriteAllBytes(IconPath,pixels.EncodeToPNG());
        }
        finally
        {
            if(camera!=null)camera.targetTexture=null;RenderTexture.active=null;if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}if(pixels!=null)UnityEngine.Object.DestroyImmediate(pixels);EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.ImportAsset(IconPath,ImportAssetOptions.ForceSynchronousImport);PassiveItemMountsSetup.ImportSprite(IconPath,32);
    }
}
