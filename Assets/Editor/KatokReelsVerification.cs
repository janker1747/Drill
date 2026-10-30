using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class KatokReelsVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    const string Output="Docs/Previews/KatokBonuses";
    static readonly Stack<IEnumerator> stack=new();static readonly List<string> log=new();static bool running;
    static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,F).GetValue(o);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
    static void Prop(object o,string n,object v)=>o.GetType().GetProperty(n,F).SetValue(o,v);
    static void Call(object o,string n,params object[] v)=>o.GetType().GetMethod(n,F).Invoke(o,v);
    static void Check(bool ok,string text)=>log.Add((ok?"PASS ":"FAIL ")+text);
    public static string Start()
    {
        if(!Application.isPlaying||running)throw new InvalidOperationException("Play Mode in hub required.");
        running=true;log.Clear();stack.Push(Verify());EditorApplication.update+=Tick;return "Reel device checks started";
    }
    static void Tick()
    {
        try
        {
            while(stack.Count>0)
            {
                var e=stack.Peek();if(!e.MoveNext()){stack.Pop();continue;}
                if(e.Current is IEnumerator child){stack.Push(child);continue;}return;
            }
        }
        catch(Exception e){log.Add("FAIL "+e);while(stack.Count>0)(stack.Pop() as IDisposable)?.Dispose();}
        running=false;EditorApplication.update-=Tick;
        log.Add("RESULT: "+log.Count(x=>x.StartsWith("PASS"))+" passed, "+log.Count(x=>x.StartsWith("FAIL"))+" failed");
        File.WriteAllLines(Output+"/ui-verification.txt",log);Debug.Log(log.Last());
    }
    static IEnumerator Wait(float seconds){double end=EditorApplication.timeSinceStartup+seconds;while(EditorApplication.timeSinceStartup<end)yield return null;}
    static bool Fits(RectTransform r,RectTransform host,Rect safe)
    {
        var c=new Vector3[4];r.GetWorldCorners(c);return c.All(v=>{var p=host.InverseTransformPoint(v);return p.x>=safe.xMin-.5f&&p.x<=safe.xMax+.5f&&p.y>=safe.yMin-.5f&&p.y<=safe.yMax+.5f;});
    }
    static bool TextFits(TMP_Text t){t.ForceMeshUpdate();return !t.isTextOverflowing&&!t.isTextTruncated;}
    static IEnumerator Verify()
    {
        string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");bool background=Application.runInBackground;float time=Time.timeScale;
        Application.runInBackground=true;
        var wt=AppDomain.CurrentDomain.GetAssemblies().First(a=>a.GetName().Name=="UnityEditor.DeviceSimulatorModule").GetType("UnityEditor.DeviceSimulation.SimulatorWindow");
        var window=EditorWindow.GetWindow(wt);var main=wt.GetProperty("main",F).GetValue(window);var device=main.GetType().GetProperty("deviceIndex",F);int oldDevice=(int)device.GetValue(main);
        var screen=main.GetType().GetProperty("ScreenSimulation",F).GetValue(main);var oldOrientation=screen.GetType().GetProperty("orientation",F).GetValue(screen);
        GameObject holder=null;
        using(var f=new KatokBonusesVerification.Fixture())
        try
        {
            f.B.enabled=false;f.S.enabled=false;Time.timeScale=0;
            f.Config.pairChance=.35f;f.Config.tripleChance=.05f;f.Config.missChanceIncrease=.15f;
            for(int i=0;i<7;i++)f.B.Run.Grant((KatokBonusKind)i,2,f.Config.maximumRocketsPerSalvo);
            var source=Object.FindFirstObjectByType<KatokReelsView>();
            holder=new GameObject("Reel UI fixture",typeof(RectTransform));holder.SetActive(false);holder.transform.SetParent(source.transform.parent,false);
            var hr=(RectTransform)holder.transform;hr.anchorMin=Vector2.zero;hr.anchorMax=Vector2.one;hr.offsetMin=hr.offsetMax=Vector2.zero;
            var clone=Object.Instantiate(source.gameObject,holder.transform,false);var view=clone.GetComponent<KatokReelsView>();Set(view,"source",f.B);Set(view,"statuses",f.S);holder.SetActive(true);
            var cabinet=Get<RectTransform>(view,"cabinet");var tooltip=Get<RectTransform>(view,"tooltip");
            var reels=Get<KatokReelsView.Reel[]>(view,"reels");var badges=Get<KatokReelsView.Badge[]>(view,"badges");
            var masks=reels.Select(r=>r.window.anchoredPosition).ToArray();
            Prop(f.B,"IsSpinning",false);Call(view,"LateUpdate");Check(!cabinet.gameObject.activeSelf&&!tooltip.gameObject.activeSelf,"Reels and explanation are hidden between milestones");
            foreach(int index in new[]{3,0,5,10})
            {
                device.SetValue(main,index);window.Focus();yield return Wait(.35f);screen=main.GetType().GetProperty("ScreenSimulation",F).GetValue(main);
                foreach(var direction in new[]{ScreenOrientation.Portrait,ScreenOrientation.LandscapeLeft})
                {
                    screen.GetType().GetProperty("orientation",F).SetValue(screen,direction);window.Focus();yield return Wait(.35f);
                    string tag=index+"-"+direction+"-"+Screen.width+"x"+Screen.height;
                    Prop(f.B,"IsSpinning",true);Prop(f.B,"SpinElapsed",0f);Call(view,"Dirty");Call(view,"LateUpdate");
                    var edge=new Vector3[4];cabinet.GetWorldCorners(edge);var host=(RectTransform)view.transform;
                    Check(edge.All(v=>host.InverseTransformPoint(v).x<=host.rect.xMin+.5f),tag+" cabinet begins completely beyond left screen edge");
                    Prop(f.B,"SpinElapsed",f.Config.entranceSeconds+f.Config.spinSeconds+.6f);Call(view,"Dirty");Call(view,"LateUpdate");
                    var safe=MenuViewport.SafeRect(host);
                    Check(Fits(cabinet,host,safe),tag+" complete cabinet fits safe area");
                    Check(Mathf.Abs(cabinet.localScale.x-cabinet.localScale.y)<.0001f,tag+" reel geometry keeps aspect");
                    f.S.ApplyRocket(KatokBonusKind.Slime,1);Call(view,"LateUpdate");var statusPanel=Get<RectTransform>(view,"statusPanel");
                    var statusLabel=Get<TMP_Text>(view,"statusText");
                    Check(statusPanel.gameObject.activeSelf&&Fits(statusPanel,host,safe)&&TextFits(statusLabel),tag+" hostile status fits within safe area");
                    Prop(f.B,"IsSpinning",false);Call(view,"LateUpdate");
                    Check(statusPanel.gameObject.activeSelf&&!cabinet.gameObject.activeSelf,tag+" hostile status remains visible after reels hide");
                    f.S.Clear();Prop(f.B,"IsSpinning",true);Call(view,"Dirty");Call(view,"LateUpdate");
                    var bad=new List<string>();
                    for(int i=0;i<7;i++)
                    {
                        Call(view,"ShowBadge",i);Call(view,"LateUpdate");
                        foreach(var t in tooltip.GetComponentsInChildren<TMP_Text>())if(!TextFits(t))bad.Add(i+"/"+t.name);
                    }
                    Check(bad.Count==0,tag+" all seven enhanced descriptions fit "+string.Join(",",bad));
                    Check(Fits(tooltip,host,safe),tag+" explanation stays on screen");
                    var ranks=Get<int[]>(f.B.Run,"ranks");ranks[0]=0;Prop(f.B.Run,"FailureStreak",4);f.Config.missChanceIncrease=.15f;
                    Prop(f.B.Run,"ResultRank",0);Call(view,"Dirty");Call(view,"LateUpdate");
                    Check(tooltip.GetComponentsInChildren<TMP_Text>().All(TextFits)&&Get<TMP_Text>(view,"tooltipDescription").text.Contains("100%"),tag+" guaranteed-next-spin explanation fits");
                    f.B.Run.Grant(KatokBonusKind.Motor,2);Prop(f.B.Run,"FailureStreak",0);Call(view,"Dirty");
                    tooltip.GetWorldCorners(edge);var lower=host.InverseTransformPoint(edge[0]);
                    Check(lower.y>safe.center.y+safe.height*.08f,tag+" result explanation leaves central gameplay clear");
                    for(int i=0;i<3;i++)f.B.Run.Result[i]=KatokBonusKind.Ice;
                    Prop(f.B,"IsSpinning",true);Prop(f.B,"SpinElapsed",f.Config.entranceSeconds+.4f);Call(view,"Dirty");Call(view,"LateUpdate");
                    var positions=reels.Select(r=>r.symbols[1].rectTransform.anchoredPosition).ToArray();
                    Prop(f.B,"SpinElapsed",f.Config.entranceSeconds+.7f);Call(view,"LateUpdate");
                    Check(reels.Select((r,i)=>r.window.anchoredPosition==masks[i]).All(x=>x)&&reels.Select((r,i)=>r.symbols[1].rectTransform.anchoredPosition!=positions[i]).Any(x=>x),tag+" symbols move inside stationary masks");
                    Prop(f.B.Run,"ResultKind",KatokBonusKind.Ice);Prop(f.B.Run,"ResultRank",2);Prop(f.B.Run,"ResultChanged",true);
                    Prop(f.B,"SpinElapsed",f.Config.entranceSeconds+f.Config.spinSeconds+.1f);Call(view,"Dirty");Call(view,"LateUpdate");
                    Check(reels.All(r=>r.symbols[1].sprite==f.Config.Get(KatokBonusKind.Ice).icon),tag+" three final symbols match awarded bonus");
                    Check(tooltip.GetComponentsInChildren<TMP_Text>().All(TextFits),tag+" enhanced result text fits");
                    Canvas.ForceUpdateCanvases();var accent=view.GetComponentInChildren<KatokReelsImpactGraphic>();var mesh=accent.canvasRenderer.GetMesh();
                    Check(mesh!=null&&mesh.vertexCount>0&&!accent.raycastTarget,tag+" pixel impact renders using a reusable non-blocking mesh");
                    yield return Wait(.15f);
                    typeof(MenuDeviceVerification).GetMethod("CaptureSimulator",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{window,Output+"/reels-"+tag+".png"});
                    Prop(f.B,"SpinElapsed",f.B.PresentationSeconds-.001f);Call(view,"LateUpdate");tooltip.GetWorldCorners(edge);
                    Check(edge.All(v=>host.InverseTransformPoint(v).x<=host.rect.xMin+.5f),tag+" explanation and cabinet slide fully offscreen on exit");
                    Prop(f.B,"IsSpinning",false);Call(view,"Dirty");Call(view,"LateUpdate");
                }
            }
            Check(save==PlayerPrefs.GetString("Drill.RockEconomy.v1",""),"Device previews preserve real save");
        }
        finally
        {
            if(holder!=null)Object.DestroyImmediate(holder);
            device.SetValue(main,oldDevice);screen=main.GetType().GetProperty("ScreenSimulation",F).GetValue(main);screen.GetType().GetProperty("orientation",F).SetValue(screen,oldOrientation);
            Application.runInBackground=background;Time.timeScale=time;
        }
    }
}
