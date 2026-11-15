using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Profiling;

// Included only in the disposable verification build, never in the game scene.
public sealed class RunItemsBrowserVerification:MonoBehaviour
{
    [Serializable] private sealed class Result
    {public bool passed,reload;public int checks,failures;public float activeSeconds,averageFps,maxFrameMs;public long memoryAfterWarmup,memoryAtEnd,peakMemory;public string message;}
    private readonly Result result=new Result();
    private bool done;
    private void Check(bool value,string message){result.checks++;if(!value){result.failures++;Debug.Log("ITEM_TEST_FAIL "+message);}}
    private IEnumerator Start()
    {
        IEnumerator run=Run();
        for(;;)
        {
            bool next;try{next=run.MoveNext();}catch(Exception e){result.failures++;result.message=e.ToString();Finish();yield break;}
            if(!next)break;yield return run.Current;
        }
        Finish();
    }
    private IEnumerator Run()
    {
        yield return null;yield return null;
        var p=FindFirstObjectByType<PlayerSystem>();var items=p.GetComponent<RunItemController>();var draft=p.GetComponent<RunItemDraft>();
        var movement=p.GetComponent<PlayerMovement>();var hub=p.GetComponent<HubController>();var economy=FindFirstObjectByType<RockEconomy>();var grid=FindFirstObjectByType<RockGridSpawner>();
        if(long.TryParse(PlayerPrefs.GetString("Drill.Items.Verification.LastBalance",""),out long savedBalance))
        {result.reload=true;Check(economy.Progression.Balance==savedBalance,"wallet restored after a real page reload");result.message="restoredBalance="+economy.Progression.Balance;yield break;}
        var chaser=FindFirstObjectByType<ChazerController>();if(chaser!=null)chaser.enabled=false;
        Check(economy.Artifacts.Count==41,"41 catalog definitions survived IL2CPP stripping");
        hub.RequestLaunch();yield return null;
        Check(draft.IsOpen&&draft.Service.OfferCount==3&&Time.timeScale==0,"starter choice pauses browser gameplay");
        Check(draft.Choose(0)&&!draft.Choose(0),"single starter acquisition");
        float timeout=Time.realtimeSinceStartup+15;
        while(!p.IsPlaying&&Time.realtimeSinceStartup<timeout)yield return null;
        Check(p.IsPlaying,"existing hub departure resumes");
        for(int n=1;n<6;n++)
        {
            p.IncreaseLevel();yield return null;yield return null;
            Check(draft.IsOpen,"level opens choice "+n);
            if(!draft.IsOpen)throw new InvalidOperationException("Missing browser draft");
            int fresh=Array.FindIndex(draft.Service.Offers,0,draft.Service.OfferCount,offer=>items.Inventory.Find(offer.ItemNumber)==null);
            // A full category may offer ranks while the other category still has space.
            while(fresh<0)
            {
                Check(draft.Choose(0),"rank up in the full category");
                p.IncreaseLevel();yield return null;yield return null;
                if(!draft.IsOpen)throw new InvalidOperationException("No draft for an open category");
                fresh=Array.FindIndex(draft.Service.Offers,0,draft.Service.OfferCount,offer=>items.Inventory.Find(offer.ItemNumber)==null);
            }
            draft.Choose(fresh);yield return null;
        }
        Check(items.Inventory.Count==6,"six distinct slots filled");
        for(int n=0;n<13;n++)
        {
            p.IncreaseLevel();yield return null;yield return null;
            if(!draft.IsOpen)break;
            for(int i=0;i<draft.Service.OfferCount;i++)Check(items.Inventory.Find(draft.Service.Offers[i].ItemNumber)!=null,"full inventory offers owned upgrades only");
            draft.Choose(0);yield return null;
        }
        Check(items.Inventory.Count==6&&!draft.IsOpen,"upgrade flow remains bounded");
        // Heavy area build, fixed across browser runs for comparable stress measurements.
        items.Clear();p.GetComponent<PlayerRockEffects>().Clear();p.RestoreHealth();
        int[] heavy={21,32,35,10,14,18};
        for(int i=0;i<heavy.Length;i++)Check(items.TryTake(economy.Artifacts.Get(heavy[i]-1)),"acquire stress item "+heavy[i]);
        for(int rank=0;rank<2;rank++)for(int i=0;i<heavy.Length;i++)Check(items.TryTake(economy.Artifacts.Get(heavy[i]-1)),"upgrade stress item "+heavy[i]);
        long objects=grid.CreatedRockCount;int frames=0;float elapsed=0,step=0;long peak=0;bool warmed=false;
        while(elapsed<300)
        {
            yield return null;float dt=Time.deltaTime;if(dt<=0)continue;elapsed+=dt;frames++;step+=dt;
            if(dt>result.maxFrameMs/1000)result.maxFrameMs=dt*1000;
            if(step>=.16f){step=0;p.RecoverMoves(1);movement.TryMove(frames%19==0?Vector2Int.right:Vector2Int.down);}
            if(!warmed&&elapsed>=30){result.memoryAfterWarmup=Profiler.GetTotalAllocatedMemoryLong();warmed=true;}
            if(frames%120==0)peak=Math.Max(peak,Profiler.GetTotalAllocatedMemoryLong());
            if(draft.IsOpen)throw new InvalidOperationException("Maxed build unexpectedly opened a draft");
        }
        result.activeSeconds=elapsed;result.averageFps=frames/elapsed;result.memoryAtEnd=Profiler.GetTotalAllocatedMemoryLong();result.peakMemory=peak;
        Check(grid.TotalRockCount<=grid.RockObjectLimit,"terrain pool bounded for five active minutes");
        Check(grid.DestroyedRockCount>100,"stress run exercised actual rock destruction");
        Check(items.PendingHitCount<128,"delayed hit queue stays bounded");
        economy.Inventory.AddBonus(9);long before=economy.Progression.Balance;economy.FinishRun();long after=economy.Progression.Balance;economy.FinishRun();
        Check(after-before==economy.Inventory.Coins&&after==economy.Progression.Balance,"WebGL bonus payout exactly once");
        var reload=new RockProgression(economy.Catalog,new PlayerPrefsRockEconomyStorage(),economy.Artifacts);
        Check(reload.Balance==after,"browser storage restores final balance");
        PlayerPrefs.SetString("Drill.Items.Verification.LastBalance",after.ToString());PlayerPrefs.Save();
        result.message="rocks="+grid.DestroyedRockCount+", created="+grid.CreatedRockCount+", active/pool="+grid.TotalRockCount+", initialCreated="+objects;
    }
    private void Finish(){done=true;result.passed=result.failures==0;Debug.Log((result.reload?"RUN_ITEMS_RELOAD_RESULT ":"RUN_ITEMS_BROWSER_RESULT ")+JsonUtility.ToJson(result));}
    private void OnGUI(){if(done)GUI.Label(new Rect(10,10,900,50),"RUN ITEMS: "+(result.passed?"PASS":"FAIL")+" "+result.checks+" checks; "+result.activeSeconds.ToString("F1")+" seconds");}
}
