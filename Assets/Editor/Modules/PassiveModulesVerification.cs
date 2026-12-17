using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class PassiveModulesVerification
{
    private sealed class Memory:IRockEconomyStorage
    {public string Json="";public string Load()=>Json;public void Save(string json)=>Json=json;}
    private static readonly BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static void Set(object o,string name,object value)=>o.GetType().GetField(name,F).SetValue(o,value);
    private static RockDestroyedInfo Rock(int type,int xp=0,bool secondary=false)=>new(Vector3.zero,type,null,xp,secondary:secondary);
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
        string profile=PlayerPrefs.GetString("Drill.RockEconomy.v1","");float time=Time.timeScale;
        var log=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidOperationException(name);log.Add("PASS "+name);};
        var bank=Object.FindFirstObjectByType<RockEconomy>();var catalog=bank.Artifacts;
        Func<int,ArtifactDefinition> def=n=>Enumerable.Range(0,catalog.Count).Select(catalog.Get).First(x=>x.ItemNumber==n);
        try
        {
            check(catalog.Count==41,"Forty stable definitions plus the stacking antenna; no duplicates");
            for(int i=0;i<10;i++)
            {
                var d=def(PassiveModuleCatalog.Numbers[i]);
                check(d.Id==RunItemsSetup.Id(d.ItemNumber)&&d.VisualPrefab!=null&&d.Icon!=null,"Stable ID, prefab and icon: "+d.ItemNumber);
                bool starter=PassiveModuleCatalog.IsStarter(d.ItemNumber);
                check(d.UnlockPrice==PassiveModuleCatalog.Prices[i]&&d.Purchasable==!starter&&d.UnlockedByDefault==starter,"Correct starter or paid unlock: "+d.ItemNumber);
                check(d.MaxRank==3&&d.Describe(1)!=d.Describe(2)&&d.Describe(2)!=d.Describe(3),"Three meaningful ranks: "+d.ItemNumber);
            }
            var fresh=new RockProgression(bank.Catalog,new Memory(),catalog);
            check(PassiveModuleCatalog.Numbers.Count(n=>fresh.IsArtifactOwned(def(n).Id))==3&&PassiveModuleCatalog.Numbers.All(n=>fresh.IsArtifactOwned(def(n).Id)==PassiveModuleCatalog.IsStarter(n)),"New profiles unlock exactly lamp, cooling and suspension");
            check(!fresh.TryUnlockArtifact(def(5).Id)&&fresh.Balance==0,"Insufficient balance cannot buy a module");
            var storage=new Memory{Json="{\"balance\":3000,\"passiveModulesVersion\":1}"};
            var shop=new RockProgression(bank.Catalog,storage,catalog);
            foreach(int n in PassiveModuleCatalog.Numbers)
            {
                long before=shop.Balance;bool purchased=shop.TryUnlockArtifact(def(n).Id);
                check(PassiveModuleCatalog.IsStarter(n)?!purchased&&shop.Balance==before:purchased&&shop.Balance==before-def(n).UnlockPrice,"Shop charges only for paid modules: "+n);
                before=shop.Balance;check(!shop.TryUnlockArtifact(def(n).Id)&&shop.Balance==before,"Repeated purchase does not charge: "+n);
            }
            var reloaded=new RockProgression(bank.Catalog,storage,catalog);
            check(reloaded.Balance==1300&&PassiveModuleCatalog.Numbers.All(n=>reloaded.IsArtifactOwned(def(n).Id)),"All purchases and remaining wallet persist");
            var legacy=new RockProgression(bank.Catalog,new Memory{Json="{\"balance\":321,\"artifacts\":[\"item_16\"]}"},catalog);
            check(legacy.Balance==321&&new[]{10,14,18,16}.All(n=>legacy.IsArtifactOwned(def(n).Id))&&new[]{5,23,28}.All(n=>!legacy.IsArtifactOwned(def(n).Id)),"Legacy purchases survive without granting extra paid modules");

            using(var f=new KatokBonusesVerification.Fixture())
            {
                check(f.Items.TryTake(def(5))&&f.P.MaxMoves==12&&f.P.CurrentMoves==12&&Mathf.Approximately(f.P.MovementSpeed,9.5f),"Fuel adds 20% capacity, fills delta, applies 5% speed penalty");
                check(f.Items.TryTake(def(23))&&Mathf.Approximately(f.P.MovementSpeed,12)&&Mathf.Approximately(f.P.MoveRecoveryTime,.55f),"Engine speed adds to fuel penalty; recovery costs 10% more");
                check(f.Items.TryTake(def(10))&&Mathf.Approximately(f.P.MoveRecoveryTime,.51f),"Cooling and engine recovery percentages add on one baseline");
                f.Bank.Progression.TryResearch(13);f.Bank.Progression.TryAssignScanSlot(0,13);
                check(f.Items.TryTake(def(36))&&f.P.MaxMoves==11&&f.P.CurrentMoves==11,"Board and fuel percentages add; reduced current capacity is clamped");
                Set(f.P,"criticalHitChancePercent",10f);
                check(f.Items.TryTake(def(15))&&Mathf.Approximately(f.P.CriticalHitChancePercent,15),"Conduit adds percentage points to critical chance");
                check(f.Items.TryTake(def(17))&&Mathf.Approximately(f.P.MovementSpeed,11),"Collector speed penalty stacks with other modules");
                string preview=f.Items.StatPreview(def(5),2);
                check(preview.Contains("11 → 12"),"Choice card previews rounded final capacity");
                check(f.Items.TryTake(def(5))&&f.P.MaxMoves==12&&f.Items.TryTake(def(5))&&f.P.MaxMoves==13,"Duplicate upgrades replace previous rank, not stack it");
                check(!f.Items.TryTake(def(5))&&f.Items.Inventory.Count==6,"Rank III cap and six inventory slots enforced");
                f.Fx.ApplyEffect(RockEffectKind.Speed,Vector3.zero,Vector2Int.down);
                f.Fx.ApplyEffect(RockEffectKind.Shield,Vector3.zero,Vector2Int.down);
                f.Fx.ApplyDestroyedEffect(Rock(10));
                check(Mathf.Approximately(f.Fx.SpeedSeconds,3.75f)&&Mathf.Approximately(f.Fx.ShieldSeconds,7.5f)&&Mathf.Approximately(f.Fx.MoneyComboSeconds,7.5f),"Board extends speed, shield and coin combo clocks");
                f.Items.Clear();f.Fx.Clear();
                check(f.Items.Modifiers.MoveCapacityPercent==0&&f.Items.Modifiers.Speed==1&&f.Items.Modifiers.Recovery==1,"Clearing a run resets all module modifiers");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                check(f.Items.TryTake(def(18)),"Acquire lamp");int xp=0;f.P.ExperienceCollected+=v=>xp+=v.Amount;
                for(int i=0;i<20;i++)f.Items.ResolveDestroyed(Rock(2,1));
                check(xp==22,"Lamp retains fractional XP across twenty direct breaks");
                int before=xp;for(int i=0;i<20;i++)f.Items.ResolveDestroyed(Rock(2,1,true));
                check(xp-before==20,"Lamp bonus excludes secondary destruction");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                check(f.Items.TryTake(def(17)),"Acquire collectors");long coins=f.Bank.Inventory.Coins;
                for(int i=0;i<5;i++)f.Items.ResolveDestroyed(Rock(1));
                check(f.Bank.Inventory.Coins-coins==6,"Five one-coin rocks pay six coins with fractional carry");
                coins=f.Bank.Inventory.Coins;for(int i=0;i<5;i++)f.Items.ResolveDestroyed(Rock(1,secondary:true));
                check(f.Bank.Inventory.Coins-coins==5,"Collector bonus excludes secondary destruction");
                coins=f.Bank.Inventory.Coins;f.Items.ResolveDestroyed(Rock(3));
                check(f.Bank.Inventory.Coins-coins==6,"Five-coin rocks pay module bonus above the base rock cap");
                f.Items.ResolveDestroyed(Rock(1));f.Items.Clear();f.Items.TryTake(def(17));coins=f.Bank.Inventory.Coins;
                for(int i=0;i<4;i++)f.Items.ResolveDestroyed(Rock(1));
                check(f.Bank.Inventory.Coins-coins==4,"Fractional coin carry resets with the run");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                check(f.Items.TryTake(def(28)),"Acquire repair cassette");f.P.TakeDamage(1);
                for(int i=0;i<20;i++)f.Items.ResolveDestroyed(Rock(1,secondary:true));
                check(f.P.CurrentHealth==1&&f.Items.Inventory.Find(28).Counter==0,"Secondary hits do not charge repair");
                for(int i=0;i<19;i++)f.Items.ResolveDestroyed(Rock(1));
                check(f.P.CurrentHealth==1&&f.Items.Inventory.Find(28).Counter==19,"Repair is not premature");
                f.Items.ResolveDestroyed(Rock(1));check(f.P.CurrentHealth==2&&f.Items.Inventory.Find(28).Counter==0,"Twentieth direct break repairs exactly one health");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                var root=new GameObject("Mounted test equipment");root.SetActive(false);root.transform.SetParent(f.Actor.transform,false);
                foreach(int n in PassiveModuleCatalog.Numbers)Object.Instantiate(def(n).VisualPrefab,root.transform,false);
                root.AddComponent<PassiveItemLoadout>();root.SetActive(true);
                var visuals=root.GetComponentsInChildren<PassiveItemVisual>(true);
                check(visuals.Length==11&&visuals.All(v=>!v.gameObject.activeSelf),"Preview equipment is hidden before acquiring items");
                check(f.Items.TryTake(def(5))&&visuals.Count(v=>v.gameObject.activeSelf)==1&&visuals.First(v=>v.ItemNumber==5).gameObject.activeSelf,"Acquiring fuel activates only its mounted prefab");
                f.Items.TryTake(def(18));check(visuals.Count(v=>v.gameObject.activeSelf)==2,"Two acquired modules show two attachments");
                f.Items.Clear();check(visuals.All(v=>!v.gameObject.activeSelf),"Clearing inventory removes every mounted attachment");
            }
            var actualShop=Object.FindFirstObjectByType<RockShopView>(FindObjectsInactive.Include);
            check(actualShop.Cards.Count(c=>!c.IsRock&&PassiveModuleCatalog.Contains(c.Artifact.ItemNumber))==11,"Shop contains all eleven actual module cards");
            var actualView=Object.FindFirstObjectByType<RunItemView>(FindObjectsInactive.Include);
            actualView.Show(true);check(actualView.gameObject.activeInHierarchy,"Starter choice is visible even when UI was hidden in the authoring scene");actualView.Show(false);
            check(profile==PlayerPrefs.GetString("Drill.RockEconomy.v1",""),"Tests leave the real player profile unchanged");
            log.Add("RESULT: "+log.Count+" passed, 0 failed");
        }
        catch(Exception e){log.Add("FAIL "+e);throw;}
        finally{Time.timeScale=time;Directory.CreateDirectory("Tests/PassiveItems");File.WriteAllLines("Tests/PassiveItems/gameplay-verification.txt",log);}
        return log.Last();
    }
}
