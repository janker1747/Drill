using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class KatokBonusesVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
    static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,F).GetValue(o);
    static void Property(object o,string n,object v)=>o.GetType().GetProperty(n,F).SetValue(o,v);
    static void Call(object o,string n,params object[] v)=>o.GetType().GetMethod(n,F).Invoke(o,v);
    static readonly List<string> log=new();
    static void Check(bool ok,string message)=>log.Add((ok?"PASS ":"FAIL ")+message);
    sealed class Memory:IRockEconomyStorage
    {public string Json="{\"balance\":1000}";public string Load()=>Json;public void Save(string v)=>Json=v;}
    public sealed class Fixture:IDisposable
    {
        public GameObject Root,Actor;public PlayerSystem P;public PlayerMovement M;public RunPauseController Pause;
        public PlayerRockEffects Fx;public PlayerPursuitStatus S;public RunItemController Items;public ChazerController C;
        public KatokRunBonuses B;public KatokBonusCatalog Config;public Camera Camera;public RockEconomy Bank;
        readonly RenderTexture texture;
        public Fixture()
        {
            var real=Object.FindFirstObjectByType<KatokRunBonuses>();var bank=Object.FindFirstObjectByType<RockEconomy>();
            Config=Object.Instantiate(real.Catalog);Config.pairChance=Config.tripleChance=0;
            Config.openingMilestones=Array.Empty<float>(); // Isolate uniform-spacing regressions from the authored opening schedule.
            Config.repeatingIntervals=Array.Empty<float>();
            Config.milestoneMeters=1000;
            Config.missChanceIncrease=0; // Controlled no-match fixtures do not build pity.
            Root=new GameObject("Katok bonus fixture");Root.SetActive(false);
            Actor=new GameObject("Isolated player");Actor.transform.SetParent(Root.transform,false);Actor.transform.position=new Vector3(40000,0,0);
            P=Actor.AddComponent<PlayerSystem>();M=Actor.AddComponent<PlayerMovement>();Pause=Actor.AddComponent<RunPauseController>();
            Fx=Actor.AddComponent<PlayerRockEffects>();S=Actor.AddComponent<PlayerPursuitStatus>();Items=Actor.AddComponent<RunItemController>();
            var bg=new GameObject("Memory bank");bg.transform.SetParent(Root.transform,false);Bank=bg.AddComponent<RockEconomy>();Bank.Initialize(bank.Catalog,new Memory(),bank.Artifacts);
            var enemy=Object.Instantiate(real.gameObject,Root.transform,false);enemy.transform.position=Actor.transform.position+Vector3.up*9;
            C=enemy.GetComponent<ChazerController>();B=enemy.GetComponent<KatokRunBonuses>();
            foreach(var r in enemy.GetComponentsInChildren<SpriteRenderer>(true))if(r.sprite!=null)r.enabled=true;
            var world=Object.Instantiate(GameObject.Find("Katok Bonus VFX"),Root.transform,false);
            foreach(string field in new[]{"rocket","rocketExhaust","warningIcon","turboExhaust"})Set(B,field,world.transform.Find(Get<SpriteRenderer>(real,field).name).GetComponent<SpriteRenderer>());
            foreach(string field in new[]{"targetOutline","targetCountdown","impactOutline"})Set(B,field,world.transform.Find(Get<LineRenderer>(real,field).name).GetComponent<LineRenderer>());
            var cg=new GameObject("Isolated camera");cg.transform.SetParent(Root.transform,false);Camera=cg.AddComponent<Camera>();
            Camera.orthographic=true;Camera.orthographicSize=22;Camera.aspect=.56f;Camera.cullingMask=1<<31;
            texture=new RenderTexture(224,400,16);Camera.targetTexture=texture;Camera.transform.position=Actor.transform.position+new Vector3(0,3,-10);
            var grid=Object.FindFirstObjectByType<RockGridSpawner>();
            Set(P,"economy",Bank);Set(P,"maxMoves",10);Set(P,"maxHealth",2);Set(P,"moveRecoveryTime",.5f);Set(P,"movementSpeed",10f);
            Set(M,"playerSystem",P);Set(M,"rockSpawner",grid);Set(M,"boundsCamera",Camera);
            Set(Fx,"player",P);Set(Fx,"grid",grid);Set(Fx,"catalog",bank.Catalog);Set(Fx,"economy",Bank);Set(Fx,"pursuer",C);
            Set(Items,"player",P);Set(Items,"grid",grid);Set(Items,"economy",Bank);Set(Items,"rockEffects",Fx);
            Set(S,"player",P);Set(S,"movement",M);Set(S,"catalog",Config);Set(S,"source",B);
            Set(C,"playerSystem",P);Set(C,"playerMovement",M);Set(C,"rockSpawner",grid);Set(C,"logDamage",false);
            Set(B,"catalog",Config);Set(B,"player",P);Set(B,"movement",M);Set(B,"controller",C);Set(B,"statuses",S);Set(B,"pause",Pause);Set(B,"gameCamera",Camera);
            var animation=enemy.GetComponent<KatokAnimation>();Set(animation,"playerSystem",P);Set(animation,"gameCamera",Camera);
            Set(Bank,"player",P);
            foreach(var t in Root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
            Root.SetActive(true);
            // Most ability fixtures share a read-only grid. Terrain impact
            // tests bind their own isolated spawner explicitly.
            Set(B,"rockSpawner",null);
            P.enabled=M.enabled=Items.enabled=false;
            Set(P,"rockSpawner",null);Set(M,"hub",null);Set(M,"metaProgressionMenu",null);Set(M,"rockShop",null);Set(M,"itemDraft",null);
            foreach(string field in new[]{"extraMoves","extraDamage","extraHealth"})Set(P,field,0);Set(P,"extraMovementSpeed",0f);Set(P,"extraRecovery",0f);
            Property(P,"CurrentMoves",10);Property(P,"CurrentHealth",2);
            Call(P,"BeginRun");Call(P,"CompleteRunStart",false);Call(C,"Start");
            C.transform.position=Actor.transform.position+Vector3.up*9;Property(C,"IsChasing",true);Call(C,"SetVisible",true);
            C.enabled=false;Time.timeScale=1;
        }
        public void ReadyRocket(KatokBonusKind kind,int rank=1)
        {
            Set(M,"lastTravelDirection",Vector2Int.zero);Set(M,"lastTravelAt",float.NegativeInfinity);
            S.Clear();Fx.Clear();Property(C,"StoppedSeconds",0f);Property(C,"CooldownRemaining",0f);Property(C,"IsRetreating",false);
            Actor.transform.position=new Vector3(40000,0,0);C.transform.position=Actor.transform.position+Vector3.up*9;
            B.Run.Grant(kind,rank);Set(B,"weaponCursor",(int)kind);Set(B,"rocketWait",0f);Set(B,"gap",0f);
            Property(B,"HasProjectile",false);Property(B,"IsWinding",false);Set(B,"impactSeconds",0f);
            Property(B,"SalvoRemaining",0);
        }
        public void Fire()
        {B.AdvanceAbilities(.01f);B.AdvanceAbilities(Get<float>(B,"windup"));}
        public void Dispose()
        {Root.SetActive(false);Camera.targetTexture=null;Object.DestroyImmediate(Root);texture.Release();Object.DestroyImmediate(texture);Object.DestroyImmediate(Config);}
    }
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode in hub.");
        log.Clear();string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");
        var mainPlayer=Object.FindFirstObjectByType<PlayerSystem>();int health=mainPlayer.CurrentHealth;
        var wallet=Object.FindFirstObjectByType<RockEconomy>();long balance=wallet.Progression.Balance;
        float oldTime=Time.timeScale;
        try
        {
            var config=AssetDatabase.LoadAssetAtPath<KatokBonusCatalog>(KatokBonusesSetup.ConfigPath);
            Check(config.entries.Length==8&&config.entries.All(e=>e!=null&&e.icon!=null)&&config.exhaustFrames.Length==18,"Eight configured bonuses and 18 original exhaust frames");
            Check(new[]{2,3,4,5,6,7}.All(i=>AssetDatabase.GetAssetPath(config.entries[i].icon).EndsWith("DigAssets_Sheet-export.png")),"All six rockets reference the existing atlas");
            int zero=0,pair=0,triple=0;
            for(int a=0;a<8;a++)for(int b=0;b<8;b++)for(int c=0;c<8;c++)
            {
                KatokBonusRun.Evaluate((KatokBonusKind)a,(KatokBonusKind)b,(KatokBonusKind)c,out var kind,out int rank);
                if(rank==0)zero++;else if(rank==1)pair++;else triple++;
                if(rank>0&&((int)kind!=a&&(int)kind!=b))throw new Exception("Wrong matching symbol");
            }
            Check(zero==336&&pair==168&&triple==8,"All 512 reel combinations classify correctly");
            var run=new KatokBonusRun(42);run.ObserveDepth(399,config);Check(run.Pending==0,"No spin before 400m");
            run.ObserveDepth(400,config);run.ObserveDepth(300,config);Check(run.Pending==1,"Backtracking does not retrigger 400m");
            run.ObserveDepth(3500,config);run.Roll(config);Check(run.Resolve()&&!run.Resolve()&&run.Pending==11,"Skipped opening and cyclic milestones queue; a result settles only once");
            run.Grant(KatokBonusKind.Ice,2);Check(!run.Grant(KatokBonusKind.Ice,1)&&run.Rank(KatokBonusKind.Ice)==2,"Enhanced replaces normal and cannot downgrade");
            for(int i=0;i<8;i++)run.Grant((KatokBonusKind)i,2,config.maximumRocketsPerSalvo);run.Roll(config);Check(run.ResultRank==0,"All-max pool still produces a safe no-match result");
            var random=new KatokBonusRun(2317);int pairs=0,triples=0;for(int i=0;i<10000;i++){random.Roll(config);if(random.ResultRank==1)pairs++;if(random.ResultRank==2)triples++;}
            Check(pairs>3300&&pairs<3700&&triples>400&&triples<600,"Configured 60/35/5 result distribution");
            using(var f=new Fixture())
            {
                f.B.Run.ObserveDepth(2100,f.Config);Check(f.B.BeginSpin()&&Time.timeScale>0&&f.Pause.Reasons==RunPauseReason.None,"Milestone starts non-modal spin without a pause reason");
                f.B.AdvanceSpin(.5f);Check(f.B.Run.CompletedMilestones==0,"Result not awarded during reel motion");
                Check(Time.timeScale==1&&f.Pause.Reasons==RunPauseReason.None,"Normal spin leaves gameplay at full speed");
                f.Pause.Set(RunPauseReason.Focus,true);f.B.AdvanceSpin(10);Check(f.B.SpinElapsed==.5f,"Focus loss suspends the unscaled spin");
                f.Pause.Set(RunPauseReason.Focus,false);f.B.AdvanceSpin(f.Config.spinSeconds);Check(f.B.Run.CompletedMilestones==1&&f.B.ResultVisible,"Result awards exactly once after the last reel");
                f.B.AdvanceSpin(10);Check(!f.B.IsSpinning&&Time.timeScale==1&&f.B.Run.Pending==1,"Exit keeps full speed and the next milestone queued");
                f.B.Run.Grant(KatokBonusKind.Motor,1);Check(Mathf.Approximately(f.B.SpeedMultiplier,1.1f),"Motor I +10%");
                f.B.Run.Grant(KatokBonusKind.Motor,2);Check(Mathf.Approximately(f.B.SpeedMultiplier,1.2f),"Motor II +20%");
                f.B.Run.Grant(KatokBonusKind.Turbo,2);Property(f.B,"TurboSeconds",2.5f);f.B.ApplyMark(2);
                Check(Mathf.Approximately(f.B.SpeedMultiplier,1.65f),"Combined engine/boost/mark capped at +65%");
                f.B.AdvanceAbilities(6);Check(Mathf.Approximately(f.B.SpeedMultiplier,1.2f),"Temporary speed expires without altering baseline");
                float speed=f.P.MovementSpeed,recovery=f.P.MoveRecoveryTime;int hp=f.P.CurrentHealth;
                Check(f.S.ApplyRocket(KatokBonusKind.Slime,2)&&Mathf.Approximately(f.P.MovementSpeed,speed*.6f),"Strong slime slows actual player speed by 40%");
                Check(f.S.ApplyRocket(KatokBonusKind.Heat,2)&&Mathf.Approximately(f.P.MoveRecoveryTime,recovery*1.5f),"Strong heat increases actual recovery interval by 50%");
                f.S.Advance(4);Check(f.P.MovementSpeed==speed&&f.P.MoveRecoveryTime==recovery,"Expiration restores original speed/recovery");
                f.Fx.ApplyEffect(RockEffectKind.Speed,Vector3.zero,Vector2Int.down);f.S.ApplyRocket(KatokBonusKind.Slime,1);
                Check(Mathf.Approximately(f.P.MovementSpeed,speed*1.3f*.75f),"Hostile slow composes with positive rock speed");f.Fx.Clear();f.S.Clear();
                Property(f.P,"CurrentMoves",1);f.S.ApplyRocket(KatokBonusKind.Drain,2);f.S.ApplyRocket(KatokBonusKind.Drain,2);
                Check(f.P.CurrentMoves==0&&f.P.CurrentHealth==hp,"Drain clamps at zero and never damages health");Property(f.P,"CurrentMoves",10);
                foreach(var kind in new[]{KatokBonusKind.Ice,KatokBonusKind.Slime,KatokBonusKind.Drain,KatokBonusKind.Heat,KatokBonusKind.Mark})
                {
                    f.S.Clear();f.Fx.ApplyEffect(RockEffectKind.Shield,Vector3.zero,Vector2Int.down);int moves=f.P.CurrentMoves;
                    Check(!f.S.ApplyRocket(kind,2)&&!f.Fx.HasShield&&f.P.CurrentMoves==moves&&!f.S.IsFrozen&&f.S.SlimeSeconds==0&&f.S.HeatSeconds==0&&f.S.MarkSeconds==0,"Shield absorbs "+kind+" and its entire effect");
                }
                f.S.Clear();Check(f.S.ApplyRocket(KatokBonusKind.Ice,1)&&!f.M.TryMove(Vector2Int.down),"Ice prevents starting new steps");
                f.S.Advance(.4f);Check(!f.S.IsFrozen&&!f.S.ApplyRocket(KatokBonusKind.Ice,2),"Two-second post-freeze immunity prevents chains");
                f.S.Advance(2);Check(f.S.ApplyRocket(KatokBonusKind.Ice,2)&&Mathf.Approximately(f.S.FrozenSeconds,.7f),"Strong ice applies after immunity");f.S.Clear();
                // Pause/resume a real DOTween step without paying or rounding twice.
                f.M.enabled=true;Property(f.P,"CurrentMoves",10);Vector3 start=f.Actor.transform.position;
                bool accepted=f.M.TryMove(Vector2Int.down);var sequence=Get<Sequence>(f.M,"moveSequence");
                Check(accepted&&sequence!=null,"Real grid step starts in isolated open space");
                if(sequence!=null)
                {
                    sequence.SetUpdate(UpdateType.Manual);DOTween.ManualUpdate(.02f,.02f);int moves=f.P.CurrentMoves;
                    f.S.ApplyRocket(KatokBonusKind.Ice,1);float elapsed=sequence.Elapsed();Vector3 frozen=f.Actor.transform.position;
                    DOTween.ManualUpdate(.2f,.2f);Check(f.Actor.transform.position==frozen&&sequence.Elapsed()==elapsed,"Ice freezes an in-flight tween without snapping off grid");
                    f.S.Advance(.4f);DOTween.ManualUpdate(.2f,.2f);
                    Check(f.Actor.transform.position==start+Vector3.down*f.M.CellSize.y&&f.P.CurrentMoves==moves,"Thaw completes the same cell with no second move cost");
                }
                f.M.enabled=false;f.S.Clear();
                f.ReadyRocket(KatokBonusKind.Ice);f.B.AdvanceAbilities(.01f);var aim=f.B.AimPosition;
                Check(f.B.IsWinding,"Rocket has a visible preparation interval");f.Actor.transform.position+=Vector3.right*3;
                f.B.AdvanceAbilities(Get<float>(f.B,"windup"));Check(f.B.HasProjectile&&f.B.AimPosition==aim,"Launch retains marked aim after player moves");
                f.B.AdvanceAbilities(1);Check(!f.S.IsFrozen,"Side step dodges the fixed landing area");
                foreach(var kind in new[]{KatokBonusKind.Ice,KatokBonusKind.Slime,KatokBonusKind.Drain,KatokBonusKind.Heat,KatokBonusKind.Mark})
                {
                    f.ReadyRocket(kind,2);Property(f.P,"CurrentMoves",10);f.Fire();int before=f.B.ProjectileHits;f.B.AdvanceAbilities(1);
                    Check(f.B.ProjectileHits==before+1&&f.P.CurrentHealth==hp,"Landing area applies "+kind+" without HP damage");
                }
                f.ReadyRocket(KatokBonusKind.Ice);f.B.AdvanceAbilities(.01f);f.C.enabled=true;Property(f.C,"StoppedSeconds",0f);
                f.C.StopFor(3);Check(!f.B.IsWinding&&f.C.IsStopped,"Luzhnyak-duration stop interrupts preparation synchronously");
                Property(f.C,"StoppedSeconds",0f);Property(f.B,"TurboSeconds",2);f.C.StopFor(1);
                Check(f.B.TurboSeconds==0,"Krikvartz-duration stop cancels active turbo");f.C.enabled=false;
                f.ReadyRocket(KatokBonusKind.Ice);f.C.transform.position+=Vector3.right*1000;int shots=f.B.ShotsFired;f.B.AdvanceAbilities(.01f);
                Check(f.B.IsWinding&&f.B.ShotsFired==shots&&Get<LineRenderer>(f.B,"targetOutline").enabled,"Offscreen Katok can prepare a rocket with a visible warning before firing");
                f.ReadyRocket(KatokBonusKind.Ice);f.B.AdvanceAbilities(.01f);float wind=Get<float>(f.B,"windup");f.B.AdvanceAbilities(0);
                Check(Get<float>(f.B,"windup")==wind,"Gameplay pause freezes weapon timers");
                int objects=f.Root.GetComponentsInChildren<Transform>(true).Length;
                f.B.Interrupt();Set(f.B,"gap",100000f);long allocated=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<10000;i++)f.B.AdvanceAbilities(.000001f);
                long bytes=GC.GetAllocatedBytesForCurrentThread()-allocated;
                Check(bytes==0&&objects==f.Root.GetComponentsInChildren<Transform>(true).Length,"10,000 weapon updates allocate "+bytes+" bytes and no objects");
                f.B.Run.ObserveDepth(4000,f.Config);f.B.BeginSpin();f.P.TakeDamage(999);
                Check(!f.B.IsSpinning&&!f.B.HasProjectile,"Death cancels spin and projectiles");
            }
            Check(save==PlayerPrefs.GetString("Drill.RockEconomy.v1","")&&balance==wallet.Progression.Balance&&health==mainPlayer.CurrentHealth,"Real wallet/save/health unchanged");
            using(var f=new Fixture())
            {
                f.M.enabled=true;Property(f.M,"TrailFollower",f.C);Set(f.P,"startY",498f);
                f.M.TryMove(Vector2Int.down);var sequence=Get<Sequence>(f.M,"moveSequence");
                sequence.SetUpdate(UpdateType.Manual);DOTween.ManualUpdate(.3f,.3f);
                Check(f.B.IsSpinning&&f.P.MaximumDepth==1002&&Time.timeScale>0,"Crossing 1000m starts spin without stopping at the completed grid cell");
                f.B.AdvanceSpin(.5f);int moves=f.P.CurrentMoves;
                Check(f.M.TryMove(Vector2Int.down)&&f.P.CurrentMoves==moves-1,"Player can start and pay for the next step during a spin");
                sequence=Get<Sequence>(f.M,"moveSequence");sequence.SetUpdate(UpdateType.Manual);var position=f.Actor.transform.position;
                DOTween.ManualUpdate(.04f,.16f);Check(f.Actor.transform.position!=position&&f.M.IsMoving,"Real player tween keeps moving during spin");
                DOTween.ManualUpdate(.4f,.4f);
                f.B.AdvanceSpin(f.B.PresentationSeconds+.1f);
                Check(!f.B.IsSpinning&&!f.M.IsMoving&&Time.timeScale==1,"Spin exit does not create or replay a movement step");
                f.ReadyRocket(KatokBonusKind.Ice,1);f.Fire();f.B.Run.Grant(KatokBonusKind.Ice,2);f.B.AdvanceAbilities(1);
                Check(Mathf.Approximately(f.S.FrozenSeconds,.4f),"In-flight rocket keeps its launch rank when a bonus upgrades");
            }
            using(var f=new Fixture())
            {
                Time.timeScale=.8f;f.B.Run.ObserveDepth(1000,f.Config);f.B.BeginSpin();f.B.AdvanceSpin(.5f);
                Check(Mathf.Approximately(Time.timeScale,.8f),"Spin preserves a non-default game speed");
                f.Pause.PulseHitSlowdown(.15f,.05f,.1f);Check(Mathf.Approximately(Time.timeScale,.12f),"Hit pulse still slows gameplay during a spin");
                f.Pause.CancelHitSlowdown();Check(Mathf.Approximately(Time.timeScale,.8f),"Finishing a hit pulse restores the baseline");
                f.Pause.Set(RunPauseReason.Focus,true);float elapsed=f.B.SpinElapsed;f.B.AdvanceSpin(10);
                Check(Time.timeScale==0&&f.B.SpinElapsed==elapsed,"Real focus pause freezes spin and gameplay");
                f.Pause.Set(RunPauseReason.Focus,false);Check(Mathf.Approximately(Time.timeScale,.8f),"Returning focus resumes at the baseline");
                f.B.AdvanceSpin(f.B.PresentationSeconds-.5f-f.Config.exitSeconds*.5f);
                Check(Mathf.Approximately(Time.timeScale,.8f),"Reel exit leaves the baseline untouched");
                f.B.AdvanceSpin(1);Check(!f.B.IsSpinning&&Mathf.Approximately(Time.timeScale,.8f),"Spin completion leaves the baseline untouched");
                Time.timeScale=1;f.B.Run.ObserveDepth(2000,f.Config);f.B.BeginSpin();f.B.AdvanceSpin(.5f);
                f.ReadyRocket(KatokBonusKind.Ice);f.Fire();var before=f.B.ProjectilePosition;f.B.AdvanceAbilities(.03f);
                Check(f.B.IsSpinning&&f.B.HasProjectile&&f.B.ProjectilePosition!=before,"Enemy projectiles advance while reels spin");
                f.Pause.Set(RunPauseReason.ItemChoice,true);Call(f.B,"EndRun");
                Check(Time.timeScale==0&&f.Pause.Reasons==RunPauseReason.ItemChoice,"Cancelling spin never releases another pause");
                f.Pause.Set(RunPauseReason.ItemChoice,false);Check(Time.timeScale==1,"Pause after cancelled spin restores full rate");
                f.M.enabled=true;Property(f.M,"TrailFollower",f.C);Set(f.P,"startY",498f);Set(f.M,"dashDirection",Vector2Int.down);Set(f.M,"dashStepsRemaining",2);
                f.M.TryMove(Vector2Int.down);var step=Get<Sequence>(f.M,"moveSequence");step.SetUpdate(UpdateType.Manual);DOTween.ManualUpdate(.4f,.4f);
                Check(f.B.IsSpinning&&f.M.IsMoving&&Get<int>(f.M,"dashStepsRemaining")==1,"Dash chain continues across a spin milestone without waiting");
            }
        }
        catch(Exception e){log.Add("FAIL "+e);}
        finally{Time.timeScale=oldTime;}
        log.Add("RESULT: "+log.Count(x=>x.StartsWith("PASS"))+" passed, "+log.Count(x=>x.StartsWith("FAIL"))+" failed");
        Directory.CreateDirectory("Docs/Previews/KatokBonuses");File.WriteAllLines("Docs/Previews/KatokBonuses/verification.txt",log);
        return string.Join("\n",log);
    }
}
