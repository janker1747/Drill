using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class JammerAntennaVerification
{
    private const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static void Set(object o,string name,object value)=>o.GetType().GetField(name,F).SetValue(o,value);
    private static void Prop(object o,string name,object value)=>o.GetType().GetProperty(name,F).SetValue(o,value);
    private static T Get<T>(object o,string name)=>(T)o.GetType().GetField(name,F).GetValue(o);
    private static void Call(object o,string name)=>o.GetType().GetMethod(name,F).Invoke(o,null);
    private sealed class First: System.Random {public override int Next(int maxValue)=>0;}
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
        var log=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidOperationException(name);log.Add("PASS "+name);};
        string profile=PlayerPrefs.GetString("Drill.RockEconomy.v1","");float scale=Time.timeScale;
        var bank=Object.FindFirstObjectByType<RockEconomy>();var antenna=bank.Artifacts.Find("item_41");
        try
        {
            check(antenna!=null&&antenna.Stackable&&antenna.Rarity==ArtifactDefinition.RarityKind.Medium&&Mathf.Approximately(antenna.SelectionWeight,.6f),"Stackable medium rarity definition with weight 0.6");
            check(antenna.UnlockPrice==320&&!antenna.UnlockedByDefault&&antenna.VisualPrefab!=null,"Paid shop unlock, mounted prefab and icon");
            check(PassiveModuleCatalog.Numbers.Count(n=>bank.Artifacts.Find(RunItemsSetup.Id(n)).UnlockedByDefault)==3,"Only the original three weak modules start unlocked");
            var run=new KatokBonusRun(10);run.Grant(KatokBonusKind.Motor,1);run.Grant(KatokBonusKind.Ice,2,4);
            check(run.TryRemoveRandomBonus(new First(),out var removed)&&removed==KatokBonusKind.Motor&&run.Rank(KatokBonusKind.Motor)==0&&run.Rank(KatokBonusKind.Ice)==2,"Removal selects an owned type and preserves unrelated bonuses");
            check(run.TryRemoveRandomBonus(new First(),out removed)&&removed==KatokBonusKind.Ice&&run.OwnedBonusCount==0&&run.RocketCount(KatokBonusKind.Ice)==0,"Entire strong weapon and its accumulated salvo are removed");
            check(!run.TryRemoveRandomBonus(new First(),out removed),"Empty opponent has no removable bonus");
            run.Grant(KatokBonusKind.Ice,1);check(run.RocketCount(KatokBonusKind.Ice)==1,"Removed weapon can be earned again without its old salvo");
            var a=new KatokBonusRun(77);var b=new KatokBonusRun(77);a.Grant(KatokBonusKind.Motor,1);b.Grant(KatokBonusKind.Motor,1);
            a.TryRemoveRandomBonus(new System.Random(999),out removed);a.Grant(removed,1);var config=Object.FindFirstObjectByType<KatokRunBonuses>().Catalog;
            a.ObserveDepth(1000,config);b.ObserveDepth(1000,config);a.Roll(config);b.Roll(config);
            check(a.Result.SequenceEqual(b.Result),"Jamming RNG does not change subsequent slot rolls");
            int motors=0;var selection=new System.Random(1234);
            for(int i=0;i<1000;i++){var sample=new KatokBonusRun(i);sample.Grant(KatokBonusKind.Motor,1);sample.Grant(KatokBonusKind.Heat,2);sample.TryRemoveRandomBonus(selection,out removed);if(removed==KatokBonusKind.Motor)motors++;}
            check(motors>430&&motors<570,"Random removal samples owned bonus types without rank bias");
            using(var f=new KatokBonusesVerification.Fixture())
            {
                Set(f.Items,"opponent",f.B);
                var root=new GameObject("Antenna equipment fixture");root.SetActive(false);root.transform.SetParent(f.Actor.transform,false);
                var attachment=Object.Instantiate(antenna.VisualPrefab,root.transform,false);root.AddComponent<PassiveItemLoadout>();root.SetActive(true);
                var visual=attachment.GetComponent<StackedAntennaVisual>();
                check(!f.Items.MeetsRequirements(antenna)&&!f.Items.TryTake(antenna)&&f.Items.Inventory.Count==0,"An antenna cannot waste a reward when the enemy owns nothing");
                f.B.Run.Grant(KatokBonusKind.Motor,1);float speed=f.B.SpeedMultiplier;
                check(f.Items.TryTake(antenna)&&f.B.Run.OwnedBonusCount==0&&f.B.SpeedMultiplier<speed,"First pickup immediately removes the enemy motor");
                check(attachment.activeSelf&&visual.DisplayedTines==1&&f.Items.Inventory.Count==1,"First pickup mounts a one-tine antenna in one slot");
                check(!f.Items.TryTake(antenna)&&f.Items.Inventory.Find(41).Rank==1,"An empty enemy cannot consume another stack");
                for(int stack=2;stack<=8;stack++)
                {f.B.Run.Grant(KatokBonusKind.Heat,2,4);check(f.Items.TryTake(antenna)&&f.Items.Inventory.Find(41).Rank==stack&&f.Items.Inventory.Count==1&&visual.DisplayedTines==stack,"Pickup adds tine and removes bonus, stack "+stack);}
                foreach(int n in new[]{1,3,5,10,14})f.Items.TryTake(f.Bank.Artifacts.Find(RunItemsSetup.Id(n)));
                f.B.Run.Grant(KatokBonusKind.Turbo,2);Prop(f.B,"TurboSeconds",3f);
                check(f.Items.Inventory.Count==6&&f.Items.TryTake(antenna)&&f.Items.Inventory.Find(41).Rank==9&&f.B.TurboSeconds==0,"Stacking works in a full inventory and cancels the removed turbo boost");
                check(RunItemView.RankLabel(antenna,9)=="×9","HUD and choice cards display actual stack count");
                visual.RenderWaves(.3f);var waves=attachment.GetComponentsInChildren<LineRenderer>();
                check(waves.Length==3&&waves.All(w=>w.enabled&&w.positionCount==17),"Antenna emits three short expanding pixel waves");
                check(waves.SelectMany(w=>Enumerable.Range(0,w.positionCount).Select(w.GetPosition)).All(p=>Vector2.Distance(p,new Vector2(0,.87f))<.5f),"Signal waves remain within half a world unit of the tip");
                f.Items.Clear();check(!attachment.activeSelf,"Ending inventory clears the stacked antenna visual");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                Set(f.Items,"opponent",f.B);Set(f.Items,"jammerRandom",new First());
                f.B.Run.Grant(KatokBonusKind.Ice,1,2);f.B.Run.Grant(KatokBonusKind.Heat,2,3);Call(f.B,"BuildVolley");
                Set(f.B,"volleyIndex",1);Prop(f.B,"SalvoRemaining",4);Prop(f.B,"PreparingKind",KatokBonusKind.Ice);Prop(f.B,"IsWinding",true);Set(f.B,"windup",1f);
                check(f.Items.TryTake(antenna)&&!f.B.IsWinding&&f.B.Run.Rank(KatokBonusKind.Heat)==2,"Jamming cancels the removed weapon windup only");
                int index=Get<int>(f.B,"volleyIndex"),length=Get<int>(f.B,"volleyLength");var volley=Get<KatokBonusKind[]>(f.B,"volley");
                check(f.B.SalvoRemaining==3&&Enumerable.Range(index,length-index).All(i=>volley[i]==KatokBonusKind.Heat),"Queued salvo removes the jammed weapon and retains other weapons");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                Set(f.Items,"opponent",f.B);f.ReadyRocket(KatokBonusKind.Ice);f.Fire();
                check(f.B.HasProjectile&&f.Items.TryTake(antenna)&&f.B.HasProjectile&&f.B.Run.Rank(KatokBonusKind.Ice)==0,"Already launched physical rocket survives removal of its launcher bonus");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                Set(f.Items,"opponent",f.B);f.B.Run.Grant(KatokBonusKind.Motor,1);f.Items.TryTake(antenna);f.B.Run.Grant(KatokBonusKind.Motor,1);
                var copy=Object.Instantiate(antenna);var plain=Object.Instantiate(f.Bank.Artifacts.Find(RunItemsSetup.Id(1)));var catalog=ScriptableObject.CreateInstance<ArtifactCatalog>();
                try
                {
                    Set(copy,"unlockedByDefault",true);Set(plain,"unlockedByDefault",true);Set(catalog,"artifacts",new[]{copy,plain});
                    var draft=new ItemDraftService(f.Items,catalog,823);int first=0;
                    for(int i=0;i<4000;i++){draft.Roll();if(draft.Offers[0]==copy)first++;}
                    check(first>1300&&first<1700,"Medium rarity stays weighted even after the first antenna stack; no guaranteed synergy loop");
                    f.Items.TryTake(antenna);draft.Roll();check(draft.Offers.Take(draft.OfferCount).All(d=>d.ItemNumber!=41),"Draft excludes antennas again after all enemy bonuses are removed");
                }
                finally{Object.DestroyImmediate(catalog);Object.DestroyImmediate(copy);Object.DestroyImmediate(plain);}
            }
            check(profile==PlayerPrefs.GetString("Drill.RockEconomy.v1",""),"Tests leave the real profile unchanged");
            log.Add("RESULT: "+log.Count+" passed, 0 failed");
        }
        catch(Exception e){log.Add("FAIL "+e);throw;}
        finally{Time.timeScale=scale;Directory.CreateDirectory("Tests/PassiveItems");File.WriteAllLines("Tests/PassiveItems/antenna-verification.txt",log);}
        return log.Last();
    }
}
