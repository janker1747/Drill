using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class FirstRunTutorialVerification
{
    private sealed class Memory : IRockEconomyStorage
    {
        public string Json;
        public int Saves;
        public string Load()=>Json;
        public void Save(string json){Json=json;Saves++;}
    }
    private static Memory verificationProfile;
    private const string CarriedProfileKey = "Drill.VerifyTutorialCarriedProfile";
    private const string PlayProfileKey = "Drill.VerifyTutorialPlayProfile";

    // One-shot opt-in for running scene checks with a fresh in-memory profile.
    public static void PlayWithFreshProfile()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Start in Edit Mode.");
        SessionState.EraseString(PlayProfileKey);
        SessionState.SetBool("Drill.VerifyFreshTutorial",true);
        EditorApplication.isPlaying=true;
    }

    public static void CarryVerificationProfile()
    {
        if (!Application.isPlaying || string.IsNullOrEmpty(verificationProfile?.Json))
            throw new InvalidOperationException("Start an isolated verification session first.");
        SessionState.SetString(CarriedProfileKey, verificationProfile.Json);
    }

    public static void PlayWithCarriedProfile()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start in Edit Mode.");
        var json = SessionState.GetString(CarriedProfileKey, "");
        if (string.IsNullOrEmpty(json)) throw new InvalidOperationException("There is no isolated verification profile to carry.");
        SessionState.EraseString(CarriedProfileKey);
        SessionState.SetString(PlayProfileKey, json);
        SessionState.SetBool("Drill.VerifyFreshTutorial", true);
        EditorApplication.isPlaying = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void UseVerificationProfile()
    {
        if(!SessionState.GetBool("Drill.VerifyFreshTutorial",false))return;
        SessionState.EraseBool("Drill.VerifyFreshTutorial");
        var bank=UnityEngine.Object.FindFirstObjectByType<RockEconomy>(FindObjectsInactive.Include);
        verificationProfile=new Memory{Json=SessionState.GetString(PlayProfileKey,"")};
        RockEconomy.VerificationStorage=verificationProfile;
        SessionState.EraseString(PlayProfileKey);
        if(bank!=null)bank.Initialize(bank.Catalog,verificationProfile,bank.Artifacts);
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
        var old=new Memory{Json="{\"hasLastRun\":true,\"bestDepth\":400,\"balance\":12,\"upgrades\":[{\"id\":\"Damage\",\"level\":1}]}"};
        var migrated=new RockProgression(economy.Catalog,old);
        Check(migrated.TutorialCompleted,"Existing players are not forced through first-run onboarding",ref passed);
        Check(migrated.DepthTokenBalance==2&&migrated.NextDepthTokenMilestone==450&&migrated.Balance==12&&
            migrated.UpgradeLevel(PlayerUpgradeStat.Damage)==1&&old.Saves==1,"Migration credits reached marks and preserves coins and upgrades",ref passed);
        Check(new RockProgression(economy.Catalog,old).DepthTokenBalance==2&&old.Saves==1,
            "Migration never repeats on reload",ref passed);
        VerifyDepthTokens(economy,ref passed);
        var interrupted=new Memory{Json="{\"tutorialVersion\":1,\"tutorialCompleted\":false,\"hasLastRun\":true,\"bestDepth\":150}"};
        Check(!new RockProgression(economy.Catalog,interrupted).TutorialCompleted,"Interrupted onboarding remains available next time",ref passed);
        var shortTutorial = new Memory { Json = "{\"tutorialVersion\":1,\"tutorialCompleted\":true,\"tutorialStarterBonus\":365,\"hasLastRun\":true,\"bestDepth\":150,\"balance\":150,\"upgrades\":[{\"id\":\"Damage\",\"level\":1}]}" };
        var recovered = new RockProgression(economy.Catalog,shortTutorial);
        Check(recovered.TutorialAfterFirstRun && !recovered.TutorialCompleted && shortTutorial.Json.Contains("\"tutorialWorkshopFinished\":true") &&
            recovered.Balance == 150 && recovered.UpgradeLevel(PlayerUpgradeStat.Damage) == 1,
            "The shortened tutorial resumes at the dock and preserves a recorded purchase", ref passed);
        recovered.CompleteTutorial();
        Check(new RockProgression(economy.Catalog,shortTutorial).TutorialCompleted,
            "The restored dock lesson completes once", ref passed);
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
        Check(rock!=null&&!afterReload.TryBuyUpgrade(upgrade,PlayerUpgradeStat.Moves)&&afterReload.TryResearch(rock.TypeId)&&
            afterReload.TryUnlockArtifact("item_05")&&afterReload.TryAssignScanSlot(0,rock.TypeId)&&afterReload.Balance>=0,
            "The coin bonus pays for research and the artifact but a permanent upgrade requires a depth token",ref passed);
        afterReload.CompleteTutorial();afterReload=new RockProgression(economy.Catalog,returning);
        Check(afterReload.TutorialCompleted&&!afterReload.TutorialAfterFirstRun,"Completion clears the return marker",ref passed);
        Check(afterReload.PendingCapsuleDemo && afterReload.PendingMoveRockDemo, "A purchase survives until demonstrated",ref passed);
        afterReload.MarkCapsuleOffered();
        afterReload.ReplayTutorial();
        var replay = new RockProgression(economy.Catalog,returning,economy.Artifacts);
        Check(replay.IsTutorialReplay && !replay.TutorialAfterFirstRun && !replay.PendingCapsuleDemo &&
              replay.IsArtifactOwned("item_05") && replay.FindScanSlot(7)==0,"Replay keeps research and loadout",ref passed);
        long wallet = replay.Balance;
        var replayRun = replay.BeginRun(); replayRun.Freeze();
        Check((bool)settle.Invoke(replay,new object[]{replayRun,0f,true}) && replay.TutorialAfterFirstRun &&
              replay.Balance==wallet,"Replay returns to dock without repeating the grant",ref passed);
        replay.SkipTutorial();
        var skipped = new RockProgression(economy.Catalog,returning,economy.Artifacts);
        Check(skipped.TutorialCompleted && !skipped.IsTutorialReplay && !skipped.TutorialAfterFirstRun,
            "Skip is durable and never traps the next launch",ref passed);
        VerifyAssistance(economy,ref passed);
        return passed+" tutorial, assistance and depth-token save checks passed";
    }

    private static void VerifyDepthTokens(RockEconomy economy,ref int passed)
    {
        var normalize = typeof(PlayerSystem).GetMethod("NormalizeDepth", BindingFlags.Static | BindingFlags.NonPublic);
        float Metres(float value) => (float)normalize.Invoke(null, new object[] { value });
        Check(Metres(29.999998f) == 30f && Metres(99.99999f) == 100f && Metres(99.99f) < 100f,
            "Completed cells keep the HUD metre through settlement without rounding real partial travel",ref passed);
        var store=new Memory();
        var profile=new RockProgression(economy.Catalog,store,economy.Artifacts);
        Check(profile.ClaimDepthTokens(99.9f)==0&&profile.ClaimDepthTokens(float.NaN)==0&&
            profile.ClaimDepthTokens(float.PositiveInfinity)==0&&store.Saves==0,"Invalid or sub-threshold depth never awards or saves",ref passed);
        int reentered=-1;
        profile.Changed+=()=>reentered=profile.ClaimDepthTokens(450f);
        Check(profile.ClaimDepthTokens(450f)==3&&reentered==0&&store.Saves==1,
            "Crossing three marks saves once and claims are visible during change notification",ref passed);
        var restored=new RockProgression(economy.Catalog,store,economy.Artifacts);
        Check(restored.DepthTokenBalance==3&&restored.IsDepthTokenClaimed(100)&&restored.IsDepthTokenClaimed(250)&&
            restored.IsDepthTokenClaimed(450)&&restored.NextDepthTokenMilestone==700&&restored.ClaimDepthTokens(450f)==0,
            "An unfinished run's tokens survive reload and repeat visits award nothing",ref passed);
        var upgrade=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>(FindObjectsInactive.Include).UpgradeCatalog;
        Check(restored.DepthTokenUpgradePrice(PlayerUpgradeStat.Moves)==1&&restored.TryBuyUpgrade(upgrade,PlayerUpgradeStat.Moves)&&
            restored.DepthTokenUpgradePrice(PlayerUpgradeStat.Moves)==2&&restored.TryBuyUpgrade(upgrade,PlayerUpgradeStat.Moves),
            "Permanent upgrade prices advance from one to two tokens",ref passed);
        Check(restored.DepthTokenBalance==0&&restored.Balance==0&&!restored.TryBuyUpgrade(upgrade,PlayerUpgradeStat.Damage),
            "Spending tokens leaves the coin wallet alone and rejects unaffordable purchases",ref passed);
        var run=restored.BeginRun();
        run.Freeze();
        Check(restored.Settle(run,700f)&&restored.DepthTokenBalance==1&&restored.IsDepthTokenClaimed(700),
            "A milestone reached on the finishing step settles with the run",ref passed);
        Check(!restored.Settle(run,700f)&&restored.ClaimDepthTokens(700f)==0&&restored.DepthTokenBalance==1,
            "Repeated finish and live notifications cannot duplicate a claim",ref passed);

        long authoredCost=0;
        for(int i=0;i<upgrade.Count;i++)
        {
            var entry=upgrade.Get(i);
            for(int level=0;level<entry.maxLevels;level++)
                authoredCost+=PlayerUpgradeCatalog.DepthTokenPrice(level);
        }
        var all = new RockProgression(economy.Catalog, new Memory());
        Check(all.ClaimDepthTokens(1000)==5 && all.ClaimDepthTokens(1599)==0 && all.ClaimDepthTokens(8999)==8 &&
              all.ClaimDepthTokens(9000)==2 && all.ClaimDepthTokens(9000)==0, "Five hooks, then spaced rewards and doubles",ref passed);
        all.ClaimDepthTokens(42000);
        Check(all.DepthTokenBalance==authoredCost && all.NextDepthTokenMilestone==0,
            "The finite milestone schedule funds every authored upgrade tier",ref passed);
        for (int i=0;i<upgrade.Count;i++)
        {
            var entry=upgrade.Get(i);
            for(int n=0;n<entry.maxLevels;n++)
                if (!all.TryBuyUpgrade(upgrade,entry.stat)) throw new InvalidOperationException("Unreachable tier "+entry.Id);
            Check(!all.TryBuyUpgrade(upgrade,entry.stat),"No overspending on "+entry.Id,ref passed);
        }
        Check(all.DepthTokenBalance==0, "Buying the entire catalog spends exactly the lifetime supply",ref passed);
        var old = new Memory {Json="{\"bestDepth\":750,\"depthTokenBalance\":1,\"claimedDepthTokenMilestones\":[100,400,750]}"};
        var converted=new RockProgression(economy.Catalog,old);
        Check(converted.DepthTokenBalance==2 && converted.NextDepthTokenMilestone==1000 &&
            new RockProgression(economy.Catalog,old).DepthTokenBalance==2 && old.Saves==1,
            "Old spent tokens remain spent and new early marks pay the difference once",ref passed);
        var interrupted = new Memory {Json="{\"bestDepth\":100,\"depthTokenBalance\":2,\"claimedDepthTokenMilestones\":[100,400]}"};
        var kept = new RockProgression(economy.Catalog,interrupted);
        Check(kept.DepthTokenBalance==2 && kept.ClaimDepthTokens(400)==0 && kept.NextDepthTokenMilestone==450,
            "An unfinished legacy run cannot be farmed by reopening it",ref passed);
        var veteran = new Memory {Json="{\"bestDepth\":5000,\"depthTokenBalance\":7,\"claimedDepthTokenMilestones\":[100,400,750,1200,1800,2500,3000,3500,4000,4500,5000]}"};
        var grandfathered = new RockProgression(economy.Catalog,veteran);
        Check(grandfathered.DepthTokenBalance==7 && grandfathered.NextDepthTokenMilestone==6000,
            "Veterans retain their entire wallet even when the new schedule pays less",ref passed);
    }

    private static void VerifyAssistance(RockEconomy economy, ref int passed)
    {
        var memory = new Memory();
        var p = new RockProgression(economy.Catalog,memory);
        void Finish(float depth, int rocks = 12)
        {
            var run = p.BeginRun();
            for(int i=0;i<rocks;i++) run.Record(1,0,1);
            run.Freeze();
            if (!p.Settle(run,depth) || p.Settle(run,depth)) throw new InvalidOperationException("Settlement guard");
            p = new RockProgression(economy.Catalog,memory);
        }
        Finish(600);
        Finish(510); Finish(490); Finish(15); Finish(599,0); Finish(150);
        Check(p.AssistTier==0,"Very short runs, empty travel and early exits give no extra assistance",ref passed);
        Finish(555); Check(p.AssistTier==1,"Third serious miss enables an opportunity",ref passed);
        Finish(510); Check(p.AssistTier==2,"Fourth miss offers a support item",ref passed);
        Finish(585); Check(p.AssistTier==3,"Fifth miss opens a side route",ref passed);
        Finish(600); Check(p.AssistTier==3,"Matching the record does not reset or stack help",ref passed);
        Finish(625); Check(p.AssistTier==0 && p.PreviousBestDepth==600 && p.BestDepth==625,
            "Record resets help and preserves the exact gain",ref passed);
        Finish(1326); Finish(552); Finish(552); Finish(552);
        Check(p.AssistTier==1 && p.AssistDepth==552 && p.BestDepth==1326,
            "The route targets a repeated barrier below an unusually high record",ref passed);
    }
    private static void Check(bool result,string name,ref int count)
    {if(!result)throw new InvalidOperationException(name);count++;}
}
