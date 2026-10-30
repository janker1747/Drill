using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Verifies ownership of source pixels, not only whether transforms stay still.
public static class WorkstationSilhouetteVerification
{
    private const string Output="Docs/Previews/WorkstationSilhouettes";
    private static readonly List<string> log=new();
    private static void Check(bool pass,string text)=>log.Add((pass?"PASS ":"FAIL ")+text);
    private sealed class Mesh
    {
        private readonly Vector2[] uv;
        private readonly int[] triangles;
        public Mesh(WorkstationArtLayer layer)
        {
            var so=new SerializedObject(layer);var u=so.FindProperty("coordinates");var t=so.FindProperty("triangles");
            uv=Enumerable.Range(0,u.arraySize).Select(i=>u.GetArrayElementAtIndex(i).vector2Value).ToArray();
            triangles=Enumerable.Range(0,t.arraySize).Select(i=>t.GetArrayElementAtIndex(i).intValue).ToArray();
        }
        private static float Cross(Vector2 a,Vector2 b,Vector2 p)=>(b.x-a.x)*(p.y-a.y)-(b.y-a.y)*(p.x-a.x);
        public bool Contains(Vector2 source)
        {
            var p=new Vector2(source.x/941,1-source.y/1672);
            for(int i=0;i<triangles.Length;i+=3)
            {
                var a=uv[triangles[i]];var b=uv[triangles[i+1]];var c=uv[triangles[i+2]];
                if(Mathf.Abs(Cross(a,b,c))<1e-12f)continue;
                float x=Cross(a,b,p),y=Cross(b,c,p),z=Cross(c,a,p);
                if(x>=-1e-10f&&y>=-1e-10f&&z>=-1e-10f||x<=1e-10f&&y<=1e-10f&&z<=1e-10f)return true;
            }
            return false;
        }
    }
    public static string Run()
    {
        Directory.CreateDirectory(Output);log.Clear();
        var shop=Object.FindFirstObjectByType<RockShopView>(FindObjectsInactive.Include);
        var layout=shop.GetComponentInChildren<ShopWindowLayout>(true);
        var stage=(RectTransform)new SerializedObject(layout).FindProperty("workstationStage").objectReferenceValue;
        var meshes=stage.GetComponentsInChildren<WorkstationArtLayer>(true).ToDictionary(l=>l.name,l=>new Mesh(l));
        var probes=new[]{
            ("Desk Rock 3",new Vector2(842,1428),"reflection below pink rock"),
            ("Desk Rock 3",new Vector2(874,1410),"table beside pink rock"),
            ("Desk Rock 1",new Vector2(740,1426),"shadow below large gray rock"),
            ("Desk Rock 2",new Vector2(795,1448),"shadow below small gray rock"),
            ("Mug",new Vector2(539,1391),"table inside mug handle"),
            ("Geologist",new Vector2(660,1378),"table below boots"),
            ("Lamp",new Vector2(900,1386),"table below lamp base")
        };
        foreach(var probe in probes)
        {
            Check(!meshes[probe.Item1].Contains(probe.Item2),"Moving "+probe.Item1+" excludes "+probe.Item3);
            Check(meshes["Desk"].Contains(probe.Item2),"Stationary table retains "+probe.Item3);
        }
        foreach(var point in new[]{new Vector2(363,1414),new Vector2(380,1408),new Vector2(400,1403),new Vector2(420,1397),new Vector2(435,1393),new Vector2(320,1450)})
        {
            Check(!meshes["Geologist"].Contains(point),"Clean character excludes old desk/chair sliver "+point);
            Check(!meshes["Restored background under moving layers"].Contains(point),"Restored plate does not reintroduce old furniture sliver "+point);
        }
        foreach(var sample in new[]{("Desk Rock 3",new Vector2(840,1400)),("Desk Rock 1",new Vector2(750,1390)),("Desk Rock 2",new Vector2(796,1434)),("Mug",new Vector2(510,1390)),("Clipboard",new Vector2(580,1420))})
            Check(meshes[sample.Item1].Contains(sample.Item2),sample.Item1+" retains its own source pixels");
        Check(!meshes["Geologist"].Contains(new Vector2(470,1170)),"Character excludes stationary monitor pixels");
        Check(!meshes["Geologist"].Contains(new Vector2(610,1220)),"Character excludes wall cable beside boots");
        Check(!meshes["Geologist"].Contains(new Vector2(105,1370)),"Character excludes blue chair behind jacket");
        var layers=stage.GetComponentsInChildren<WorkstationArtLayer>(true);
        Check(layers.First(l=>l.name=="Desk").mainTexture.name=="Animation-Clean-Plate","Table and revealed surfaces share a continuous clean plate");
        Check(layers.First(l=>l.name=="Chair").mainTexture.name=="Approved-Composition","Original chair matches the authored seated pose");
        foreach(var point in new[]{new Vector2(340,1430),new Vector2(348,1430),new Vector2(300,1435),new Vector2(281,1440),new Vector2(320,1442),new Vector2(355,1311),new Vector2(440,1252),new Vector2(667,1364)})
            Check(meshes["Geologist"].Contains(point),"Character retains hip/leg/boot pixel "+point);
        VerifyBodyCoverage(meshes["Geologist"],meshes["Mug"]);
        Capture(stage);
        log.Add("RESULT: "+log.Count(l=>l.StartsWith("PASS"))+" passed, "+log.Count(l=>l.StartsWith("FAIL"))+" failed");
        File.WriteAllLines(Output+"/verification.txt",log);return string.Join("\n",log);
    }
    private static void VerifyBodyCoverage(Mesh character,Mesh mug)
    {
        var source=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try
        {
            source.LoadImage(File.ReadAllBytes(RockShopCompositionSetup.Folder+"Approved-Composition.png"));
            var pixels=source.GetPixels32();int width=source.width,height=source.height;
            var visited=new bool[pixels.Length];var pending=new Stack<Vector2Int>();pending.Push(new Vector2Int(430,1290));
            int skin=0,skinMissing=0;
            while(pending.Count>0)
            {
                var p=pending.Pop();if(p.x<0||p.x>=710||p.y<1120||p.y>=1465)continue;
                int i=(height-1-p.y)*width+p.x;if(visited[i])continue;visited[i]=true;var c=pixels[i];
                if(c.r<=c.g+15||c.g<=c.b+12||c.r<=130)continue;
                skin++;var point=new Vector2(p.x+.5f,p.y+.5f);
                if(!character.Contains(point)&&!mug.Contains(point))skinMissing++;
                pending.Push(p+Vector2Int.up);pending.Push(p+Vector2Int.down);pending.Push(p+Vector2Int.left);pending.Push(p+Vector2Int.right);
            }
            Check(skin>20000&&skinMissing<skin*.001f,"Complete connected leg-skin region: "+(skin-skinMissing)+"/"+skin+" source pixels retained");
            int hip=0,hipMissing=0;
            for(int y=1390;y<1446;y++)for(int x=230;x<358;x++)
            {
                var c=pixels[(height-1-y)*width+x];
                if(c.b>c.r+6||c.b>c.g+6||Mathf.Max(c.r,Mathf.Max(c.g,c.b))<=16)continue;
                hip++;if(!character.Contains(new Vector2(x+.5f,y+.5f)))hipMissing++;
            }
            Check(hip>4000&&hipMissing<hip*.001f,"Complete hip/shorts region: "+(hip-hipMissing)+"/"+hip+" source pixels retained");
        }
        finally{Object.DestroyImmediate(source);}
    }
    private static void Capture(RectTransform stage)
    {
        var cameraGo=new GameObject("Temporary silhouette camera");var camera=cameraGo.AddComponent<Camera>();
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color32(8,24,42,255);
        camera.cullingMask=1<<30;camera.transform.position=new Vector3(0,0,-10);
        var root=new GameObject("Temporary silhouette canvas",typeof(RectTransform),typeof(Canvas));root.layer=30;
        var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
        var clone=Object.Instantiate(stage,root.transform,false);clone.gameObject.SetActive(true);
        foreach(var t in clone.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;
        var rt=new RenderTexture(941,612,24);var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
        var previous=RenderTexture.active;camera.targetTexture=rt;
        try
        {
            MenuViewport.Pin(clone,Vector2.one*.5f,Vector2.one*.5f,Vector2.zero,new Vector2(941,612));
            var motion=clone.GetComponent<WorkstationMotion>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(WorkstationMotion).GetMethod("OnEnable",flags).Invoke(motion,null);motion.enabled=false;
            var so=new SerializedObject(motion);var parts=so.FindProperty("parts");
            var origins=new Dictionary<RectTransform,Vector2>();
            for(int i=0;i<parts.arraySize;i++)
            {
                var p=parts.GetArrayElementAtIndex(i);var target=p.FindPropertyRelative("target").objectReferenceValue as RectTransform;
                origins.Add(target,target.anchoredPosition);
                var companion=p.FindPropertyRelative("companion").objectReferenceValue as RectTransform;
                if(companion!=null)origins.Add(companion,companion.anchoredPosition);
            }
            Action<string> capture=name=>
            {
                Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes(Output+"/"+name+".png",tex.EncodeToPNG());
            };
            capture("rest");
            var seat=clone.Find("Workstation Art/Chair") as RectTransform;
            var person=clone.Find("Workstation Art/Geologist") as RectTransform;
            Vector3 seatingReference=person.InverseTransformPoint(seat.position);
            var seatingParent=person.parent as RectTransform;
            Vector2 initialArtSize=seatingParent.rect.size;
            var stationary=clone.GetComponentsInChildren<WorkstationArtLayer>().Where(l=>!origins.ContainsKey(l.rectTransform)).ToDictionary(l=>l.rectTransform,l=>l.rectTransform.anchoredPosition);
            var shadows=clone.GetComponentsInChildren<WorkstationContactShadow>().ToDictionary(s=>s.rectTransform,s=>s.rectTransform.anchoredPosition);
            // Amplification exists only on this disposable copy, to expose any
            // remaining moving patches which a subtle one-pixel bump conceals.
            for(int i=0;i<parts.arraySize;i++)parts.GetArrayElementAtIndex(i).FindPropertyRelative("height").floatValue*=20;
            so.ApplyModifiedPropertiesWithoutUndo();
            typeof(WorkstationMotion).GetField("elapsed",flags).SetValue(motion,0f);
            typeof(WorkstationMotion).GetField("nextBump",flags).SetValue(motion,0f);
            motion.Advance(.01f);motion.Advance(so.FindProperty("duration").floatValue*.5f);
            capture("lift-stress-x20");
            Check(origins.Count==8&&origins.All(p=>Vector2.Distance(p.Key.anchoredPosition,p.Value)>1),"Seven animated parts and the paired chair lift in the exaggerated preview");
            Check(stationary.All(p=>p.Key.anchoredPosition==p.Value),"Background, table and monitor remain still");
            Check(shadows.Count==6&&shadows.All(p=>p.Key.anchoredPosition==p.Value),"Six soft contact shadows stay on the tabletop");
            Check(clone.GetComponentsInChildren<RectMask2D>().Length==1&&clone.GetComponent<RectMask2D>()!=null,"Only the stationary parent clips the stage");
            // A second rendering removes stationary surfaces completely. Any
            // carried tabletop sliver is visible against this plain backdrop.
            foreach(var r in stationary.Keys)r.gameObject.SetActive(false);
            clone.Find("Workstation Art/Static contact shadows").gameObject.SetActive(false);
            capture("isolated-moving-objects");
            var chair=clone.Find("Workstation Art/Chair") as RectTransform;
            var character=clone.Find("Workstation Art/Geologist") as RectTransform;
            var beforeOffset=origins[chair]-origins[character];
            Check(Vector2.Distance(chair.anchoredPosition-character.anchoredPosition,beforeOffset)<.001f,"Character and chair keep their seating contact at peak lift");
            motion.Advance(so.FindProperty("duration").floatValue*.25f);
            Check(Vector3.Distance(person.InverseTransformPoint(seat.position),seatingReference)<.001f,"Seat and backrest contact survive common rotation");
            clone.sizeDelta*=1.25f;Canvas.ForceUpdateCanvases();motion.Advance(.01f);
            Vector2 resizedArt=seatingParent.rect.size;
            // The authored artwork includes fixed pixel insets, so its actual
            // resize ratio differs from the enclosing stage's 1.25 ratio.
            var resizedReference=new Vector3(seatingReference.x*resizedArt.x/initialArtSize.x,seatingReference.y*resizedArt.y/initialArtSize.y,seatingReference.z);
            Check(Vector3.Distance(person.InverseTransformPoint(seat.position),resizedReference)<.01f,"Seating survives adaptive parent resize while rocking");
            clone.sizeDelta=new Vector2(941,612);Canvas.ForceUpdateCanvases();motion.Advance(.01f);
            long allocated=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<1000;i++)motion.Advance(.01f);
            allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
            Check(allocated==0,"1,000 paired-seat animation updates allocate "+allocated+" managed bytes");
            typeof(WorkstationMotion).GetMethod("OnDisable",flags).Invoke(motion,null);
            Check(origins.All(p=>p.Key.anchoredPosition==p.Value),"Closing restores source poses");
        }
        finally
        {
            RenderTexture.active=previous;camera.targetTexture=null;Object.DestroyImmediate(root);Object.DestroyImmediate(cameraGo);
            Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);
        }
    }
}
