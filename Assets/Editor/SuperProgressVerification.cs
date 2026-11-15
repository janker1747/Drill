using System;
using System.Text;
using UnityEngine;

public static class SuperProgressVerification
{
    private sealed class Memory : IRockEconomyStorage
    {public string Json="{\"balance\":100000}";public string Load()=>Json;public void Save(string json)=>Json=json;}
    public static string Run()
    {
        var economy=UnityEngine.Object.FindFirstObjectByType<RockEconomy>();
        var memory=new Memory();var p=new RockProgression(economy.Catalog,memory,economy.Artifacts);var log=new StringBuilder();
        void Check(bool ok,string label)=>log.Append(ok?"PASS ":"FAIL ").AppendLine(label);
        Check(!p.SuperUnlocked(0)&&!p.BuySuper(0),"Locked upgrades cannot be purchased");
        p.RecordSuperDepth(4999);Check(!p.SuperUnlocked(0),"5000m threshold does not open early");
        p.RecordSuperDepth(5000);Check(p.SuperUnlocked(0)&&!p.SuperUnlocked(1),"First unlock at 5000m");
        long balance=p.Balance;Check(p.BuySuper(0)&&p.Balance==balance-5000&&p.SuperEnabled(0),"Purchase spends coins once and enables upgrade");
        Check(!p.BuySuper(0),"Cannot repurchase an owned upgrade");
        Check(p.EnableSuper(0,false)&&!p.SuperEnabled(0),"Owned upgrade can be switched off");
        p.RecordSuperDepth(5999);Check(!p.SuperUnlocked(3)&&!p.BuySuper(3),"Continuous drive stays locked below 6000m");
        Check(p.RecordSuperDepth(6000)&&p.SuperUnlocked(3)&&!p.SuperUnlocked(1),"6000m unlocks only the new drive");
        var driveReload=new RockProgression(economy.Catalog,memory,economy.Artifacts);
        balance=driveReload.Balance;
        Check(driveReload.BuySuper(3)&&driveReload.Balance==balance-6000&&driveReload.SuperEnabled(3),"Continuous drive can be bought after reload and enables on purchase");
        Check(!driveReload.BuySuper(3)&&driveReload.EnableSuper(3,false),"Continuous drive cannot be repurchased and can be disabled");
        p=driveReload;
        p.RecordSuperDepth(10000);Check(p.SuperUnlocked(1)&&!p.SuperUnlocked(2),"Second unlock at 10000m");
        p.RecordSuperDepth(15000);Check(p.SuperUnlocked(2),"Third unlock at 15000m");
        var reload=new RockProgression(economy.Catalog,memory,economy.Artifacts);
        Check(reload.SuperUnlocked(2)&&reload.SuperOwned(0)&&!reload.SuperEnabled(0),"Unlock, purchase and disabled state persist");
        Check(reload.SuperOwned(3)&&!reload.SuperEnabled(3)&&reload.EnableSuper(3,true),"The new drive persists and can be re-enabled");
        var legacy=new RockProgression(economy.Catalog,new Memory{Json="{\"balance\":6000,\"superMilestone\":2}"},economy.Artifacts);
        Check(legacy.SuperUnlocked(3)&&legacy.BuySuper(3),"A legacy 10000m milestone qualifies for the new drive");
        return log.ToString();
    }
}
