using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class KatokProgressionVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly List<string> log=new();
    static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,F).GetValue(o);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
    static void Prop(object o,string n,object v)=>o.GetType().GetProperty(n,F).SetValue(o,v);
    static object Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,F).Invoke(o,args);
    static void Check(bool ok,string label)=>log.Add((ok?"PASS ":"FAIL ")+label);
    static Action<Vector3,Vector3,bool> Record(ChazerController c)=>(Action<Vector3,Vector3,bool>)Delegate.CreateDelegate(typeof(Action<Vector3,Vector3,bool>),c,typeof(ChazerController).GetMethod("RecordStep",F));
    static void Fill(ChazerController c,Vector3 origin,int count)
    {var record=Record(c);for(int i=0;i<count;i++)record(origin+Vector3.down*i*3,origin+Vector3.down*(i+1)*3,true);}
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Play Mode in hub required.");
        log.Clear();float time=Time.timeScale;string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");int health=Object.FindFirstObjectByType<PlayerSystem>().CurrentHealth;
        var config=AssetDatabase.LoadAssetAtPath<KatokBonusCatalog>(KatokBonusesSetup.ConfigPath);
        var controlled=Object.Instantiate(config);
        try
        {
            var run=new KatokBonusRun(42);run.ObserveDepth(5000,config);
            Check(run.Pending==17,"Schedule provides 17 spins by 5000m");
            controlled.pairChance=controlled.tripleChance=controlled.missChanceIncrease=0;
            bool pity=true;for(int i=1;i<=4;i++){run.Roll(controlled);run.Resolve();pity&=run.FailureStreak==i&&Mathf.Abs(run.NextBonusChance(config)-Mathf.Min(1,.4f+i*.15f))<.0001f;}
            Check(pity,"Four confirmed failures increase the next chance: 55, 70, 85, 100 percent");
            int streak=run.FailureStreak;Check(!run.Resolve()&&run.FailureStreak==streak,"A resolved result cannot add pity twice");
            run.Roll(config);Check(run.ResultRank>0,"The fifth spin is guaranteed after four misses");run.Resolve();
            Check(run.ResultChanged&&run.FailureStreak==0&&Mathf.Abs(run.NextBonusChance(config)-.4f)<.0001f,"A real upgrade resets luck to the base 40 percent");
            var fresh=new KatokBonusRun(42);fresh.Roll(controlled);Check(!fresh.Resolve()&&fresh.FailureStreak==0,"Unsettled previews and new runs cannot inherit or farm luck");
            controlled.pairChance=1;var full=new KatokBonusRun(123);full.ObserveDepth(50000,controlled);bool useful=true;int awards=0;
            while(full.HasUpgradesAvailable&&awards<100){full.Roll(controlled);full.Resolve();useful&=full.ResultChanged;awards++;}
            Check(useful&&awards==40&&!full.HasUpgradesAvailable,"Guaranteed successes all change rank or salvo size; no empty duplicate rewards");
            Check(Enumerable.Range(2,6).All(i=>full.RocketCount((KatokBonusKind)i)==5)&&full.RocketCount(KatokBonusKind.Motor)==0&&full.RocketCount(KatokBonusKind.Turbo)==0,"Only rockets gain up to five shots; movement-speed systems do not stack");
            full.Roll(controlled);full.Resolve();Check(full.ResultRank==0&&full.FailureStreak==0&&full.NextBonusChance(config)==0,"A fully upgraded pursuer does not build impossible guaranteed rewards");
            int minimum=100,maximum=0,maxMisses=0,total=0;bool productive=true;
            for(int seed=0;seed<2000;seed++)
            {
                var sample=new KatokBonusRun(seed);sample.ObserveDepth(5000,config);
                while(sample.Pending>0){sample.Roll(config);sample.Resolve();productive&=sample.ResultRank==0||sample.ResultChanged;maxMisses=Mathf.Max(maxMisses,sample.FailureStreak);}
                minimum=Mathf.Min(minimum,sample.SuccessfulSpins);maximum=Mathf.Max(maximum,sample.SuccessfulSpins);total+=sample.SuccessfulSpins;
            }
            Check(productive&&minimum>=3&&maxMisses<=4,"2000 seeded 5000m runs: all wins useful, at least three awards, never more than four consecutive failures");
            log.Add("INFO 5000m awards: min="+minimum+", max="+maximum+", average="+(total/2000f).ToString("0.00"));
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.Config.openingMilestones=(float[])config.openingMilestones.Clone();f.Config.repeatingIntervals=(float[])config.repeatingIntervals.Clone();
                f.Config.pairChance=config.pairChance;f.Config.tripleChance=config.tripleChance;f.Config.missChanceIncrease=config.missChanceIncrease;
                f.B.Run.ObserveDepth(5000,f.Config);bool processed=true;
                for(int i=0;i<17;i++){processed&=f.B.BeginSpin()&&Mathf.Abs(f.B.SpinMilestoneDepth-f.Config.MilestoneAt(i))<.001f;f.B.AdvanceSpin(f.B.PresentationSeconds+.001f);}
                Check(processed&&f.B.Run.Pending==0&&f.B.Run.CompletedMilestones==17,"Actual bonus controller processes every queued milestone through 5000m");
                Check(f.B.Run.SuccessfulSpins>=3&&Time.timeScale==1&&!f.B.IsSpinning,"Queued spins award real upgrades and restore normal time after completion");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.B.Run.Grant(KatokBonusKind.Drain,1,3);f.ReadyRocket(KatokBonusKind.Drain);Prop(f.P,"CurrentMoves",10);f.Fire();int shots=f.B.ShotsFired;
                Check(f.B.HasProjectile&&f.B.SalvoRemaining==2,"Three-stack weapon launches one rocket and queues two");
                f.B.Run.Grant(KatokBonusKind.Drain,2,5);
                for(int i=0;i<3;i++)
                {
                    f.Actor.transform.position=f.B.AimPosition;f.B.AdvanceAbilities(f.B.FlightRemaining+.001f);
                    if(i==2)break;
                    f.Actor.transform.position+=Vector3.right*3;var old=f.B.AimPosition;f.B.AdvanceAbilities(f.Config.salvoGap+.001f);
                    Check(f.B.IsWinding&&!f.B.HasProjectile&&f.B.AimPosition!=old,"Salvo rocket "+(i+2)+" has its own fresh warning before launch");
                    f.B.AdvanceAbilities(Get<float>(f.B,"windup"));
                }
                Check(f.B.ShotsFired==shots+2&&f.B.SalvoRemaining==0&&!f.B.HasProjectile,"Mid-salvo acquisition does not add shots to the already-started three-rocket volley");
                Check(f.P.CurrentMoves==7,"All rockets retain the original payload rank instead of upgrading mid-volley");
                Check(Get<float>(f.B,"rocketWait")>=f.Config.rocketCooldown-.001f,"Full weapon cooldown starts after the last impact");
                f.ReadyRocket(KatokBonusKind.Drain);f.Fire();Check(f.B.SalvoRemaining==4,"The next volley uses the new five-shot stack");
                f.C.enabled=true;f.C.StopFor(3);
                Check(f.B.HasProjectile&&f.B.SalvoRemaining==0&&Get<LineRenderer>(f.B,"targetOutline").enabled,"Stopping Katok cancels unlaunched salvo rockets but preserves the flying one and its marker");
                f.P.TakeDamage(999);Check(!f.B.HasProjectile&&f.B.SalvoRemaining==0,"Death clears the entire volley");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.B.Run.Grant(KatokBonusKind.Turbo,2);Prop(f.B,"TurboSeconds",2f);f.B.ApplyMark(2);Prop(f.C,"StoppedSeconds",2f);Prop(f.C,"CooldownRemaining",1f);
                Fill(f.C,new Vector3(40000,-30,0),51);
                Check(f.C.PendingStepCount==50&&f.C.LastRelocationPosition==new Vector3(40000,-33,0),"The 51st step relocates to the exact oldest discarded route cell");
                Check(f.C.StoppedSeconds==2&&f.C.CooldownRemaining==1&&f.B.TurboSeconds==2&&f.B.MarkSeconds>0,"Relocation preserves stops, existing cooldown and speed buffs");
                Check(!Get<bool>(f.C,"hasPreviousRelative")&&Get<int>(f.C,"recentCount")==1,"No old collision sweep or backtrack survives the relocation");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                var record=Record(f.C);Vector3 origin=new(40000,-30,0);f.C.transform.position=origin;
                for(int i=0;i<50;i++)record(origin+Vector3.right*i*3,origin+Vector3.right*(i+1)*3,true);
                f.Actor.transform.position=origin+Vector3.right*1.5f;Set(f.C,"hasPreviousRelative",true);Set(f.C,"previousRelative",Vector2.right*1.5f);
                record(origin+Vector3.right*150,origin+Vector3.right*153,true);
                Call(f.C,"CheckCatch");Check(f.P.CurrentHealth==2,"Relocation across the player does not apply swept contact damage");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                Vector3 origin=new(40000,-30,0);f.C.transform.position=origin;Fill(f.C,origin,51);
                f.Actor.transform.position=origin+Vector3.right*300;Call(f.C,"Advance",.1f);float grace=Get<float>(f.C,"relocationGrace");
                var record=Record(f.C);record(origin+Vector3.down*153,origin+Vector3.down*156,true);record(origin+Vector3.down*156,origin+Vector3.down*159,true);
                Check(Get<float>(f.C,"relocationGrace")<=grace+.0001f,"Rapid subsequent relocations cannot renew contact protection indefinitely");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                Vector3 origin=new(40000,-30,0);f.C.transform.position=origin;Fill(f.C,origin,50);Call(f.C,"BeginNextCell");
                var recent=Get<Vector3[]>(f.C,"recentTrail");for(int i=0;i<11;i++)recent[i]=origin+Vector3.up*(10-i)*3;
                Set(f.C,"recentHead",0);Set(f.C,"recentCount",11);f.C.transform.position=origin+Vector3.down*1.5f;
                Call(f.C,"BeginRetreat");
                Check(f.C.PendingStepCount+f.C.ReturnStepCount<=50&&Get<Vector3[]>(f.C,"route").Length==50&&!f.C.IsRetreating,"Retreat replay cannot overflow the fixed 50-step budget");
                Check(Get<Vector3[]>(f.C,"route")[Get<int>(f.C,"head")]==origin+Vector3.down*3,"An unfinished forward target is not overwritten by bounded retreat handling");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.B.Run.Grant(KatokBonusKind.Ice,1,3);f.ReadyRocket(KatokBonusKind.Ice);f.Fire();var aim=f.B.AimPosition;
                Fill(f.C,new Vector3(40000,-30,0),51);
                Check(f.B.HasProjectile&&f.B.AimPosition==aim&&f.B.SalvoRemaining==2&&Get<LineRenderer>(f.B,"targetOutline").enabled,"Relocation preserves the announced rocket and its queued salvo");
            }
            Check(save==PlayerPrefs.GetString("Drill.RockEconomy.v1","")&&health==Object.FindFirstObjectByType<PlayerSystem>().CurrentHealth,"Live profile and health unchanged");
        }
        catch(Exception e){log.Add("FAIL "+e);}
        finally{Object.DestroyImmediate(controlled);Time.timeScale=time;}
        log.Add("RESULT: "+log.Count(x=>x.StartsWith("PASS"))+" passed, "+log.Count(x=>x.StartsWith("FAIL"))+" failed");
        Directory.CreateDirectory("Docs/Previews/KatokProgression");File.WriteAllLines("Docs/Previews/KatokProgression/verification.txt",log);return string.Join("\n",log);
    }
}
