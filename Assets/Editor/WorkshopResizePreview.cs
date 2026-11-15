using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Renders the live workshop through a resize sequence, including ultrawide sizes.
// Never changes the Editor's window layout or the player's progression.
public static class WorkshopResizePreview
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    public static string Run()
    {
        var menu=Object.FindFirstObjectByType<MetaProgressionMenu>();
        if(!Application.isPlaying||menu==null||!menu.IsOpen||menu.IsTransitioning)throw new InvalidOperationException("Open the workshop first.");
        const string folder="Docs/Previews/Workshop-v5/Resize";Directory.CreateDirectory(folder);
        var layout=menu.GetComponent<MetaUpgradeWindowLayout>();var canvas=menu.GetComponentInParent<Canvas>().rootCanvas;
        var scaler=canvas.GetComponent<CanvasScaler>();var camera=Camera.main;
        var mode=canvas.renderMode;var previousCamera=canvas.worldCamera;float plane=canvas.planeDistance,aspect=camera.aspect;
        var target=camera.targetTexture;var active=RenderTexture.active;
        var economy=Object.FindFirstObjectByType<RockEconomy>();long balance=economy.Progression.Balance;
        var report=new StringBuilder();int passed=0,failed=0;
        try
        {
            foreach(var size in new[]{new Vector2Int(640,360),new Vector2Int(960,440),new Vector2Int(1280,550),new Vector2Int(1600,600),new Vector2Int(960,960),new Vector2Int(540,960),new Vector2Int(1280,720)})
            {
                var rt=new RenderTexture(size.x,size.y,24);rt.Create();
                try
                {
                    camera.targetTexture=rt;camera.aspect=(float)size.x/size.y;
                    canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
                    typeof(CanvasScaler).GetMethod("Handle",Flags).Invoke(scaler,null);Canvas.ForceUpdateCanvases();layout.Invalidate();
                    typeof(MetaUpgradeWindowLayout).GetMethod("RefreshApproved",Flags).Invoke(layout,new object[]{((RectTransform)menu.transform).rect});
                    Canvas.ForceUpdateCanvases();
                    var room=(WorkstationArtLayer)typeof(MetaUpgradeWindowLayout).GetField("illustratedRoom",Flags).GetValue(layout);
                    var uv=(Vector2[])typeof(WorkstationArtLayer).GetField("coordinates",Flags).GetValue(room);
                    var points=(Vector2[])typeof(WorkstationArtLayer).GetField("positions",Flags).GetValue(room);
                    var triangles=(int[])typeof(WorkstationArtLayer).GetField("triangles",Flags).GetValue(room);
                    bool noStretch=true;
                    for(int i=0;i<triangles.Length;i+=3)
                    {
                        int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                        Vector2 p=points[b]-points[a],q=points[c]-points[a],s=uv[b]-uv[a],t=uv[c]-uv[a];
                        if(Mathf.Abs(p.x*q.y-p.y*q.x)>1e-8f&&Mathf.Abs(s.x*t.y-s.y*t.x)<1e-10f)noStretch=false;
                    }
                    bool fits=menu.GetComponentsInChildren<TMP_Text>().All(t=>{t.ForceMeshUpdate();return !t.isTextOverflowing&&!t.isTextTruncated;});
                    string label=size.x+"x"+size.y;bool valid=noStretch&&fits;
                    report.AppendLine((valid?"PASS ":"FAIL ")+label+" resize: no stretched edge pixels, labels fit");if(valid)passed++;else failed++;
                    camera.Render();RenderTexture.active=rt;var image=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);
                    try{image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();File.WriteAllBytes(folder+"/"+label+".png",image.EncodeToPNG());}
                    finally{Object.DestroyImmediate(image);}
                }
                finally{camera.targetTexture=target;RenderTexture.active=active;rt.Release();Object.DestroyImmediate(rt);}
            }
        }
        finally
        {
            camera.targetTexture=target;camera.aspect=aspect;canvas.renderMode=mode;canvas.worldCamera=previousCamera;canvas.planeDistance=plane;RenderTexture.active=active;
            typeof(CanvasScaler).GetMethod("Handle",Flags).Invoke(scaler,null);Canvas.ForceUpdateCanvases();layout.Invalidate();Canvas.ForceUpdateCanvases();
        }
        bool unchanged=balance==economy.Progression.Balance;report.AppendLine((unchanged?"PASS ":"FAIL ")+"Preview leaves wallet unchanged");if(unchanged)passed++;else failed++;
        report.AppendLine("RESULT: "+passed+" passed, "+failed+" failed");File.WriteAllText(folder+"/verification.txt",report.ToString());return report.ToString();
    }
}
