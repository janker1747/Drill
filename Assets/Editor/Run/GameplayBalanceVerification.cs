using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Conservative Monte Carlo baseline using the real catalog weights, hit counts and rewards.</summary>
public static class GameplayBalanceVerification
{
    private struct Outcome {public float Seconds;public int Coins,Cells;}
    private sealed class Memory : IRockEconomyStorage
    {public string Data="{\"balance\":100000}";public string Load()=>Data;public void Save(string json)=>Data=json;}
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Run in Play Mode in the hub.");
        var economy=UnityEngine.Object.FindFirstObjectByType<RockEconomy>();
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>();var enemy=UnityEngine.Object.FindFirstObjectByType<ChazerController>();
        var catalog=economy.Catalog;var options=new List<RockTypeDefinition>();
        for(int i=0;i<catalog.Count;i++){var r=catalog.Get(i);if(r!=null&&r.CanSpawn&&(r.RequiredInPool||r.Kind==RockTypeDefinition.BlockKind.DashPanel))options.Add(r);}
        var ps=new SerializedObject(player);var cs=new SerializedObject(enemy);
        float recovery=ps.FindProperty("moveRecoveryTime").floatValue,chase=cs.FindProperty("cellTravelTime").floatValue;
        int capacity=ps.FindProperty("maxMoves").intValue;float step=1/ps.FindProperty("movementSpeed").floatValue;
        var output=new StringBuilder();output.AppendLine("Model: 1000 runs, direct random route, 8 minute cap, no upgrades, rockets or free panel boosts; not human playtests.");
        output.AppendLine("Base recovery="+recovery+"s pursuer="+chase+"s moves="+capacity+" step="+step+"s");
        foreach(int damage in new[]{1,2})
        {
            var rng=new System.Random(1201+damage);var outcomes=new List<Outcome>(1000);
            for(int i=0;i<1000;i++)outcomes.Add(Simulate(options,rng,capacity,recovery,chase,step,damage));
            var coins=outcomes.Select(o=>o.Coins).OrderBy(v=>v).ToArray();var seconds=outcomes.Select(o=>o.Seconds).OrderBy(v=>v).ToArray();var cells=outcomes.Select(o=>o.Cells).OrderBy(v=>v).ToArray();
            output.AppendLine("damage="+damage+" median seconds="+seconds[500].ToString("F1")+" coins p25/median/p75="+coins[250]+"/"+coins[500]+"/"+coins[750]+" distance median="+(cells[500]*player.GetComponent<PlayerMovement>().CellSize.y*PlayerSystem.DepthMetersPerWorldUnit)+"m survival to 5m="+outcomes.Count(o=>o.Seconds>=300)+"/1000");
        }
        return output.ToString();
    }
    public static string VerifyRecovery()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Run in Play Mode.");
        float oldScale=Time.timeScale;var log=new StringBuilder();
        void Check(bool ok,string message)=>log.Append(ok?"PASS ":"FAIL ").AppendLine(message);
        try
        {
            using(var f=new KatokBonusesVerification.Fixture())
            {
                Time.timeScale=1;int moves=f.P.CurrentMoves;bool all=true;
                for(int i=0;i<moves;i++)all&=f.P.TrySpendMove();
                Check(all&&f.P.CurrentMoves==0&&!f.P.TrySpendMove(),"The move stock is exhausted and the next move is rejected");
                f.P.AdvanceRecovery(.49f);Check(f.P.CurrentMoves==0&&!f.P.CanMove,"No move is restored before 0.5 seconds");
                Time.timeScale=0;f.P.AdvanceRecovery(1f);Check(f.P.CurrentMoves==0,"Pause does not regenerate moves");
                Time.timeScale=1;f.P.AdvanceRecovery(.02f);Check(f.P.CurrentMoves==1&&f.P.CanMove,"A move becomes available after the interval");
                f.P.AdvanceRecovery(100f);Check(f.P.CurrentMoves==f.P.MaxMoves,"Recovery respects the maximum stock");
                f.P.TrySpendMove();Check(f.P.TimeUntilNextMove>.49f,"Time stored at maximum cannot grant an immediate free move");
            }
        }
        finally{Time.timeScale=oldScale;}
        return log.ToString();
    }
    public static string VerifyPrices()
    {
        var econ=UnityEngine.Object.FindFirstObjectByType<RockEconomy>();var memory=new Memory();
        var profile=new RockProgression(econ.Catalog,memory,econ.Artifacts);var log=new StringBuilder();
        int rocks=0,items=0,failures=0;
        for(int i=0;i<econ.Catalog.Count;i++)
        {
            var r=econ.Catalog.Get(i);if(r==null||!r.CanSpawn||r.Kind!=RockTypeDefinition.BlockKind.Rock||r.RequiredInPool||!r.Purchasable||r.UnlockedByDefault)continue;
            long before=profile.Balance;bool ok=profile.TryResearch(r.TypeId)&&profile.Balance==before-r.UnlockPrice&&profile.IsOwned(r)&&!profile.IsEnabled(r);
            ok&=!profile.TryResearch(r.TypeId);if(!ok){log.AppendLine("FAIL rock "+r.TypeId);failures++;}rocks++;
        }
        for(int i=0;i<econ.Artifacts.Count;i++)
        {
            var a=econ.Artifacts.Get(i);if(a==null||!a.Purchasable||a.UnlockedByDefault)continue;
            long before=profile.Balance;bool ok=profile.TryUnlockArtifact(a.Id)&&profile.Balance==before-a.UnlockPrice&&profile.IsArtifactOwned(a.Id);
            ok&=!profile.TryUnlockArtifact(a.Id);if(!ok){log.AppendLine("FAIL artifact "+a.ItemNumber);failures++;}items++;
        }
        var reloaded=new RockProgression(econ.Catalog,memory,econ.Artifacts);bool retained=reloaded.Balance==profile.Balance&&reloaded.UnlockedScanSlots==profile.UnlockedScanSlots;
        for(int i=0;i<profile.UnlockedScanSlots;i++)retained&=reloaded.GetScanSlot(i)==profile.GetScanSlot(i);
        for(int i=0;i<econ.Catalog.Count;i++){var r=econ.Catalog.Get(i);if(r!=null&&r.Kind==RockTypeDefinition.BlockKind.Rock&&r.Purchasable&&!r.RequiredInPool&&!r.UnlockedByDefault)retained&=reloaded.IsOwned(r);}
        for(int i=0;i<econ.Artifacts.Count;i++){var a=econ.Artifacts.Get(i);if(a!=null&&a.Purchasable&&!a.UnlockedByDefault)retained&=reloaded.IsArtifactOwned(a.Id);}
        log.AppendLine((failures==0?"PASS ":"FAIL ")+rocks+" rock and "+items+" artifact prices charge once");
        log.AppendLine((retained?"PASS ":"FAIL ")+"Prices do not reset ownership, selected pool, or stored balance on reload");
        var rock=econ.Catalog.Find(7);var poor=new Memory{Data="{\"balance\":"+(rock.UnlockPrice-1)+"}"};var exact=new Memory{Data="{\"balance\":"+rock.UnlockPrice+"}"};
        var insufficient=new RockProgression(econ.Catalog,poor,econ.Artifacts);var enough=new RockProgression(econ.Catalog,exact,econ.Artifacts);
        bool boundary=!insufficient.TryResearch(7)&&insufficient.Balance==rock.UnlockPrice-1&&enough.TryResearch(7)&&enough.Balance==0;
        log.AppendLine((boundary?"PASS ":"FAIL ")+"Insufficient funds fail and an exact rock price succeeds");
        return log.ToString();
    }
    static Outcome Simulate(List<RockTypeDefinition> options,System.Random rng,int capacity,float recovery,float chase,float step,int damage)
    {
        float sum=options.Sum(r=>r.SpawnWeight);int moves=capacity,cells=0,drilled=0,coins=0;float t=0,elapsed=0,gap=0;bool chasing=false;
        for(int iteration=0;iteration<10000&&t<480;iteration++)
        {
            double choice=rng.NextDouble()*sum;RockTypeDefinition rock=options[options.Count-1];
            foreach(var r in options){choice-=r.SpawnWeight;if(choice<=0){rock=r;break;}}
            bool panel=rock.Kind==RockTypeDefinition.BlockKind.DashPanel;
            int hits=panel?1:rock.HitsToBreak>0?rock.HitsToBreak:Mathf.CeilToInt((float)rock.MaxHealth/damage);
            for(int h=0;h<hits;h++)
            {
                if(moves==0)
                {
                    float wait=Mathf.Max(0,recovery-elapsed);t+=wait;if(chasing)gap-=wait/chase;elapsed=0;moves=1;
                    if(chasing&&gap<=0)return new Outcome{Seconds=t,Coins=coins,Cells=cells};
                }
                moves--;float duration=h+1<hits ? .16f : step;t+=duration;elapsed+=duration;
                while(elapsed>=recovery&&moves<capacity){elapsed-=recovery;moves++;}if(moves>=capacity)elapsed=0;
                if(chasing)gap-=duration/chase;
                if(h+1==hits){cells++;gap++;if(!panel){drilled++;coins+=rock.CoinValue;}if(!chasing&&drilled>=10)chasing=true;}
                if(chasing&&gap<=0)return new Outcome{Seconds=t,Coins=coins,Cells=cells};
            }
        }
        return new Outcome{Seconds=Mathf.Min(480,t),Coins=coins,Cells=cells};
    }
}
