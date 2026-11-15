using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class RunDepthVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static readonly List<string> log=new();
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
    static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,F).GetValue(o);
    static void Prop(object o,string n,object v)=>o.GetType().GetProperty(n,F).SetValue(o,v);
    static void Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,F).Invoke(o,args);
    static void Check(bool ok,string label)=>log.Add((ok?"PASS ":"FAIL ")+label);
    static bool Near(float a,float b)=>Mathf.Abs(a-b)<.005f;
    static Sequence Step(KatokBonusesVerification.Fixture f,Vector2Int direction)
    {f.P.RecoverMoves(10);if(!f.M.TryMove(direction))throw new Exception("Rejected test step "+direction);var s=Get<Sequence>(f.M,"moveSequence");s.SetUpdate(UpdateType.Manual);return s;}
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Play Mode in hub required.");
        log.Clear();float time=Time.timeScale;string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");
        var main=Object.FindFirstObjectByType<PlayerSystem>();int health=main.CurrentHealth;
        var catalog=AssetDatabase.LoadAssetAtPath<KatokBonusCatalog>(KatokBonusesSetup.ConfigPath);
        try
        {
            float[] expected={400,500,700,900,1000,1500,1700,2000,2500,2700,3000,3500,3700,4000};
            Check(expected.Select((v,i)=>Near(catalog.MilestoneAt(i),v)).All(x=>x),"Opening milestones through 1000m, then repeating +500/+200/+300m");
            bool boundaries=true;
            for(int i=0;i<expected.Length;i++)boundaries&=catalog.MilestonesReached(expected[i]-.01f)==i&&catalog.MilestonesReached(expected[i])==i+1;
            Check(boundaries,"Every opening and regular boundary triggers exactly at its depth");
            Check(catalog.MilestonesReached(0)==0&&catalog.MilestonesReached(-1)==0&&catalog.MilestonesReached(float.NaN)==0&&catalog.MilestonesReached(float.PositiveInfinity)==0,"Invalid depth never creates spurious rewards");
            var run=new KatokBonusRun(42);run.ObserveDepth(3500,catalog);
            Check(run.Pending==12,"A frame skipping several thresholds queues all twelve rewards through 3500m");
            bool ordered=true;
            for(int i=0;i<12;i++){ordered&=Near(catalog.MilestoneAt(run.CompletedMilestones),expected[i]);run.Roll(catalog);ordered&=run.Resolve()&&!run.Resolve();}
            Check(ordered&&run.Pending==0&&run.CompletedMilestones==12,"Skipped milestones resolve once each in chronological order");
            run.ObserveDepth(300,catalog);run.ObserveDepth(3500,catalog);Check(run.Pending==0,"Backtracking and repeated depth notifications never repeat an awarded spin");
            run.ObserveDepth(4000,catalog);Check(run.Pending==2,"The next cycle reaches 3700m and 4000m without skipping either reward");
            long allocated=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<10000;i++)run.ObserveDepth(i,catalog);
            long bytes=GC.GetAllocatedBytesForCurrentThread()-allocated;Check(bytes==0,"10,000 schedule observations allocate "+bytes+" bytes");
            var edited=Object.Instantiate(catalog);
            try
            {
                edited.openingMilestones=new[]{float.NaN,400f,400f,300f,-1f,500f,float.PositiveInfinity,900f};edited.repeatingIntervals=Array.Empty<float>();
                Check(edited.MilestonesReached(900)==3&&Near(edited.MilestoneAt(3),1000),"Malformed Inspector entries are skipped consistently by the label and scheduler");
                edited.openingMilestones=Array.Empty<float>();Check(edited.MilestonesReached(999)==0&&Near(edited.MilestoneAt(0),1000),"An empty opening sequence retains configurable uniform spacing");
            }
            finally{Object.DestroyImmediate(edited);}
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.B.enabled=false;f.M.enabled=true;var sequence=Step(f,Vector2Int.right);
                DOTween.ManualUpdate(.04f,.04f);Call(f.P,"UpdateDepth");float partial=f.P.MaximumDepth;
                Check(partial>0&&partial<3,"Horizontal depth grows smoothly during an open rightward step");
                sequence.Complete(true);Check(Near(f.P.MaximumDepth,3),"A completed rightward cell awards exactly 3m");
                for(int i=0;i<100;i++)Call(f.P,"UpdateDepth");Check(Near(f.P.MaximumDepth,3),"LateUpdate cannot count a completed horizontal cell again");
                Step(f,Vector2Int.left).Complete(true);Check(Near(f.P.MaximumDepth,6),"A leftward move, including an already cleared cell, also awards 3m");
                Step(f,Vector2Int.down).Complete(true);Check(Near(f.P.MaximumDepth,9),"New vertical depth adds to horizontal progress");
                Step(f,Vector2Int.up).Complete(true);Step(f,Vector2Int.down).Complete(true);Check(Near(f.P.MaximumDepth,9),"Moving upward and returning to the previous vertical maximum do not farm depth");
                sequence=Step(f,Vector2Int.right);Set(f.M,"stepDrilledRock",true);Set(f.M,"stepHitRock",true);sequence.Complete(true);
                Check(Near(f.P.MaximumDepth,12),"Successful horizontal drilling uses the same progress completion as movement");
                sequence=Step(f,Vector2Int.left);Set(f.M,"stepBlocked",true);Set(f.M,"stepDrilledRock",false);Call(f.M,"PlayReboundAnimation");sequence=Get<Sequence>(f.M,"moveSequence");sequence.SetUpdate(UpdateType.Manual);
                DOTween.ManualUpdate(.05f,.05f);Call(f.P,"UpdateDepth");sequence.Complete(true);
                Check(Near(f.P.MaximumDepth,12),"A surviving-rock rebound awards no partial or completed depth");
                Prop(f.P,"IsHubLaunching",true);f.P.RefreshCompletedStepDepth(Vector3.zero,Vector3.right*3);
                Check(Near(f.P.MaximumDepth,12),"Free hub departure does not contribute horizontal depth");
                Call(f.P,"CompleteRunStart",true);Check(f.P.MaximumDepth==0&&Get<float>(f.P,"horizontalDepth")==0&&Get<float>(f.P,"verticalDepth")==0,"Departure resets both progress components for the new run");
                int moves=f.P.CurrentMoves;sequence=Step(f,Vector2Int.right);moves=f.P.CurrentMoves;
                Set(f.M,"dashDirection",Vector2Int.right);Set(f.M,"dashStepsRemaining",2);sequence.Complete(true);
                Get<Sequence>(f.M,"moveSequence").Complete(true);Get<Sequence>(f.M,"moveSequence").Complete(true);
                Check(Near(f.P.MaximumDepth,9)&&f.P.CurrentMoves==moves,"Each horizontal dash cell contributes depth without adding move payments");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.Config.openingMilestones=(float[])catalog.openingMilestones.Clone();f.Config.repeatingIntervals=(float[])catalog.repeatingIntervals.Clone();f.M.enabled=true;Prop(f.M,"TrailFollower",f.C);
                Set(f.P,"horizontalDepth",398f);Prop(f.P,"MaximumDepth",398f);
                var sequence=Step(f,Vector2Int.right);DOTween.ManualUpdate(.02f,.02f);Call(f.P,"UpdateDepth");
                Check(f.P.MaximumDepth<400&&f.B.Run.Pending==0,"Horizontal progress below 400m does not trigger early");
                // Advance until the actual eased motion crosses 400m; its timing
                // depends on the configured speed and acceleration curve.
                for(int frame=0;frame<100&&f.P.MaximumDepth<400&&f.M.IsMoving;frame++)
                {DOTween.ManualUpdate(.01f,.01f);Call(f.P,"UpdateDepth");}
                Check(f.P.MaximumDepth>=400&&f.B.TryBeginPendingSpin()&&Near(f.B.SpinMilestoneDepth,400)&&f.M.IsMoving,"Crossing 400m horizontally starts the first non-modal spin during the current step");
                sequence.Complete(true);Check(Near(f.P.MaximumDepth,401)&&f.B.Run.ReachedMilestones==1,"Finishing the crossing cell does not duplicate its pending milestone");
                GameObject holder=null;
                try
                {
                    var original=Object.FindFirstObjectByType<KatokReelsView>();holder=new GameObject("Depth label fixture",typeof(RectTransform));holder.SetActive(false);holder.transform.SetParent(original.transform.parent,false);
                    var rect=(RectTransform)holder.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
                    var clone=Object.Instantiate(original.gameObject,holder.transform,false);var view=clone.GetComponent<KatokReelsView>();Set(view,"source",f.B);Set(view,"statuses",f.S);holder.SetActive(true);
                    Call(view,"LateUpdate");var counter=Get<TMP_Text>(view,"counter");Check(counter.text=="400 М","Reel counter shows the captured 400m milestone while spinning");
                    f.B.AdvanceSpin(f.Config.entranceSeconds+f.Config.spinSeconds+.1f);Call(view,"LateUpdate");
                    Check(counter.text=="400 М"&&f.B.Run.CompletedMilestones==1,"Resolving the reward does not change its displayed depth to 500m");
                }
                finally{if(holder!=null)Object.DestroyImmediate(holder);}
                f.B.AdvanceSpin(10);f.B.Run.ObserveDepth(501,f.Config);f.B.BeginSpin();
                Check(Near(f.B.SpinMilestoneDepth,500)&&Time.timeScale>0,"Next reward is captured at 500m and remains non-modal");
            }
            Check(main.CurrentHealth==health&&save==PlayerPrefs.GetString("Drill.RockEconomy.v1",""),"Real player health and saved progression remain unchanged");
        }
        catch(Exception e){log.Add("FAIL "+e);}
        finally{Time.timeScale=time;}
        log.Add("RESULT: "+log.Count(x=>x.StartsWith("PASS"))+" passed, "+log.Count(x=>x.StartsWith("FAIL"))+" failed");
        Directory.CreateDirectory("Docs/Previews/RunDepth");File.WriteAllLines("Docs/Previews/RunDepth/verification.txt",log);return string.Join("\n",log);
    }
}
