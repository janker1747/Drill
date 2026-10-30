using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class PlayerControlVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly List<string> log=new();
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
    static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,F).GetValue(o);
    static void Prop(object o,string n,object v)=>o.GetType().GetProperty(n,F).SetValue(o,v);
    static void Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,F).Invoke(o,args);
    static Action<float> Tick(object o,string n)=>(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),o,o.GetType().GetMethod(n,F));
    static void Check(bool ok,string label)=>log.Add((ok?"PASS ":"FAIL ")+label);
    static Vector3 Next(Vector3 p,int i)=>p+new Vector3(i%9<4?3:i%9<8?-3:0,i%9==8?-3:0,0);
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Run in Play Mode in the hub.");
        log.Clear();float time=Time.timeScale;string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");
        var main=Object.FindFirstObjectByType<PlayerSystem>();int health=main.CurrentHealth;
        var grid=Object.FindFirstObjectByType<RockGridSpawner>();
        try
        {
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.B.enabled=false;f.M.enabled=true;Prop(f.M,"TrailFollower",f.C);
                var record=(Action<Vector3,Vector3,bool>)Delegate.CreateDelegate(typeof(Action<Vector3,Vector3,bool>),f.C,typeof(ChazerController).GetMethod("RecordStep",F));
                f.Actor.transform.position=new Vector3(40000,-30,0);
                var advance=Tick(f.C,"Advance");var path=new List<Vector3>();Vector3 origin=f.Actor.transform.position,p=origin;
                f.C.transform.position=origin;Set(f.C,"recentCount",0);Call(f.C,"RememberPassedCell",origin);
                path.Add(origin);for(int i=0;i<50;i++){var next=Next(p,i);record(p,next,true);p=next;path.Add(p);}
                Check(f.C.PendingStepCount==50&&Get<Vector3[]>(f.C,"route").Length==50&&f.C.RelocationCount==0,"Exactly 50 queued steps use a fixed ring and do not relocate prematurely");
                int moves=f.P.CurrentMoves;bool accepted=f.M.TryMove(Vector2Int.right);
                Check(accepted&&f.P.CurrentMoves==moves-1,"Full ring never blocks player input or refunds an accepted step");
                Get<Sequence>(f.M,"moveSequence")?.Complete(true);
                bool bounded=true;
                for(int i=50;i<600;i++){var next=Next(p,i);record(p,next,true);p=next;path.Add(p);bounded&=f.C.PendingStepCount<=50&&grid.QueuedChazerCellCount<=50;}
                Check(bounded&&f.C.RelocationCount==550&&f.C.transform.position==path[550],"Overflow relocates to exactly the 50th previous route position, including turns and revisits");
                Check(Get<int>(f.C,"recentCount")==1&&f.C.ReturnStepCount==0&&!Get<bool>(f.C,"hasPreviousRelative"),"Relocation clears obsolete retreat and collision sweep history");
                bool exact=true;f.Actor.transform.position=p+Vector3.right*300;
                for(int i=551;i<=600;i++){advance(f.C.CellTravelTime);exact&=(f.C.transform.position-path[i]).sqrMagnitude<.0001f;}
                Check(exact&&f.C.PendingStepCount==0,"Pursuer follows all retained 50 cells in exact order after relocation");
                Check(grid.QueuedChazerCellCount==0,"Consumed waypoints release every queued terrain reference");
                var oldCell=(Vector2Int)grid.GetType().GetMethod("WorldToCell",F).Invoke(grid,new object[]{path[1]});
                Check(!Get<HashSet<Vector2Int>>(grid,"protectedDugCells").Contains(oldCell),"Old terrain is released after it leaves both the queue and retreat window");
                int capacity=Get<Vector3[]>(f.C,"route").Length;
                for(int i=0;i<128;i++){var next=p+Vector3.down*3;record(p,next,true);p=next;f.Actor.transform.position=p+Vector3.right*300;advance(f.C.CellTravelTime);}
                long allocated=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<10000;i++){var next=p+Vector3.down*3;record(p,next,true);p=next;}
                long bytes=GC.GetAllocatedBytesForCurrentThread()-allocated;
                Check(bytes==0,"10,000 overflow/relocation updates allocate "+bytes+" bytes after warmup");
                Check(Get<Vector3[]>(f.C,"route").Length==50&&f.C.PendingStepCount==50&&grid.QueuedChazerCellCount<=50,"Route and queued terrain references remain capped at 50 throughout a long run");
                f.Actor.transform.position=p+Vector3.right*300;for(int i=0;i<50;i++)advance(f.C.CellTravelTime);
                Vector3 probe=new(50000,-50000,0);for(int i=0;i<64&&grid.IsCellOpen(probe);i++)probe+=Vector3.right*3;
                grid.RetainChazerWaypoint(probe);grid.RetainChazerWaypoint(probe);grid.ReleaseChazerWaypoint(probe);
                Check(grid.IsCellOpen(probe)&&grid.QueuedChazerCellCount==1,"Repeated visits retain a cell until its final queued reference");
                grid.ReleaseChazerWaypoint(probe);Check(!grid.IsCellOpen(probe)&&grid.QueuedChazerCellCount==0,"Last reference releases duplicated terrain protection");
                for(int i=0;i<200;i++){var next=p+Vector3.down*3;record(p,next,true);p=next;}
                f.C.enabled=true;Check(grid.QueuedChazerCellCount==50,"Enabling pursuer rebuilds the bounded pending protection");
                f.C.enabled=false;Check(grid.QueuedChazerCellCount==0,"Disabling pursuer clears terrain reference ownership");
                f.C.enabled=true;Check(grid.QueuedChazerCellCount==50&&f.C.PendingStepCount==50,"Re-enabling preserves exact pending route and protection");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.B.enabled=false;
                var record=(Action<Vector3,Vector3,bool>)Delegate.CreateDelegate(typeof(Action<Vector3,Vector3,bool>),f.C,typeof(ChazerController).GetMethod("RecordStep",F));
                Vector3 start=new(40000,-30,0),target=start+Vector3.down*3,p=target;
                Set(f.C,"recentCount",0);Call(f.C,"RememberPassedCell",start);
                for(int i=0;i<49;i++){var next=p+Vector3.down*3;record(p,next,true);p=next;}
                Set(f.C,"moving",true);Set(f.C,"stepIsReturn",false);Set(f.C,"enteringTrail",false);Set(f.C,"stepArrived",false);
                Set(f.C,"stepStart",start);Set(f.C,"stepTarget",target);f.C.transform.position=(start+target)*.5f;Call(f.C,"BeginRetreat");
                var route=Get<Vector3[]>(f.C,"route");int head=Get<int>(f.C,"head");
                Check(f.C.PendingStepCount==50&&route[head]==target&&route.Length==50,"Mid-step retreat safely reinserts the unfinished cell into the fixed ring");
                Check(grid.QueuedChazerCellCount==50&&grid.IsCellOpen(target),"Retreat reinsertion also restores terrain protection");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.B.enabled=false;f.M.enabled=true;
                f.Pause.SetKatokSlowdown(true,.25f);Vector3 origin=f.Actor.transform.position;
                f.M.TryMove(Vector2Int.down);var step=Get<Sequence>(f.M,"moveSequence");step.SetUpdate(UpdateType.Manual);
                Call(f.M,"RequestStep",Vector2Int.right);
                Check(Mathf.Abs(Get<float>(f.M,"bufferedAt")-Time.time)<.0001f,"Buffered input timestamps use the same scaled clock as movement");
                Set(f.M,"bufferedAt",Time.time-.08f);DOTween.ManualUpdate(.11f,.44f);
                Check(f.M.IsMoving&&Get<Vector3>(f.M,"stepTarget")==origin+Vector3.down*3+Vector3.right*3,"A command aged 0.32 real seconds in slow motion starts the next cell");
                Get<Sequence>(f.M,"moveSequence")?.Complete(true);
                f.Pause.SetKatokSlowdown(false);f.M.TryMove(Vector2Int.down);step=Get<Sequence>(f.M,"moveSequence");step.SetUpdate(UpdateType.Manual);
                Call(f.M,"RequestStep",Vector2Int.left);Set(f.M,"bufferedAt",Time.time-.5f);DOTween.ManualUpdate(.11f,.11f);
                Check(!f.M.IsMoving,"Truly stale input is still discarded, preventing delayed auto-movement");
                f.M.TryMove(Vector2Int.down);step=Get<Sequence>(f.M,"moveSequence");step.SetUpdate(UpdateType.Manual);
                Call(f.M,"RequestStep",Vector2Int.left);Call(f.M,"RequestStep",Vector2Int.right);DOTween.ManualUpdate(.11f,.11f);
                Check(f.M.IsMoving&&Get<Vector3>(f.M,"stepTarget").x==f.Actor.transform.position.x+3,"Only the latest requested direction is buffered");
                Get<Sequence>(f.M,"moveSequence")?.Complete(true);
                f.M.TryMove(Vector2Int.down);Call(f.M,"RequestStep",Vector2Int.right);f.Pause.Set(RunPauseReason.Focus,true);
                Check(Get<Vector2Int>(f.M,"bufferedDirection")==Vector2Int.zero,"A real focus pause clears stale player intent");
                f.Pause.Set(RunPauseReason.Focus,false);
            }
            Check(save==PlayerPrefs.GetString("Drill.RockEconomy.v1","")&&main.CurrentHealth==health,"Live profile and player health remain unchanged");
        }
        catch(Exception e){log.Add("FAIL "+e);}
        finally{grid.ClearChazerTrailProtection();Time.timeScale=time;}
        log.Add("RESULT: "+log.Count(x=>x.StartsWith("PASS"))+" passed, "+log.Count(x=>x.StartsWith("FAIL"))+" failed");
        Directory.CreateDirectory("Docs/Previews/PlayerControl");File.WriteAllLines("Docs/Previews/PlayerControl/verification.txt",log);
        return string.Join("\n",log);
    }
}
