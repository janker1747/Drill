using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Only Rock Shop is migrated. The workshop, hub, catalogs and player saves are untouched.
public static class RockShopCompositionSetup
{
    public const string Folder="Assets/Art/Workstation/RockShop-v3/";
    private const float SourceWidth=941,SourceHeight=1672,CropTop=1060,CropHeight=612;
    private sealed class Shape
    {
        public string name; public Vector2[] points; public float lift,tilt,delay;
        public Shape[] holes=Array.Empty<Shape>();
        public Shape(string n,float[] p,float h=0,float t=0,float d=0,float[] hole=null)
        {
            name=n;points=Enumerable.Range(0,p.Length/2).Select(i=>new Vector2(p[i*2],p[i*2+1])).ToArray();lift=h;tilt=t;delay=d;
            if(hole!=null)holes=new[]{new Shape(n+" interior",hole)};
        }
    }
    private static Shape[] Shapes()
    {
        var shapes=new[]{
        new Shape("Wall Monitor",new float[]{374,1085,581,1085,591,1095,591,1217,582,1228,545,1228,545,1240,561,1241,569,1235,577,1228,597,1228,607,1234,608,1249,594,1259,552,1255,534,1246,530,1230,376,1230,364,1219,364,1096}),
        new Shape("Chair",new float[]{32,1170,378,1170,378,1650,32,1650}),
        new Shape("Desk",new float[]{348,1320,941,1320,941,1672,348,1672}),
        new Shape("Geologist",new float[]{21,1307,24,1277,28,1249,20,1226,26,1205,22,1183,36,1160,59,1144,86,1133,119,1133,135,1136,153,1128,180,1133,205,1147,216,1149,255,1145,279,1149,286,1167,278,1195,269,1216,272,1241,290,1268,296,1297,308,1324,322,1337,349,1315,378,1280,406,1261,430,1251,459,1251,490,1259,527,1266,548,1273,567,1252,586,1242,605,1216,619,1198,640,1194,660,1195,679,1205,686,1221,693,1238,696,1256,697,1274,694,1290,686,1307,680,1316,685,1322,686,1334,684,1349,678,1362,671,1370,653,1371,631,1367,609,1366,566,1363,560,1363,550,1364,540,1365,535,1366,530,1369,525,1368,520,1366,510,1366,505,1366,500,1367,495,1370,490,1374,485,1375,480,1374,475,1373,470,1371,465,1369,460,1371,455,1374,450,1378,445,1384,440,1388,435,1390,430,1391,425,1393,420,1394,415,1395,410,1397,405,1398,400,1400,395,1401,390,1402,385,1404,380,1404,375,1407,370,1408,365,1409,360,1411,358,1413,357,1422,357,1428,352,1433,346,1437,340,1439,330,1443,320,1445,310,1446,300,1445,290,1444,280,1442,270,1439,248,1434,236,1424,225,1416,225,1409,218,1401,214,1395,198,1398,177,1405,159,1401,157,1395,130,1383,128,1365,132,1340,120,1335,100,1323,84,1314,82,1322,77,1331,73,1335,68,1336,65,1332,61,1332,64,1325,56,1327,46,1325,38,1319},.28f,.03f),
        new Shape("Lamp",new float[]{783,1204,790,1203,849,1218,869,1225,877,1232,882,1241,884,1243,894,1244,898,1250,897,1255,904,1256,910,1262,935,1297,939,1305,941,1308,941,1381,895,1381,892,1377,892,1371,894,1364,898,1362,922,1358,931,1358,931,1326,927,1324,923,1319,893,1277,885,1274,880,1269,861,1273,854,1272,764,1247,758,1241,757,1236,759,1229},.18f,.03f,.025f),
        new Shape("Clipboard",new float[]{519,1426,571,1397,577,1397,596,1399,599,1396,610,1396,621,1399,625,1400,626,1403,665,1406,669,1409,669,1414,638,1450,635,1451,519,1436,517,1433,517,1429},.65f,.12f,.04f),
        new Shape("Mug",new float[]{493,1371,499,1367,507,1365,516,1365,525,1367,531,1370,534,1375,534,1381,539,1380,543,1382,547,1386,548,1391,548,1396,545,1401,540,1404,534,1405,533,1409,529,1412,521,1415,506,1415,498,1412,493,1408,491,1402,491,1381,490,1377},.75f,.18f,.055f,new float[]{535,1386,540,1386,543,1389,543,1395,540,1399,535,1400}),
        new Shape("Desk Rock 1",new float[]{749,1353,754,1354,759,1358,766,1360,770,1368,770,1373,776,1380,779,1386,782,1390,785,1397,789,1400,790,1406,788,1411,785,1416,779,1419,772,1421,754,1422,734,1422,718,1419,711,1416,705,1412,701,1407,700,1400,703,1397,706,1396,708,1392,712,1389,714,1384,714,1380,718,1376,725,1371,731,1367,739,1360},1.1f,.3f),
        new Shape("Desk Rock 2",new float[]{796,1419,801,1421,806,1426,810,1429,814,1434,815,1437,813,1441,807,1443,795,1444,785,1442,780,1439,776,1435,777,1432,780,1429,783,1428,788,1424,793,1422},1.25f,.4f,.025f),
        new Shape("Desk Rock 3",new float[]{841,1367,844,1367,850,1371,855,1378,859,1385,863,1391,864,1396,868,1403,870,1407,870,1412,866,1417,861,1420,849,1423,833,1423,821,1420,814,1417,810,1412,808,1409,808,1405,810,1400,812,1396,813,1394,815,1393,819,1387,823,1381,827,1377,832,1373,837,1369},1.2f,.35f,.05f)
        };
        // The monitor cable belongs to the stationary monitor, even where the
        // old broad character region reached it.
        shapes[3].holes=new[]{shapes[0],new Shape("Wall cable clearance",new float[]{530,1185,625,1185,625,1248,620,1256,610,1262,530,1262}),
            new Shape("Table front clearance",new float[]{358,1416,941,1416,941,1672,358,1672})};
        return shapes;
    }

    [MenuItem("Tools/Drill/Apply Approved Rock Shop Composition")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/DrillGame.unity")throw new InvalidOperationException("Open DrillGame first.");
        var shop=Object.FindFirstObjectByType<RockShopView>();
        var layout=Get<ShopWindowLayout>(shop,"layout");var design=Get<RectTransform>(layout,"design");
        var original=Import("Approved-Composition.png");var clean=Import("Animation-Clean-Plate.png");
        var old=design.Find("Workstation Stage");if(old!=null)Object.DestroyImmediate(old.gameObject);
        var stage=Rect("Workstation Stage",design);stage.gameObject.AddComponent<RectMask2D>();
        stage.gameObject.AddComponent<Canvas>();stage.SetSiblingIndex(1);
        stage.sizeDelta=new Vector2(360,360*CropHeight/SourceWidth);
        var artwork=Rect("Workstation Art",stage);artwork.anchorMin=Vector2.zero;artwork.anchorMax=Vector2.one;
        artwork.offsetMin=artwork.offsetMax=Vector2.zero;artwork.localScale=Vector3.one*.96f;artwork.anchoredPosition=new Vector2(0,2);
        var full=new Shape("Full",new float[]{0,CropTop,SourceWidth,CropTop,SourceWidth,SourceHeight,0,SourceHeight});
        var shapes=Shapes();
        var cleanLayer=CreateRestoredRegions(artwork,clean,full,shapes.Where(s=>s.lift>0).ToArray());
        cleanLayer.transform.SetAsFirstSibling();
        var parts=new List<WorkstationMotion.Part>();
        for(int i=0;i<shapes.Length;i++)
        {
            var texture=shapes[i].name=="Desk"?clean:original;
            var layer=CreateLayer(shapes[i].name,artwork,texture,shapes[i],shapes.Skip(i+1).ToArray());
            if(shapes[i].lift>0)parts.Add(new WorkstationMotion.Part{target=layer.rectTransform,height=shapes[i].lift,tilt=shapes[i].tilt,delay=shapes[i].delay});
        }
        SetupContactShadows(artwork);
        BindSeatMotion(stage);
        ApplyForegroundAlpha(stage);
        var animationSlot=Rect("Monitor Screen - Animation Slot",artwork);
        AnchorSource(animationSlot,new Rect(391,1112,164,92));
        var motion=stage.gameObject.AddComponent<WorkstationMotion>();var ms=new SerializedObject(motion);
        var array=ms.FindProperty("parts");array.arraySize=parts.Count;
        for(int i=0;i<parts.Count;i++)
        {
            var p=array.GetArrayElementAtIndex(i);p.FindPropertyRelative("target").objectReferenceValue=parts[i].target;
            p.FindPropertyRelative("height").floatValue=parts[i].height;p.FindPropertyRelative("tilt").floatValue=parts[i].tilt;p.FindPropertyRelative("delay").floatValue=parts[i].delay;
        }
        ms.FindProperty("minimumInterval").floatValue=3.2f;ms.FindProperty("maximumInterval").floatValue=5.5f;ms.ApplyModifiedPropertiesWithoutUndo();
        Ref(layout,"workstationStage",stage);Bool(layout,"approvedComposition",true);
        SetupWall(design,layout);
        var panel=Get<GameObject>(shop,"panel");panel.GetComponent<Image>().color=new Color32(8,29,53,255);
        SetupText(shop);
        layout.Invalidate();
        PrefabUtility.SaveAsPrefabAsset(stage.gameObject,Folder+"RockShop-Stage.prefab");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Debug.Log("Rock Shop: approved source composition, separate atlas regions, adaptive safe-area layout; workshop and economy unchanged.");
    }

    private static Texture2D Import(string name)
    {
        string path=Folder+name;AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var t=(TextureImporter)AssetImporter.GetAtPath(path);t.textureType=TextureImporterType.Default;
        t.mipmapEnabled=false;t.isReadable=false;t.maxTextureSize=2048;t.npotScale=TextureImporterNPOTScale.None;
        t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;t.alphaSource=TextureImporterAlphaSource.None;
        t.textureCompression=TextureImporterCompression.Compressed;t.compressionQuality=100;t.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    // Repair only the atlas meshes. Keep the authored stage, furniture placement,
    // controls, materials and animation parameters intact.
    public static void RepairCharacterContour(RectTransform stage)
    {
        var shapes=Shapes();var art=stage.Find("Workstation Art");
        // Move ownership of the chair pixels back to the chair. Cut table pixels
        // from both the moving character and the static patch underneath her.
        foreach(int i in new[]{1,3})
        {
            var layer=art.Find(shapes[i].name).GetComponent<WorkstationArtLayer>();
            var bounds=Bounds(shapes[i].points);
            var v=new List<Vector2>();var uv=new List<Vector2>();var indices=new List<int>();
            Bake(shapes[i],shapes.Skip(i+1).ToArray(),bounds,v,uv,indices);
            AnchorSource(layer.rectTransform,bounds);
            layer.Configure((Texture2D)layer.mainTexture,v.ToArray(),uv.ToArray(),indices.ToArray());
            EditorUtility.SetDirty(layer);
        }
        var plate=art.Find("Restored background under moving layers").GetComponent<WorkstationArtLayer>();
        var full=new Rect(0,CropTop,SourceWidth,CropHeight);
        var vertices=new List<Vector2>();var coords=new List<Vector2>();var triangles=new List<int>();
        foreach(var part in shapes.Where(s=>s.lift>0))Bake(part,Array.Empty<Shape>(),full,vertices,coords,triangles);
        plate.Configure((Texture2D)plate.mainTexture,vertices.ToArray(),coords.ToArray(),triangles.ToArray());
        EditorUtility.SetDirty(plate);
    }
    public static void RepairExistingMeshes(RectTransform stage)
    {
        var shapes=Shapes();var art=stage.Find("Workstation Art");
        for(int i=0;i<shapes.Length;i++)
        {
            var layer=art.Find(shapes[i].name).GetComponent<WorkstationArtLayer>();
            var bounds=Bounds(shapes[i].points);
            var vertices=new List<Vector2>();var uv=new List<Vector2>();var indices=new List<int>();
            Bake(shapes[i],shapes.Skip(i+1).ToArray(),bounds,vertices,uv,indices);
            AnchorSource(layer.rectTransform,bounds);
            var texture=shapes[i].name=="Desk"?
                AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Animation-Clean-Plate.png"):
                AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Approved-Composition.png");
            layer.Configure(texture,vertices.ToArray(),uv.ToArray(),indices.ToArray());
            EditorUtility.SetDirty(layer);
        }
        var plate=art.Find("Restored background under moving layers").GetComponent<WorkstationArtLayer>();
        var full=new Rect(0,CropTop,SourceWidth,CropHeight);
        var v=new List<Vector2>();var u=new List<Vector2>();var ix=new List<int>();
        foreach(var part in shapes.Where(s=>s.lift>0))Bake(part,Array.Empty<Shape>(),full,v,u,ix);
        plate.Configure((Texture2D)plate.mainTexture,v.ToArray(),u.ToArray(),ix.ToArray());
        EditorUtility.SetDirty(plate);
        SetupContactShadows((RectTransform)art);
        BindSeatMotion(stage);
    }
    private static void ApplyForegroundAlpha(RectTransform stage)
    {
        Import("Foreground-Alpha.png");
        var importer=(TextureImporter)AssetImporter.GetAtPath(Folder+"Foreground-Alpha.png");
        importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=true;importer.SaveAndReimport();
        var alpha=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Foreground-Alpha.png");
        const string path=Folder+"Foreground-Cutout.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material==null){material=new Material(Shader.Find("Drill/UI/WorkstationCutout"));AssetDatabase.CreateAsset(material,path);}
        // A variant inherits its parent's shader and can silently ignore a shader
        // assignment. This material must own the alpha-cutout shader itself.
        material.parent=null;
        material.shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/WorkstationCutout.shader");
        material.SetTexture("_CutoutTex",alpha);EditorUtility.SetDirty(material);
        foreach(var layer in stage.GetComponentsInChildren<WorkstationArtLayer>())layer.material=material;
    }
    private static void BindSeatMotion(RectTransform stage)
    {
        var motion=stage.GetComponent<WorkstationMotion>();if(motion==null)return;
        var so=new SerializedObject(motion);var parts=so.FindProperty("parts");
        for(int i=0;i<parts.arraySize;i++)
        {
            var p=parts.GetArrayElementAtIndex(i);var target=p.FindPropertyRelative("target").objectReferenceValue as RectTransform;
            if(target!=null&&target.name=="Geologist")
                p.FindPropertyRelative("companion").objectReferenceValue=stage.Find("Workstation Art/Chair");
        }
        so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(motion);
    }
    private static void SetupContactShadows(RectTransform art)
    {
        var old=art.Find("Static contact shadows");if(old!=null)Object.DestroyImmediate(old.gameObject);
        var root=Rect("Static contact shadows",art);root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
        root.SetSiblingIndex(art.Find("Desk").GetSiblingIndex()+1);
        var data=new[]{
            new Rect(486,1410,56,11),new Rect(516,1430,130,18),new Rect(697,1415,98,18),
            new Rect(773,1439,46,10),new Rect(806,1417,72,15),new Rect(889,1376,70,11)
        };
        foreach(var bounds in data)
        {
            var r=Rect("Contact shadow",root);AnchorSource(r,bounds);
            var shadow=r.gameObject.AddComponent<WorkstationContactShadow>();shadow.color=new Color32(0,9,24,110);shadow.raycastTarget=false;
        }
    }
    private static T Get<T>(Object obj,string field)where T:Object=>new SerializedObject(obj).FindProperty(field).objectReferenceValue as T;
    private static void Ref(Object obj,string field,Object value){var s=new SerializedObject(obj);s.FindProperty(field).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void Bool(Object obj,string field,bool value){var s=new SerializedObject(obj);s.FindProperty(field).boolValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static RectTransform Rect(string name,Transform parent)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=Vector2.one*.5f;return r;}
    private static void AnchorSource(RectTransform r,Rect bounds)
    {
        r.anchorMin=new Vector2(bounds.xMin/SourceWidth,1-(bounds.yMax-CropTop)/CropHeight);
        r.anchorMax=new Vector2(bounds.xMax/SourceWidth,1-(bounds.yMin-CropTop)/CropHeight);
        r.offsetMin=r.offsetMax=Vector2.zero;
    }
    private static WorkstationArtLayer CreateLayer(string name,Transform parent,Texture2D texture,Shape outer,Shape[] holes)
    {
        var r=Rect(name,parent);Rect bounds=Bounds(outer.points);AnchorSource(r,bounds);
        var vertices=new List<Vector2>();var uv=new List<Vector2>();var indices=new List<int>();
        Bake(outer,holes,bounds,vertices,uv,indices);
        var g=r.gameObject.AddComponent<WorkstationArtLayer>();g.Configure(texture,vertices.ToArray(),uv.ToArray(),indices.ToArray());
        return g;
    }
    private static WorkstationArtLayer CreateRestoredRegions(Transform parent,Texture2D texture,Shape full,Shape[] moving)
    {
        var r=Rect("Restored background under moving layers",parent);Rect bounds=Bounds(full.points);AnchorSource(r,bounds);
        var vertices=new List<Vector2>();var uv=new List<Vector2>();var indices=new List<int>();
        // The plate only fills moving silhouettes, leaving the common Canvas wall
        // visible everywhere else. There is no rectangular workshop backdrop.
        foreach(var part in moving)Bake(part,Array.Empty<Shape>(),bounds,vertices,uv,indices);
        var graphic=r.gameObject.AddComponent<WorkstationArtLayer>();graphic.Configure(texture,vertices.ToArray(),uv.ToArray(),indices.ToArray());
        return graphic;
    }
    private static Rect Bounds(Vector2[] p)=>UnityEngine.Rect.MinMaxRect(Mathf.Max(0,p.Min(x=>x.x)),Mathf.Max(CropTop,p.Min(x=>x.y)),Mathf.Min(SourceWidth,p.Max(x=>x.x)),Mathf.Min(SourceHeight,p.Max(x=>x.y)));
    private struct Edge
    {
        public Vector2 a,b;public Edge(Vector2 p,Vector2 q){a=p;b=q;}
        public float X(float y)=>a.x+(b.x-a.x)*(y-a.y)/(b.y-a.y);
    }
    private struct Span{public Edge left,right;public Span(Edge l,Edge r){left=l;right=r;}}
    private static List<Edge> Edges(Shape p)
    {
        var list=new List<Edge>();
        for(int i=0;i<p.points.Length;i++){var a=p.points[i];var b=p.points[(i+1)%p.points.Length];if(Mathf.Abs(a.y-b.y)>.0001f)list.Add(new Edge(a,b));}
        // Include hole boundaries when finding changes between horizontal bands.
        // FilledSpans performs the actual subtraction, clipping crossing holes.
        foreach(var hole in p.holes)list.AddRange(Edges(hole));
        return list;
    }
    private static List<Span> Spans(List<Edge> edges,float y)
    {
        var hits=edges.Where(e=>y>Mathf.Min(e.a.y,e.b.y)&&y<Mathf.Max(e.a.y,e.b.y)).OrderBy(e=>e.X(y)).ToList();
        var list=new List<Span>();for(int i=0;i+1<hits.Count;i+=2)list.Add(new Span(hits[i],hits[i+1]));return list;
    }
    private static List<Span> SubtractSpans(List<Span> subject,List<Span> cuts,float y)
    {
        cuts=cuts.OrderBy(s=>s.left.X(y)).ToList();var result=new List<Span>();
        foreach(var span in subject)
        {
            Edge left=span.left;float right=span.right.X(y);
            foreach(var cut in cuts)
            {
                if(cut.right.X(y)<=left.X(y)||cut.left.X(y)>=right)continue;
                if(cut.left.X(y)>left.X(y))result.Add(new Span{left=left,right=cut.left});
                if(cut.right.X(y)>left.X(y))left=cut.right;
                if(left.X(y)>=right)break;
            }
            if(left.X(y)<right)result.Add(new Span{left=left,right=span.right});
        }
        return result;
    }
    private static List<Span> FilledSpans(Shape shape,float y)
    {
        var boundary=new List<Edge>();
        for(int i=0;i<shape.points.Length;i++)
        {
            var a=shape.points[i];var b=shape.points[(i+1)%shape.points.Length];
            if(Mathf.Abs(a.y-b.y)>.0001f)boundary.Add(new Edge(a,b));
        }
        var spans=Spans(boundary,y);
        return shape.holes.Length==0?spans:SubtractSpans(spans,shape.holes.SelectMany(h=>FilledSpans(h,y)).ToList(),y);
    }
    // Horizontal trapezoid decomposition handles non-convex silhouettes and their
    // overlaps. It runs once in this editor migration; only baked quads ship.
    private static void Bake(Shape outer,Shape[] holes,Rect bounds,List<Vector2> vertices,List<Vector2> uv,List<int> indices)
    {
        var outerEdges=Edges(outer);var holeEdges=holes.Select(Edges).ToArray();
        var edges=outerEdges.Concat(holeEdges.SelectMany(e=>e)).ToArray();
        var ys=new List<float>{bounds.yMin,bounds.yMax};
        foreach(var e in edges){if(e.a.y>bounds.yMin&&e.a.y<bounds.yMax)ys.Add(e.a.y);if(e.b.y>bounds.yMin&&e.b.y<bounds.yMax)ys.Add(e.b.y);}
        for(int i=0;i<edges.Length;i++)for(int j=i+1;j<edges.Length;j++)
        {
            float low=Mathf.Max(bounds.yMin,Mathf.Max(Mathf.Min(edges[i].a.y,edges[i].b.y),Mathf.Min(edges[j].a.y,edges[j].b.y)));
            float high=Mathf.Min(bounds.yMax,Mathf.Min(Mathf.Max(edges[i].a.y,edges[i].b.y),Mathf.Max(edges[j].a.y,edges[j].b.y)));
            if(high-low<.001f)continue;float d0=edges[i].X(low)-edges[j].X(low),d1=edges[i].X(high)-edges[j].X(high);
            if(d0*d1<0)ys.Add(Mathf.Lerp(low,high,d0/(d0-d1)));
        }
        ys.Sort();
        for(int i=0;i+1<ys.Count;i++)
        {
            float y0=ys[i],y1=ys[i+1];if(y1-y0<.0001f)continue;float mid=(y0+y1)*.5f;
            // A hole can cross an outer boundary. Use actual set subtraction,
            // not odd-even XOR, which would add the hole's outside portion.
            var cuts=holes.SelectMany(h=>FilledSpans(h,mid)).ToList();
            foreach(var span in SubtractSpans(FilledSpans(outer,mid),cuts,mid))
                Quad(span.left,span.right,y0,y1,bounds,vertices,uv,indices);
        }
    }
    private static void Quad(Edge left,Edge right,float y0,float y1,Rect b,List<Vector2> v,List<Vector2> uv,List<int> indices)
    {
        int start=v.Count;var points=new[]{new Vector2(left.X(y0),y0),new Vector2(left.X(y1),y1),new Vector2(right.X(y1),y1),new Vector2(right.X(y0),y0)};
        foreach(var p in points){v.Add(new Vector2((p.x-b.xMin)/b.width,1-(p.y-b.yMin)/b.height));uv.Add(new Vector2(p.x/SourceWidth,1-p.y/SourceHeight));}
        indices.Add(start);indices.Add(start+1);indices.Add(start+2);indices.Add(start);indices.Add(start+2);indices.Add(start+3);
    }
    private static void SetupWall(RectTransform design,ShopWindowLayout layout)
    {
        var old=design.Find("Workstation Wall Extension");if(old!=null)Object.DestroyImmediate(old.gameObject);
        var previous=design.Find("Cyan cabin background");if(previous!=null)previous.gameObject.SetActive(false);
        var oldFrame=design.GetComponent<CrusherPixelPanel>();if(oldFrame!=null)oldFrame.enabled=false;
        var host=(RectTransform)layout.transform;var existing=host.Find("Unified Cabin Background");if(existing!=null)Object.DestroyImmediate(existing.gameObject);
        var wall=Rect("Unified Cabin Background",host);wall.anchorMin=Vector2.zero;wall.anchorMax=Vector2.one;wall.offsetMin=wall.offsetMax=Vector2.zero;wall.SetAsFirstSibling();
        var texture=Import("Room-Backdrop.png");
        var importer=(TextureImporter)AssetImporter.GetAtPath(Folder+"Room-Backdrop.png");
        importer.wrapModeU=TextureWrapMode.Mirror;importer.wrapModeV=TextureWrapMode.Clamp;importer.SaveAndReimport();
        var image=wall.gameObject.AddComponent<RawImage>();image.texture=texture;image.raycastTarget=false;
        var floor=Rect("Full Width Floor",wall);
        var floorImage=floor.gameObject.AddComponent<RawImage>();floorImage.texture=Import("Floor-Wide.png");floorImage.raycastTarget=false;
        Ref(layout,"workstationWall",null);Ref(layout,"cabinBackground",image);
        Ref(layout,"cabinFloorExtension",floorImage);
    }
    private static void SetupText(RockShopView shop)
    {
        var font=DrillUiFont.Load();
        foreach(var text in shop.GetComponentsInChildren<TMP_Text>(true))text.font=font;
        var wallet=Get<TMP_Text>(shop,"shopBalance");wallet.fontSizeMin=6;wallet.fontSizeMax=12;wallet.enableAutoSizing=true;
        var toggle=Get<Toggle>(shop,"included");var label=toggle.GetComponentInChildren<TMP_Text>(true);
        toggle.gameObject.SetActive(false);
        label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;
        label.rectTransform.offsetMin=new Vector2(28,0);label.rectTransform.offsetMax=new Vector2(-4,0);
        label.text="ИСКАТЬ В СЛЕДУЮЩЕМ СКАНЕ";label.fontSizeMin=7;label.fontSizeMax=10;label.enableAutoSizing=true;
        var buy=Get<Button>(shop,"purchaseButton");var rect=(RectTransform)buy.transform;
        rect.anchorMin=new Vector2(0,0);rect.anchorMax=new Vector2(1,0);rect.pivot=Vector2.one*.5f;rect.anchoredPosition=new Vector2(0,39);rect.sizeDelta=new Vector2(-52,26);
        var tr=(RectTransform)toggle.transform;tr.anchoredPosition=new Vector2(0,39);tr.sizeDelta=new Vector2(-52,24);
        var footer=Get<TMP_Text>(shop,"message");
        if(footer!=null){footer.fontSizeMin=7;footer.fontSizeMax=10;footer.enableAutoSizing=true;footer.text="";footer.gameObject.SetActive(false);}
        var layout=Get<ShopWindowLayout>(shop,"layout");var detail=Get<RectTransform>(layout,"detail");
        var summary=detail.Find("Summary divider");if(summary!=null)summary.gameObject.SetActive(false);
        var template=Get<ShopItemCard>(shop,"cardTemplate");Get<Image>(template,"icon").material=null;
    }
}
