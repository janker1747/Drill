using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Creates editable visual prototypes. Does not grant items or modify their stats.</summary>
public static class PassiveItemMountsSetup
{
    public const string Folder="Assets/Prefabs/DrillGame/PassiveItems";
    public const string Art="Assets/Art/PassiveItems";
    private const string Sheet="Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/DigAssets_Sheet-export.png";
    public static readonly string[] Names={"01 Searchlight","02 Fuel Capsule","03 Auxiliary Engine","04 Cooling Fan","05 Power Conduit","06 Medical Pack","07 Scanner","08 Circuit Array","09 Manipulators","10 Suspension","11 Jammer Antenna"};
    private static Sprite[] sprites;
    private static Sprite bracket,indicator;

    [MenuItem("Drill/Passive items/Preview/Exploration")]
    public static void PreviewExploration()=>Preview(new[]{0,1,5,6});
    [MenuItem("Drill/Passive items/Preview/Heavy machinery")]
    public static void PreviewHeavy()=>Preview(new[]{2,3,8,9});
    [MenuItem("Drill/Passive items/Preview/Support")]
    public static void PreviewSupport()=>Preview(new[]{0,4,5,7});
    [MenuItem("Drill/Passive items/Preview/All ten (stress check)")]
    public static void PreviewAll()=>Preview(Enumerable.Range(0,10).ToArray());
    private static void Preview(int[] selected)
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var root=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>().transform.Find("PassiveItem");
        Undo.RegisterFullObjectHierarchyUndo(root.gameObject,"Preview equipment loadout");
        for(int i=0;i<Names.Length;i++)root.Find(Names[i]).gameObject.SetActive(selected.Contains(i));
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);Selection.activeGameObject=root.gameObject;
    }

    [MenuItem("Drill/Passive items/Create mounted prototypes")]
    public static void Setup()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>();
        if(player==null)throw new InvalidOperationException("Open DrillGame first.");
        Directory.CreateDirectory(Folder+"/Reference");Directory.CreateDirectory(Art);
        var original=player.transform.Find("PassiveItem");
        string backup=Folder+"/Reference/Original PassiveItem.prefab";
        if(!File.Exists(backup))PrefabUtility.SaveAsPrefabAsset(original.gameObject,backup);
        sprites=AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToArray();
        CreateBracket();
        bracket=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"/Mount-Bracket.png");
        indicator=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/SuperUpgrades/Beacon-Signal.png");
        CreateBeamAssets();
        JammerAntennaSetup.EnsurePrefab();
        for(int i=0;i<Names.Length;i++)
        {
            string path=Folder+"/"+Names[i]+".prefab";
            if(File.Exists(path))continue; // Preserve subsequent Inspector edits.
            var root=new GameObject(Names[i]);
            try{Build(root,i);PrefabUtility.SaveAsPrefabAsset(root,path);}
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        // Apply once, leaving future scene and prefab edits intact.
        if(original.Find(Names[0])==null)
        {
            Undo.RegisterFullObjectHierarchyUndo(original.gameObject,"Mount passive item prototypes");
            for(int i=original.childCount-1;i>=0;i--)Undo.DestroyObjectImmediate(original.GetChild(i).gameObject);
            foreach(string name in Names)
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+name+".prefab"),original);
                Undo.RegisterCreatedObjectUndo(instance,"Mount passive item");
            }
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        }
        AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(player.gameObject.scene);
    }

    private static Sprite S(int id)=>sprites.First(x=>x.name.EndsWith("_"+id));
    private static Transform Node(Transform parent,string name,Vector2 position,float angle=0)
    {
        var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=position;t.localRotation=Quaternion.Euler(0,0,angle);return t;
    }
    private static SpriteRenderer Part(Transform parent,string name,Sprite sprite,Vector2 pos,float angle,float scale,int order=4)
    {
        var t=Node(parent,name,pos,angle);t.localScale=Vector3.one*scale;
        var r=t.gameObject.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sortingOrder=order;return r;
    }
    private static void Mount(Transform parent,Vector2 position,float angle=0)=>Part(parent,"Bolted mounting plate",bracket,position,angle,1,3);
    private static SpriteRenderer Lamp(Transform parent,Vector2 pos,Color color)
    {
        var r=Part(parent,"Status diode",indicator,pos,0,.055f,6);r.color=color;return r;
    }
    private static PassiveItemVisual.Joint Joint(Transform t,float swing=0,Vector3 travel=default,float speed=3,bool rotate=false,float phase=0)
        =>new(){target=t,swingDegrees=swing,travel=travel,speed=speed,continuousRotation=rotate,phase=phase};

    private static void Build(GameObject root,int id)
    {
        var t=root.transform;
        var joints=new System.Collections.Generic.List<PassiveItemVisual.Joint>();
        var lights=new System.Collections.Generic.List<SpriteRenderer>();
        Color glow=new(.2f,.9f,1),idle=new(.12f,.35f,.4f);
        MeshRenderer beam=null;SpriteRenderer exhaust=null;
        if(id==0)
        {
            Mount(t,new(-1.03f,.64f),-20);
            var pivot=Node(t,"Shoulder hinge",new(-1.03f,.64f),28);
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"/Searchlight.png");
            if(sprite==null)throw new InvalidOperationException("Import Searchlight.png first.");
            Part(pivot,"Searchlight head and stalk",sprite,new(0,.27f),0,1);
            var origin=Node(pivot,"Light emitter",new(0,.65f));
            // Aim past the left track toward the rocks in front of the drill.
            Vector2 target=new(-1.55f,-2.7f);var direction=target-(Vector2)t.InverseTransformPoint(origin.position);
            origin.rotation=Quaternion.Euler(0,0,Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg-90);
            var filter=origin.gameObject.AddComponent<MeshFilter>();filter.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"/Searchlight Beam.asset");
            beam=origin.gameObject.AddComponent<MeshRenderer>();beam.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Searchlight Beam.mat");beam.sortingOrder=0;
            joints.Add(Joint(pivot,2,speed:1.6f));glow=new(1,.93f,.63f);idle=new(.7f,.63f,.4f);
        }
        if(id==1)
        {
            Mount(t,new(.85f,-.9f),-35);
            var pivot=Node(t,"Angled tank clamp",new(.87f,-.92f),35);
            Part(pivot,"Fuel cell",S(158),Vector2.zero,0,.55f);
            lights.Add(Lamp(pivot,new(0,.15f),new(1,.7f,.15f)));glow=new(1,.83f,.25f);idle=new(.5f,.3f,.1f);
            joints.Add(Joint(pivot,2,speed:2));
        }
        if(id==2)
        {
            Mount(t,new(1.08f,.65f),15);
            var pivot=Node(t,"Engine cradle",new(1.13f,.49f),-12);
            Part(pivot,"Engine housing",S(382),Vector2.zero,0,.55f);
            var catalog=AssetDatabase.LoadAssetAtPath<KatokBonusCatalog>("Assets/Prefabs/DrillGame/Katok Bonuses.asset");
            if(catalog!=null&&catalog.exhaustFrames.Length>0)
                exhaust=Part(pivot,"Nozzle exhaust",catalog.exhaustFrames[0],new(0,-.55f),180,.25f,2);
            joints.Add(Joint(pivot,1,new(0,.018f),16));lights.Add(Lamp(pivot,new(.02f,.14f),glow));
        }
        if(id==3)
        {
            Mount(t,new(-1.3f,.1f));
            var pivot=Node(t,"Fan axle",new(-1.3f,.1f));
            Part(pivot,"Rotor",S(65),Vector2.zero,0,.5f);joints.Add(Joint(pivot,speed:10,rotate:true));
            Part(t,"Axle cap",bracket,new(-1.3f,.1f),0,.32f,5);
        }
        if(id==4)
        {
            Mount(t,new(-.67f,-.91f),-45);
            Part(t,"Conduit follows lower armor",S(603),new(-.67f,-.91f),45,.45f);
            lights.Add(Lamp(t,new(-.64f,-.88f),new(1,.22f,.16f)));glow=new(1,.32f,.15f);idle=new(.4f,.1f,.08f);
        }
        if(id==5)
        {
            Mount(t,new(-.87f,.22f),90);
            Part(t,"Side mounted medical cassette",S(219),new(-.87f,.22f),90,.5f);
            lights.Add(Lamp(t,new(-.72f,.34f),new(.5f,1,.6f)));glow=new(.5f,1,.6f);idle=new(.14f,.35f,.18f);
        }
        if(id==6)
        {
            Mount(t,new(1.18f,.91f),-15);
            Part(t,"Short hinged support",bracket,new(1.32f,.94f),25,.75f,3);
            var pivot=Node(t,"Scanner swivel",new(1.39f,1.02f),-18);
            Part(pivot,"Sensor head",S(97),new(0,.14f),0,.5f);
            lights.Add(Lamp(pivot,new(0,.22f),glow));joints.Add(Joint(pivot,7,speed:1.5f));
        }
        if(id==7)
        {
            Mount(t,new(-.5f,.91f),15);
            var pivot=Node(t,"Circuit gimbal",new(-.5f,.91f),25);
            Part(pivot,"Circuit core",S(249),Vector2.zero,0,.38f);
            for(int i=0;i<4;i++)
            {
                float a=i*90+45;var v=new Vector2(Mathf.Cos(a*Mathf.Deg2Rad),Mathf.Sin(a*Mathf.Deg2Rad))*.16f;
                Part(pivot,"Cooling vane "+(i+1),S(623),v,a-45,.16f);
            }
            lights.Add(Lamp(pivot,Vector2.zero,glow));joints.Add(Joint(pivot,4,speed:2));
        }
        if(id==8)
        {
            for(int side=-1;side<=1;side+=2)
            {
                var pos=new Vector2(side*.77f,-.55f);Mount(t,pos,side*-20);
                var pivot=Node(t,side<0?"Left arm hinge":"Right arm hinge",pos,side*-18);
                Part(pivot,"Folded mechanical arm",S(218),new(side*.11f,-.16f),270,.6f);
                Part(pivot,"Hinge bolt",bracket,Vector2.zero,0,.42f,5);
                joints.Add(Joint(pivot,side*6,speed:4,phase:side>0?Mathf.PI:0));
            }
        }
        if(id==9)
        {
            for(int side=-1;side<=1;side+=2)
            {
                var pos=new Vector2(side*1.08f,-1.03f);Mount(t,pos,side*15);
                var pivot=Node(t,side<0?"Left suspension travel":"Right suspension travel",pos,side*15);
                Part(pivot,"Track shock absorber",S(187),Vector2.zero,90,.5f,2);
                joints.Add(Joint(pivot,1,new(0,.04f),12,phase:side>0?Mathf.PI:0));
            }
        }
        var visual=root.AddComponent<PassiveItemVisual>();var data=new SerializedObject(visual);
        var arr=data.FindProperty("joints");arr.arraySize=joints.Count;
        for(int i=0;i<joints.Count;i++)
        {
            var p=arr.GetArrayElementAtIndex(i);var j=joints[i];
            p.FindPropertyRelative("target").objectReferenceValue=j.target;p.FindPropertyRelative("travel").vector3Value=j.travel;
            p.FindPropertyRelative("swingDegrees").floatValue=j.swingDegrees;p.FindPropertyRelative("speed").floatValue=j.speed;
            p.FindPropertyRelative("phase").floatValue=j.phase;p.FindPropertyRelative("continuousRotation").boolValue=j.continuousRotation;
        }
        arr=data.FindProperty("indicators");arr.arraySize=lights.Count;for(int i=0;i<lights.Count;i++)arr.GetArrayElementAtIndex(i).objectReferenceValue=lights[i];
        data.FindProperty("idleTint").colorValue=idle;data.FindProperty("activeTint").colorValue=glow;
        data.FindProperty("beam").objectReferenceValue=beam;data.FindProperty("exhaust").objectReferenceValue=exhaust;
        if(exhaust!=null)
        {
            var frames=AssetDatabase.LoadAssetAtPath<KatokBonusCatalog>("Assets/Prefabs/DrillGame/Katok Bonuses.asset").exhaustFrames;
            arr=data.FindProperty("exhaustFrames");arr.arraySize=frames.Length;for(int i=0;i<frames.Length;i++)arr.GetArrayElementAtIndex(i).objectReferenceValue=frames[i];
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateBracket()
    {
        string path=Art+"/Mount-Bracket.png";if(File.Exists(path))return;
        var tex=new Texture2D(8,6,TextureFormat.RGBA32,false);var pixels=new Color32[48];
        for(int y=1;y<5;y++)for(int x=0;x<8;x++)pixels[y*8+x]=new(14,17,29,255);
        for(int y=2;y<4;y++)for(int x=1;x<7;x++)pixels[y*8+x]=new(65,76,99,255);
        pixels[2*8+1]=pixels[3*8+6]=new(147,163,183,255);
        tex.SetPixels32(pixels);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);ImportSprite(path,16);
    }
    public static void ImportSprite(string path,int ppu)
    {
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
        importer.spritePixelsPerUnit=ppu;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
    }
    private static void CreateBeamAssets()
    {
        string path=Art+"/Searchlight Beam.asset";
        if(!File.Exists(path))
        {
            var mesh=new Mesh{name="Soft searchlight cone"};
            mesh.vertices=new[]{new Vector3(-.03f,0),new Vector3(.03f,0),new Vector3(-.25f,1.35f),new Vector3(.25f,1.35f),new Vector3(-.5f,2.7f),new Vector3(.5f,2.7f)};
            mesh.colors=new[]{new Color(1,.94f,.7f,.13f),new Color(1,.94f,.7f,.13f),new Color(1,.94f,.7f,.055f),new Color(1,.94f,.7f,.055f),Color.clear,Color.clear};
            mesh.triangles=new[]{0,2,1,1,2,3,2,4,3,3,4,5};mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
        }
        path=Art+"/Searchlight Beam.mat";
        if(!File.Exists(path))AssetDatabase.CreateAsset(new Material(Shader.Find("Drill/PassiveItemLight")),path);
    }
}
