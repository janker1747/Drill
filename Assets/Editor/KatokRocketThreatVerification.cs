using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class KatokRocketThreatVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static readonly List<string> log=new();
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
    static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,F).GetValue(o);
    static void Call(object o,string n,params object[] p)=>o.GetType().GetMethod(n,F).Invoke(o,p);
    static void Check(bool ok,string label)=>log.Add((ok?"PASS ":"FAIL ")+label);
    static bool InView(Camera c,Vector3 point){var v=c.WorldToViewportPoint(point);return v.x>=.03f&&v.x<=.97f&&v.y>=.04f&&v.y<=.96f&&v.z>0;}
    static Action<Vector3,Vector3,bool> Record(ChazerController c)=>(Action<Vector3,Vector3,bool>)Delegate.CreateDelegate(typeof(Action<Vector3,Vector3,bool>),c,typeof(ChazerController).GetMethod("RecordStep",F));
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Play Mode in hub required.");
        log.Clear();float originalTime=Time.timeScale;string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");
        var main=Object.FindFirstObjectByType<PlayerSystem>();int health=main.CurrentHealth;
        var config=AssetDatabase.LoadAssetAtPath<KatokBonusCatalog>(KatokBonusesSetup.ConfigPath);
        try
        {
            bool firstSlows=true;int minWins=100;
            for(int seed=0;seed<2000;seed++)
            {
                var run=new KatokBonusRun(seed);run.ObserveDepth(1000,config);
                while(run.Pending>0&&run.SuccessfulSpins==0){run.Roll(config);run.Resolve();}
                firstSlows&=run.SuccessfulSpins>0&&(run.Rank(KatokBonusKind.Ice)>0||run.Rank(KatokBonusKind.Slime)>0);
                minWins=Mathf.Min(minWins,run.SuccessfulSpins);
            }
            Check(firstSlows&&minWins>=1,"2000 seeds: the first earned bonus is an ice or slime rocket by 1000m");
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.Config.pairChance=1;f.Config.tripleChance=0;f.Config.missChanceIncrease=0;
                f.B.Run.ObserveDepth(1000,f.Config);f.B.BeginSpin();f.B.AdvanceSpin(f.B.PresentationSeconds+.01f);
                Check(f.B.Run.Rank(KatokBonusKind.Ice)>0||f.B.Run.Rank(KatokBonusKind.Slime)>0,"A real successful spin installs a movement-hindering weapon");
                Check(Get<float>(f.B,"rocketWait")<=f.Config.firstRocketDelay+.001f,"Newly unlocked rocket is ready after at most the configured short delay");
                f.C.transform.position=f.Actor.transform.position+Vector3.up*150;
                f.B.AdvanceAbilities(f.Config.firstRocketDelay-.1f);Check(!f.B.IsWinding&&!f.B.HasProjectile,"New weapon gives the player a brief delay before warning");
                f.B.AdvanceAbilities(.11f);var outer=Get<LineRenderer>(f.B,"targetOutline");var timer=Get<LineRenderer>(f.B,"targetCountdown");var icon=Get<SpriteRenderer>(f.B,"warningIcon");
                Check(f.B.IsWinding&&outer.enabled&&timer.enabled&&InView(f.Camera,f.B.AimPosition),"Offscreen Katok announces a visible landing area before firing");
                Check(icon.enabled&&InView(f.Camera,icon.transform.position),"The incoming rocket icon is visible at the camera edge");
                f.B.AdvanceAbilities(Get<float>(f.B,"windup"));
                var start=f.Camera.WorldToViewportPoint(f.B.ProjectilePosition);
                Check(f.B.HasProjectile&&outer.enabled&&start.y>=.99f&&start.y<=1.07f,"Rocket enters from just beyond the screen edge and retains its marker");
                int shots=f.B.ShotsFired;f.B.AdvanceAbilities(f.B.FlightRemaining+.01f);
                Check(f.B.ShotsFired==shots&&f.B.ProjectileHits==1&&(f.S.IsFrozen||f.S.SpeedMultiplier<1),"A player remaining in the marked cell is actually frozen or slowed");
                Check(f.P.CurrentHealth==2,"Rocket effect does not remove health");
                GameObject holder=null;
                try
                {
                    var original=Object.FindFirstObjectByType<KatokReelsView>();holder=new GameObject("Offscreen attack UI fixture",typeof(RectTransform));holder.SetActive(false);holder.transform.SetParent(original.transform.parent,false);
                    var root=(RectTransform)holder.transform;root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
                    var clone=Object.Instantiate(original.gameObject,holder.transform,false);var view=clone.GetComponent<KatokReelsView>();Set(view,"source",f.B);Set(view,"statuses",f.S);
                    // The scene uses the overhead HUD; explicitly opt this
                    // isolated legacy-panel fixture into its own status panel.
                    Set(view,"showStatusPanel",true);holder.SetActive(true);
                    Call(view,"LateUpdate");var panel=Get<RectTransform>(view,"statusPanel");var cabinet=Get<RectTransform>(view,"cabinet");var text=Get<TMP_Text>(view,"statusText");text.ForceMeshUpdate();
                    Check(panel.gameObject.activeSelf&&!cabinet.gameObject.activeSelf&&!string.IsNullOrEmpty(text.text)&&!text.isTextOverflowing,"Slowdown status stays readable when the reels are hidden");
                    f.S.Clear();Call(view,"LateUpdate");Check(!panel.gameObject.activeSelf,"The status indicator disappears when the effect expires");
                }
                finally{if(holder!=null)Object.DestroyImmediate(holder);}
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.ReadyRocket(KatokBonusKind.Slime);f.M.enabled=true;Set(f.M,"lastTravelDirection",Vector2Int.down);Set(f.M,"lastTravelAt",Time.time);Set(f.M,"observedStepRate",10f);
                Vector3 origin=f.Actor.transform.position+Vector3.up*150;f.C.transform.position=origin;var record=Record(f.C);
                for(int i=0;i<50;i++)record(origin+Vector3.down*i*3,origin+Vector3.down*(i+1)*3,true);
                f.B.AdvanceAbilities(.01f);Vector3 aim=f.B.AimPosition;
                Check(f.B.IsWinding&&InView(f.Camera,aim)&&aim.y<f.Actor.transform.position.y,"Fast-moving player receives a marked target ahead within the viewport");
                for(int i=0;i<8&&!f.S.IsFrozen&&f.S.SlimeSeconds<=0;i++)
                {
                    Vector3 from=f.Actor.transform.position,to=from+Vector3.down*3;f.Actor.transform.position=to;
                    f.Camera.transform.position=to+new Vector3(0,3,-10);record(from,to,true);f.B.AdvanceAbilities(.1f);
                }
                Check(f.C.RelocationCount==0&&f.B.ShotsFired>0,"A long lead neither teleports the pursuer nor cancels an announced shot");
                Check(f.B.ProjectileHits>0&&f.S.SpeedMultiplier<1,"Continuing straight at ten cells per second enters the predicted landing and is slowed");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.ReadyRocket(KatokBonusKind.Ice);f.C.transform.position=f.Actor.transform.position+Vector3.up*150;
                f.B.AdvanceAbilities(.01f);var aim=f.B.AimPosition;f.Actor.transform.position=aim+Vector3.right*3;
                f.B.AdvanceAbilities(Get<float>(f.B,"windup"));f.B.AdvanceAbilities(f.B.FlightRemaining+.01f);
                Check(f.B.ShotsFired==1&&f.B.ProjectileHits==0&&!f.S.IsFrozen,"Changing to an adjacent route avoids an offscreen launch");
                f.ReadyRocket(KatokBonusKind.Ice);f.C.transform.position=f.Actor.transform.position+Vector3.up*150;f.B.AdvanceAbilities(.01f);
                f.C.enabled=true;f.C.StopFor(3);Check(!f.B.IsWinding&&!Get<LineRenderer>(f.B,"targetOutline").enabled,"A rock stun still interrupts offscreen preparation");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.B.Run.Grant(KatokBonusKind.Turbo,1);f.C.transform.position=f.Actor.transform.position+Vector3.up*150;
                Set(f.B,"rocketWait",100f);Set(f.B,"turboWait",0f);f.B.AdvanceAbilities(1);
                Check(!f.B.IsWinding&&f.B.TurboSeconds==0&&!Get<SpriteRenderer>(f.B,"turboExhaust").enabled,"Offscreen pursuer still does not start turbo visuals");
            }
            Check(main.CurrentHealth==health&&save==PlayerPrefs.GetString("Drill.RockEconomy.v1",""),"The live profile and player health remain unchanged");
        }
        catch(Exception e){log.Add("FAIL "+e);}
        finally{Time.timeScale=originalTime;}
        log.Add("RESULT: "+log.Count(x=>x.StartsWith("PASS"))+" passed, "+log.Count(x=>x.StartsWith("FAIL"))+" failed");
        Directory.CreateDirectory("Docs/Previews/KatokRocketThreat");File.WriteAllLines("Docs/Previews/KatokRocketThreat/verification.txt",log);return string.Join("\n",log);
    }
}
