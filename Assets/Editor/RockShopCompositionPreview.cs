using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Captures the real interactive Canvas; never buys anything or writes progression.
public static class RockShopCompositionPreview
{
    private const string Output="Docs/Previews/RockShop-v3";
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
        Directory.CreateDirectory(Output);
        var report=new List<string>();
        var shop=Object.FindFirstObjectByType<RockShopView>();shop.Open();shop.SelectTab(true);
        var sample=shop.Cards.First(c=>c.IsRock&&c.Rock.TypeId==7);shop.SelectCard(sample);
        var layout=shop.GetComponentInChildren<ShopWindowLayout>(true);
        var root=shop.GetComponentInParent<Canvas>().rootCanvas;
        var stage=layout.GetComponentsInChildren<RectTransform>(true).First(r=>r.name=="Workstation Stage");
        var motion=stage.GetComponent<WorkstationMotion>();bool wasEnabled=motion.enabled;motion.enabled=false;
        var source=stage.GetComponentsInChildren<WorkstationArtLayer>();
        var design=new SerializedObject(layout).FindProperty("design").objectReferenceValue as RectTransform;
        var sharedWall=new SerializedObject(layout).FindProperty("cabinBackground").objectReferenceValue as RawImage;
        Check(sharedWall!=null&&sharedWall.texture!=null&&sharedWall.gameObject.activeInHierarchy&&!sharedWall.raycastTarget,"Common textured wall is visible without blocking input",report);
        Check(sharedWall.rectTransform.anchorMin==Vector2.zero&&sharedWall.rectTransform.anchorMax==Vector2.one,"Common wall fills the entire shop Canvas",report);
        Check(!design.Find("Cyan cabin background").gameObject.activeSelf,"Old bright cyan pipe backdrop is disabled",report);
        Check(!design.GetComponent<CrusherPixelPanel>().enabled,"Old opaque design fill does not cover the common wall",report);
        Check(source.Length==9,"Nine cutout layers remain active; the old wall patch is hidden",report);
        Check(stage.Find("Floor")==null,"No cropped floor patch inside workstation",report);
        Check(source.All(l=>l.material.shader.name=="Drill/UI/WorkstationCutout"),"All foreground regions remove old wall pixels through shared alpha",report);
        Check(sharedWall.texture.name=="Geology-Room-Illustrated","The illustrated room backdrop is used throughout the shop",report);
        Check(stage.Find("Cabin Wall")==null,"No separate wall rectangle behind the character",report);
        Check(source.All(l=>l.GetComponent<CanvasRenderer>()!=null&&!l.raycastTarget),"All decoration renders without intercepting clicks",report);
        Check(source.All(l=>l.VertexCount<65000),"Each baked mesh fits UI vertex limit; total="+source.Sum(l=>l.VertexCount),report);
        Check(source.Select(l=>l.mainTexture).Distinct().Count()==1,"Foreground layers share the original illustration texture",report);
        Check(shop.Cards.Where(c=>c.IsRock).All(c=>!c.Rock.RequiredInPool&&!c.Rock.UnlockedByDefault),"Default rocks do not appear in the research carousel",report);
        Check(motion.PartCount==7,"Seven separately animated foreground pieces",report);
        var economy=Object.FindFirstObjectByType<RockEconomy>();long wallet=economy.Progression.Balance;
        var oldMode=root.renderMode;var oldCamera=root.worldCamera;float oldDistance=root.planeDistance;
        var previous=RenderTexture.active;var go=new GameObject("Temporary Rock Shop capture camera");go.hideFlags=HideFlags.HideAndDontSave;
        var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);
        try
        {
            root.renderMode=RenderMode.ScreenSpaceCamera;root.worldCamera=cam;root.planeDistance=10;
            foreach(var size in new[]{new Vector2Int(540,960),new Vector2Int(1080,2400),new Vector2Int(768,1024),new Vector2Int(1920,1080),new Vector2Int(2560,1080),new Vector2Int(800,800)})
            {
                var rt=new RenderTexture(size.x,size.y,24);var tex=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);cam.targetTexture=rt;
                try
                {
                    for(int pass=0;pass<3;pass++){Canvas.ForceUpdateCanvases();layout.Invalidate();Canvas.ForceUpdateCanvases();cam.Render();}
                    RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,size.x,size.y),0,0);tex.Apply();
                    File.WriteAllBytes(Output+"/rock-shop-"+size.x+"x"+size.y+".png",tex.EncodeToPNG());
                    var texts=layout.GetComponentsInChildren<TMP_Text>().Where(t=>t.gameObject.activeInHierarchy).ToArray();
                    foreach(var t in texts)t.ForceMeshUpdate();
                    string overflow=string.Join(",",texts.Where(t=>t.isTextOverflowing).Select(t=>t.name));
                    Check(overflow.Length==0,size+" text overflow: "+(overflow.Length==0?"none":overflow),report);
                    Check(Mathf.Abs(stage.rect.width/stage.rect.height-941f/612)<.001f,size+" illustration aspect preserved",report);
                    var floor=new SerializedObject(layout).FindProperty("cabinFloorExtension").objectReferenceValue as RawImage;
                    Check(floor.enabled&&Mathf.Abs(floor.rectTransform.rect.width-sharedWall.rectTransform.rect.width)<.1f&&floor.rectTransform.rect.height>0,size+" floor spans full Canvas width",report);
                    Check(floor.uvRect.xMin>=-.001f&&floor.uvRect.xMax<=1.001f&&floor.uvRect.yMin>=-.001f&&floor.uvRect.yMax<=1.001f,size+" floor crops uniformly without mirroring",report);
                    var lower=sharedWall.rectTransform.InverseTransformPoint(stage.TransformPoint(new Vector3(stage.rect.xMin,stage.rect.yMin)));
                    var upper=sharedWall.rectTransform.InverseTransformPoint(stage.TransformPoint(new Vector3(stage.rect.xMax,stage.rect.yMax)));
                    Rect bg=sharedWall.rectTransform.rect,uv=sharedWall.uvRect;
                    float leftUV=uv.x+(lower.x-bg.xMin)/bg.width*uv.width;
                    float rightUV=uv.x+(upper.x-bg.xMin)/bg.width*uv.width;
                    float bottomUV=uv.y+(lower.y-bg.yMin)/bg.height*uv.height;
                    Check(Mathf.Abs(leftUV)<.0001f&&Mathf.Abs(rightUV-1)<.0001f&&Mathf.Abs(bottomUV)<.0001f,size+" room wall/floor registered to furniture",report);
                    var group=new SerializedObject(layout);
                    var host=(RectTransform)layout.transform;Rect safe=MenuViewport.SafeRect(host);
                    var corners=new Vector3[4];design.GetWorldCorners(corners);
                    bool fits=corners.All(p=>{var local=host.InverseTransformPoint(p);return local.x>=safe.xMin-.1f&&local.x<=safe.xMax+.1f&&local.y>=safe.yMin-.1f&&local.y<=safe.yMax+.1f;});
                    Check(fits,size+" complete design inside safe bounds",report);
                }
                finally{RenderTexture.active=previous;cam.targetTexture=null;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);}
            }
            // Check every rock's real title and effect text, including the longest.
            int textFailures=0;
            foreach(var card in shop.Cards.Where(c=>c.IsRock))
            {
                shop.SelectCard(card);Canvas.ForceUpdateCanvases();
                foreach(string field in new[]{"selectedName","description","source"})
                {
                    var t=new SerializedObject(shop).FindProperty(field).objectReferenceValue as TMP_Text;t.ForceMeshUpdate();
                    if(t.isTextOverflowing){textFailures++;report.Add("OVERFLOW "+card.Rock.TypeId+" "+field);}
                }
            }
            Check(textFailures==0,"All rock descriptions and titles fit",report);shop.SelectCard(sample);
            var designForSafe=new SerializedObject(layout).FindProperty("design").objectReferenceValue as RectTransform;
            var hostForSafe=(RectTransform)layout.transform;
            var apply=typeof(ShopWindowLayout).GetMethod("RefreshApproved",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach(var test in new[]{new[]{1080f,2400,0,90,1080,2220},new[]{1920f,1080,80,32,1760,1000}})
            {
                Rect safe=MenuViewport.ToLocal(hostForSafe.rect,new Rect(test[2],test[3],test[4],test[5]),new Vector2(test[0],test[1]));
                apply.Invoke(layout,new object[]{safe});Canvas.ForceUpdateCanvases();var corners=new Vector3[4];designForSafe.GetWorldCorners(corners);
                Check(corners.All(p=>{var local=hostForSafe.InverseTransformPoint(p);return local.x>=safe.xMin-.1f&&local.x<=safe.xMax+.1f&&local.y>=safe.yMin-.1f&&local.y<=safe.yMax+.1f;}),"Simulated safe insets "+test[0]+"x"+test[1]+" keep all controls inside",report);
            }
            layout.Invalidate();
            int objects=Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length;
            for(int i=0;i<30;i++){shop.Close();shop.Open();shop.SelectAdjacent(1);shop.SelectCard(sample);}
            Check(objects==Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length,"30 reopen/selection cycles create no UI objects",report);
            var title=new SerializedObject(shop).FindProperty("title").objectReferenceValue as TMP_Text;Vector3 titlePosition=title.transform.position;
            motion.enabled=true;var origins=stage.GetComponentsInChildren<WorkstationArtLayer>().ToDictionary(l=>l,l=>l.rectTransform.anchoredPosition);
            long before=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<10000;i++)motion.Advance(.01f);long allocations=GC.GetAllocatedBytesForCurrentThread()-before;
            Check(allocations==0,"10,000 motion updates allocate "+allocations+" managed bytes",report);
            Check(stage.GetComponentsInChildren<WorkstationArtLayer>().All(l=>Vector2.Distance(origins[l],l.rectTransform.anchoredPosition)<1.3f),"Motion remains bounded",report);
            motion.enabled=false;
            Check(stage.GetComponentsInChildren<WorkstationArtLayer>().All(l=>Vector2.Distance(origins[l],l.rectTransform.anchoredPosition)<.001f),"Disabling motion restores the exact source positions",report);
            Check(title.transform.position==titlePosition,"Decoration does not move controls",report);
            Check(wallet==economy.Progression.Balance,"Viewing and verification preserve wallet",report);
        }
        finally
        {
            root.renderMode=oldMode;root.worldCamera=oldCamera;root.planeDistance=oldDistance;
            RenderTexture.active=previous;Object.DestroyImmediate(go);motion.enabled=wasEnabled;
            Canvas.ForceUpdateCanvases();layout.Invalidate();shop.SelectCard(sample);
        }
        int failures=report.Count(s=>s.StartsWith("FAIL"));report.Add("RESULT: "+(report.Count-failures)+" passed, "+failures+" failed");
        File.WriteAllLines(Output+"/verification.txt",report);return string.Join("\n",report);
    }
    private static void Check(bool value,string label,List<string> report)=>report.Add((value?"PASS ":"FAIL ")+label);
}
