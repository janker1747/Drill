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
    static void Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,F).Invoke(o,args);
    static void Check(bool ok,string label)=>log.Add((ok?"PASS ":"FAIL ")+label);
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
                f.B.enabled=false;
                Vector2Int origin=grid.CellAt(new Vector3(40000,-30,0));
                Vector2Int target=origin+Vector2Int.right*4;
                var find=typeof(ChazerController).GetMethod("TryFindNextCell",F);
                Vector2Int NextCell(Vector2Int destination)
                {
                    object[] args={origin,destination,Vector2Int.zero};
                    return (bool)find.Invoke(f.C,args)?(Vector2Int)args[2]:origin;
                }
                void Open(Vector2Int cell)=>grid.RetainChazerWaypoint(grid.WorldAt(cell));
                Open(origin);Open(target);
                for(int x=0;x<=4;x++)Open(origin+new Vector2Int(x,-1));
                Check(NextCell(target)==origin+Vector2Int.down,"Pursuit routes around intact rock through open cardinal cells");
                for(int x=1;x<4;x++)Open(origin+new Vector2Int(x,0));
                Check(NextCell(target)==origin+Vector2Int.right,"A newly opened shortcut replaces the old detour");
                Open(origin+Vector2Int.left);
                Check(NextCell(origin+Vector2Int.left)==origin+Vector2Int.left,"A change in player position changes the next step");
                Vector3 from=grid.WorldAt(target);
                f.C.transform.position=grid.WorldAt(origin);
                var record=(Action<Vector3,Vector3,bool>)Delegate.CreateDelegate(typeof(Action<Vector3,Vector3,bool>),f.C,typeof(ChazerController).GetMethod("RecordStep",F));
                for(int i=0;i<2200;i++)
                {
                    Vector3 to=from+Vector3.down*grid.CellSize.y;
                    record(from,to,true);
                    from=to;
                }
                Check(f.C.PendingStepCount==2048&&f.C.RelocationCount==0&&grid.CellAt(f.C.transform.position)==origin,
                    "Long descents retain bounded tunnel history without teleporting the pursuer");
                grid.ClearChazerTrailProtection();
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.B.enabled=false;f.M.enabled=true;
                f.Pause.SetTutorialSlowdown(.25f);Vector3 origin=f.Actor.transform.position;
                f.M.TryMove(Vector2Int.down);var step=Get<Sequence>(f.M,"moveSequence");step.SetUpdate(UpdateType.Manual);
                Call(f.M,"RequestStep",Vector2Int.right);
                Check(Mathf.Abs(Get<float>(f.M,"bufferedAt")-Time.time)<.0001f,"Buffered input timestamps use the same scaled clock as movement");
                Set(f.M,"bufferedAt",Time.time-.08f);DOTween.ManualUpdate(.11f,.44f);
                Check(f.M.IsMoving&&Get<Vector3>(f.M,"stepTarget")==origin+Vector3.down*3+Vector3.right*3,"A command aged 0.32 real seconds in slow motion starts the next cell");
                Get<Sequence>(f.M,"moveSequence")?.Complete(true);
                f.Pause.SetTutorialSlowdown();f.M.TryMove(Vector2Int.down);step=Get<Sequence>(f.M,"moveSequence");step.SetUpdate(UpdateType.Manual);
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
