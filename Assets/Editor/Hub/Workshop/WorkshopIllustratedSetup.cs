using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Packs production artwork once. Runtime only loads the resulting atlas.
public static class WorkshopIllustratedSetup
{
    public const string Folder="Assets/Art/Workstation/Workshop-v5/";
    public const string Sources="Docs/ArtSources/Workshop-v5/";
    public const string AtlasPath=Folder+"Workshop-Atlas.png";
    [Serializable] public sealed class AtlasData
    {
        public int width,height;
        public Rect room,mechanic,questionFace;
        public Vector2 roomSize,mechanicSize;
    }

    [MenuItem("Tools/Drill/Apply Illustrated Workshop")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var scene=EditorSceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/DrillGame.unity")throw new InvalidOperationException("Open DrillGame first.");
        var manifest=BuildAtlas();
        WorkshopPixelSetup.Run();
        var menu=Object.FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);
        var layout=menu.GetComponent<MetaUpgradeWindowLayout>();var view=menu.GetComponent<WorkshopUpgradePresentation>();
        var loader=Object.FindFirstObjectByType<DeferredWorkstationArt>();
        if(loader==null)throw new InvalidOperationException("Deferred artwork loader is required.");
        Undo.RegisterFullObjectHierarchyUndo(menu.gameObject,"Illustrated workshop");Undo.RecordObject(loader,"Workshop atlas binding");
        var layoutData=new SerializedObject(layout);
        var design=(RectTransform)layoutData.FindProperty("design").objectReferenceValue;
        var stage=(RectTransform)layoutData.FindProperty("workstationStage").objectReferenceValue;
        var surroundRect=menu.transform.Find("Workshop Room Surround") as RectTransform;
        if(surroundRect==null)surroundRect=Rect("Workshop Room Surround",menu.transform);
        Stretch(surroundRect);surroundRect.SetAsFirstSibling();
        if(surroundRect.GetComponent<CanvasRenderer>()==null)surroundRect.gameObject.AddComponent<CanvasRenderer>();
        var surround=surroundRect.GetComponent<WorkshopRoomSurround>()??surroundRect.gameObject.AddComponent<WorkshopRoomSurround>();
        surround.SetAtlas(null);surround.SetAllDirty();layoutData.FindProperty("roomSurround").objectReferenceValue=surround;
        var illustrated=menu.transform.Find("Illustrated Workshop Room") as RectTransform;
        if(illustrated==null)illustrated=Rect("Illustrated Workshop Room",menu.transform);
        Stretch(illustrated);illustrated.SetSiblingIndex(1);
        var backdrop=illustrated.GetComponent<WorkstationArtLayer>()??illustrated.gameObject.AddComponent<WorkstationArtLayer>();
        backdrop.SetAtlas(null);backdrop.raycastTarget=false;
        surround.Configure(manifest.room,backdrop);
        layoutData.FindProperty("illustratedRoom").objectReferenceValue=backdrop;
        layoutData.FindProperty("illustratedRegion").rectValue=manifest.room;
        layoutData.FindProperty("illustratedAspect").floatValue=manifest.roomSize.y/manifest.roomSize.x;
        layoutData.ApplyModifiedPropertiesWithoutUndo();
        var oldRoom=menu.transform.Find("Workshop Room");if(oldRoom!=null)oldRoom.gameObject.SetActive(false);
        menu.GetComponent<Image>().color=new Color32(65,54,67,255);
        var mechanic=(RectTransform)stage.Find("Mechanic");
        var viewData=new SerializedObject(view);
        var indicator=(Image)viewData.FindProperty("moduleIndicator").objectReferenceValue;
        if(indicator!=null)
        {
            indicator.transform.SetParent(stage,false);
            Pin(indicator.rectTransform,new Vector2(.40f,.30f),new Vector2(.40f,.30f));indicator.rectTransform.sizeDelta=new Vector2(6,4);
        }
        var motion=stage.GetComponent<WorkstationMotion>();if(motion!=null)motion.enabled=false;
        foreach(Transform child in stage)
            if(child!=mechanic&&(indicator==null||child!=indicator.transform)&&child.name!="Mechanic contact shadow")child.gameObject.SetActive(false);
        mechanic.gameObject.SetActive(true);
        float height=.85f,width=height*(742f/941)*(manifest.mechanicSize.x/manifest.mechanicSize.y);
        Pin(mechanic,new Vector2(.78f-width*.5f,.05f),new Vector2(.78f+width*.5f,.05f+height));
        var actor=mechanic.GetComponent<RawImage>();actor.texture=null;actor.uvRect=manifest.mechanic;actor.color=Color.white;actor.raycastTarget=false;
        var shadowRect=stage.Find("Mechanic contact shadow") as RectTransform??Rect("Mechanic contact shadow",stage);
        Pin(shadowRect,new Vector2(.65f,.025f),new Vector2(.91f,.075f));shadowRect.SetSiblingIndex(mechanic.GetSiblingIndex());
        var shadow=shadowRect.GetComponent<WorkstationContactShadow>()??shadowRect.gameObject.AddComponent<WorkstationContactShadow>();
        shadow.color=new Color(0.12f,.09f,.13f,.55f);shadow.raycastTarget=false;
        foreach(var text in menu.GetComponentsInChildren<TMP_Text>(true))
        {
            if(text.name=="Purchase Hint")text.color=new Color32(177,174,151,255);
            else if(text.name=="Amount"&&text.transform.parent.name=="Price"&&text.transform.parent.parent.name=="Purchase")text.color=new Color32(29,26,32,255);
        }
        var divider=design.Find("Upgrade Monitor/Divider").GetComponent<Image>();divider.color=new Color32(139,143,103,255);
        BindAtlas(loader,backdrop,actor,surround);
        layout.Invalidate();view.Refresh(false);
        foreach(var component in menu.GetComponentsInChildren<Component>(true))if(component!=null)EditorUtility.SetDirty(component);
        EditorUtility.SetDirty(loader);EditorSceneManager.MarkSceneDirty(scene);AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        WorkshopMechanicSetup.Run();
        Debug.Log("Illustrated workshop saved: one "+manifest.width+"x"+manifest.height+" atlas, two deferred regions, new mechanic and coordinated pixel UI.");
    }

    public static AtlasData BuildAtlas()
    {
        Directory.CreateDirectory(Folder);
        var room=Load(Sources+"Room-source.png");var original=Load(Sources+"Mechanic-source.png");
        var mechanic=Trim(original);var atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);
        Texture2D face=null;
        try
        {
            var facePath=Sources+"Mechanic-question-face.png";
            if(File.Exists(facePath))
            {
                var full=Load(facePath);face=new Texture2D(320,240,TextureFormat.RGBA32,false);
                for(int y=0;y<face.height;y++)for(int x=0;x<face.width;x++)face.SetPixel(x,y,full.GetPixelBilinear((x+.5f)/face.width,(y+.5f)/face.height));
                face.Apply();Object.DestroyImmediate(full);
            }
            var regions=atlas.PackTextures(face!=null?new[]{room,mechanic,face}:new[]{room,mechanic},8,2048,false);
            File.WriteAllBytes(AtlasPath,atlas.EncodeToPNG());
            var data=new AtlasData{width=atlas.width,height=atlas.height,room=Inset(regions[0],.5f/atlas.width,.5f/atlas.height),
                mechanic=regions[1],questionFace=face!=null?Inset(regions[2],.5f/atlas.width,.5f/atlas.height):default,
                roomSize=new Vector2(room.width,room.height),mechanicSize=new Vector2(mechanic.width,mechanic.height)};
            File.WriteAllText(Folder+"Workshop-Atlas.json",JsonUtility.ToJson(data,true));
            AssetDatabase.ImportAsset(AtlasPath,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(AtlasPath);
            importer.textureType=TextureImporterType.Default;importer.alphaSource=TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.isReadable=false;
            importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;
            importer.npotScale=TextureImporterNPOTScale.None;importer.maxTextureSize=2048;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.compressionQuality=100;importer.SaveAndReimport();
            return data;
        }
        finally{Object.DestroyImmediate(room);Object.DestroyImmediate(original);Object.DestroyImmediate(mechanic);Object.DestroyImmediate(atlas);if(face!=null)Object.DestroyImmediate(face);}
    }
    private static Texture2D Load(string path)
    {var t=new Texture2D(2,2,TextureFormat.RGBA32,false);if(!t.LoadImage(File.ReadAllBytes(path)))throw new InvalidOperationException("Cannot load "+path);return t;}
    private static Texture2D Trim(Texture2D source)
    {
        var pixels=source.GetPixels32();int left=source.width,right=0,bottom=source.height,top=0;
        for(int y=0;y<source.height;y++)for(int x=0;x<source.width;x++)if(pixels[y*source.width+x].a>8)
        {left=Mathf.Min(left,x);right=Mathf.Max(right,x+1);bottom=Mathf.Min(bottom,y);top=Mathf.Max(top,y+1);}
        left=Mathf.Max(0,left-4);right=Mathf.Min(source.width,right+4);bottom=Mathf.Max(0,bottom-4);top=Mathf.Min(source.height,top+4);
        if(right<=left||top<=bottom)throw new InvalidOperationException("Empty mechanic sprite.");
        var result=new Texture2D(right-left,top-bottom,TextureFormat.RGBA32,false);
        result.SetPixels(source.GetPixels(left,bottom,result.width,result.height));result.Apply();return result;
    }
    private static void BindAtlas(DeferredWorkstationArt loader,WorkstationArtLayer room,RawImage actor,WorkshopRoomSurround surround)
    {
        var settings=AddressableAssetSettingsDefaultObject.GetSettings(true);var group=settings.FindGroup("Drill Workshop Art");
        if(group==null)throw new InvalidOperationException("Workshop Addressables group missing.");
        foreach(var old in group.entries.ToArray())
            if(AssetDatabase.GUIDToAssetPath(old.guid).StartsWith("Assets/Art/Workstation/Workshop-v4/"))settings.RemoveAssetEntry(old.guid);
        string guid=AssetDatabase.AssetPathToGUID(AtlasPath);var entry=settings.CreateOrMoveEntry(guid,group);entry.address=guid;
        var data=new SerializedObject(loader);var array=data.FindProperty("bindings");
        var keep=new List<DeferredWorkstationArt.Binding>();
        for(int i=0;i<array.arraySize;i++)
        {
            var b=array.GetArrayElementAtIndex(i);if(b.FindPropertyRelative("group").stringValue=="workshop")continue;
            keep.Add(new DeferredWorkstationArt.Binding{target=(Graphic)b.FindPropertyRelative("target").objectReferenceValue,
                address=b.FindPropertyRelative("address").stringValue,group=b.FindPropertyRelative("group").stringValue,cutout=b.FindPropertyRelative("cutout").boolValue});
        }
        keep.Add(new DeferredWorkstationArt.Binding{target=room,address=guid,group="workshop"});
        keep.Add(new DeferredWorkstationArt.Binding{target=actor,address=guid,group="workshop"});
        keep.Add(new DeferredWorkstationArt.Binding{target=surround,address=guid,group="workshop"});
        array.arraySize=keep.Count;
        for(int i=0;i<keep.Count;i++)
        {
            var b=array.GetArrayElementAtIndex(i);b.FindPropertyRelative("target").objectReferenceValue=keep[i].target;
            b.FindPropertyRelative("address").stringValue=keep[i].address;b.FindPropertyRelative("group").stringValue=keep[i].group;b.FindPropertyRelative("cutout").boolValue=keep[i].cutout;
        }
        data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(group);EditorUtility.SetDirty(settings);
    }
    private static Rect Inset(Rect r,float x,float y)=>new Rect(r.x+x,r.y+y,r.width-x*2,r.height-y*2);
    private static RectTransform Rect(string name,Transform parent){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.gameObject.layer=5;return r;}
    private static void Pin(RectTransform r,Vector2 min,Vector2 max){r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;}
    private static void Stretch(RectTransform r)=>Pin(r,Vector2.zero,Vector2.one);
}
