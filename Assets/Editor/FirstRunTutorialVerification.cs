using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class FirstRunTutorialVerification
{
    private sealed class Memory : IRockEconomyStorage
    {
        public string Json;
        public string Load()=>Json;
        public void Save(string json)=>Json=json;
    }
    public static string Run()
    {
        var economy=UnityEngine.Object.FindFirstObjectByType<RockEconomy>(FindObjectsInactive.Include);
        if(economy==null||economy.Catalog==null)throw new InvalidOperationException("Open the game scene.");
        int passed=0;
        var fresh=new Memory();var first=new RockProgression(economy.Catalog,fresh);
        Check(!first.TutorialCompleted,"Fresh players receive onboarding",ref passed);
        first.CompleteTutorial();Check(first.TutorialCompleted&&fresh.Json.Contains("\"tutorialCompleted\":true"),"Completion is persisted",ref passed);
        var reopened=new RockProgression(economy.Catalog,fresh);Check(reopened.TutorialCompleted,"Completed tutorial stays completed",ref passed);
        var old=new Memory{Json="{\"hasLastRun\":true,\"bestDepth\":150}"};
        Check(new RockProgression(economy.Catalog,old).TutorialCompleted,"Existing players are not forced through first-run onboarding",ref passed);
        var interrupted=new Memory{Json="{\"tutorialVersion\":1,\"tutorialCompleted\":false,\"hasLastRun\":true,\"bestDepth\":150}"};
        Check(!new RockProgression(economy.Catalog,interrupted).TutorialCompleted,"Interrupted onboarding remains available next time",ref passed);
        var returning=new Memory();var returningProgress=new RockProgression(economy.Catalog,returning,economy.Artifacts);
        var run=returningProgress.BeginRun();run.Freeze();
        var settle=typeof(RockProgression).GetMethod("Settle",BindingFlags.Instance|BindingFlags.NonPublic);
        Check((bool)settle.Invoke(returningProgress,new object[]{run,0f,true})&&returningProgress.Balance==365,
            "The first finished run pays the starter bonus even without loot",ref passed);
        Check(!(bool)settle.Invoke(returningProgress,new object[]{run,0f,true})&&returningProgress.Balance==365,
            "Repeated settlement cannot pay the starter bonus twice",ref passed);
        var afterReload=new RockProgression(economy.Catalog,returning,economy.Artifacts);
        Check(afterReload.TutorialAfterFirstRun&&!afterReload.TutorialCompleted,"First run resumes at the workshop after reload",ref passed);
        var nextRun=afterReload.BeginRun();nextRun.Freeze();
        Check((bool)settle.Invoke(afterReload,new object[]{nextRun,0f,true})&&afterReload.Balance==365,
            "Later descents pay no starter bonus",ref passed);
        var rock=economy.Catalog.Find(7);
        var upgrade=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>(FindObjectsInactive.Include).UpgradeCatalog;
        Check(rock!=null&&afterReload.TryBuyUpgrade(upgrade,PlayerUpgradeStat.Moves)&&afterReload.TryResearch(rock.TypeId)&&
            afterReload.TryUnlockArtifact("item_05")&&afterReload.Balance==0&&afterReload.TryAssignScanSlot(0,rock.TypeId),
            "The starter bonus pays for the demonstrated upgrade, rock and artifact and the rock fits the free slot",ref passed);
        afterReload.CompleteTutorial();afterReload=new RockProgression(economy.Catalog,returning);
        Check(afterReload.TutorialCompleted&&!afterReload.TutorialAfterFirstRun,"Completion clears the return marker",ref passed);
        return passed+"/11 tutorial save checks passed";
    }
    private static void Check(bool result,string name,ref int count)
    {if(!result)throw new InvalidOperationException(name);count++;}
}
