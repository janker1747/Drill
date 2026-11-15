#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public sealed class RunItemsVerification:MonoBehaviour
{
    private const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    private readonly StringBuilder report=new();private int checks,failures;
    private static void Set(object o,string f,object value)=>o.GetType().GetField(f,F).SetValue(o,value);
    private static T Get<T>(object o,string f)=>(T)o.GetType().GetField(f,F).GetValue(o);
    private static void Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,F).Invoke(o,args);
    private void Check(bool condition,string name){checks++;if(!condition)failures++;report.AppendLine((condition?"PASS ":"FAIL ")+name);}
    private sealed class Memory:IRockEconomyStorage{public string Json="";public int Saves;public string Load()=>Json;public void Save(string json){Json=json;Saves++;}}
    private RockCatalog rocks;private ArtifactCatalog artifacts;
    private ArtifactDefinition Def(int n)=>artifacts.Get(n-1);
    private sealed class Fixture:IDisposable
    {
        public GameObject Root,Actor;public PlayerSystem P;public PlayerMovement M;public PlayerRockEffects Fx;public RunItemController I;public RockGridSpawner G;public RockEconomy E;
        public Fixture(RockCatalog rocks,ArtifactCatalog artifacts)
        {
            Root=new GameObject("Item fixture");Root.SetActive(false);Actor=new GameObject("Fixture player");Actor.transform.SetParent(Root.transform);
            P=Actor.AddComponent<PlayerSystem>();M=Actor.AddComponent<PlayerMovement>();Fx=Actor.AddComponent<PlayerRockEffects>();I=Actor.AddComponent<RunItemController>();
            var terrain=new GameObject("Fixture grid");terrain.transform.SetParent(Root.transform);G=terrain.AddComponent<RockGridSpawner>();E=terrain.AddComponent<RockEconomy>();
            string json="{\"balance\":100000,\"rocks\":["+string.Join(",",Enumerable.Range(1,21).Select(n=>"{\"id\":"+n+",\"owned\":true,\"enabled\":"+(new[]{12,13,14,16}.Contains(n)?"true":"false")+"}"))+"],\"artifacts\":["+string.Join(",",Enumerable.Range(1,40).Select(n=>"\""+artifacts.Get(n-1).Id+"\""))+"]}";
            E.Initialize(rocks,new Memory{Json=json},artifacts);Set(E,"player",P);Set(E,"spawner",G);
            Set(P,"economy",E);Set(P,"rockSpawner",G);Set(P,"maxHealth",2);Set(P,"maxMoves",5);Set(P,"movementSpeed",10f);Set(P,"criticalHitChancePercent",0f);Set(P,"moveRecoveryTime",.5f);
            Set(G,"catalog",rocks);Set(G,"economy",E);Set(G,"player",Actor.transform);Set(G,"useCameraBounds",false);Set(G,"horizontalRadius",2);Set(G,"rowsAhead",4);Set(G,"rowsBehind",2);Set(G,"maxRockObjects",64);
            Set(Fx,"player",P);Set(Fx,"grid",G);Set(Fx,"catalog",rocks);Set(M,"rockSpawner",G);Set(M,"playerSystem",P);Set(M,"limitToCameraTop",false);
            Set(I,"player",P);Set(I,"grid",G);Set(I,"economy",E);Set(I,"rockEffects",Fx);
            var pilot=ScriptableObject.CreateInstance<PilotDefinition>();Set(pilot,"hasDashPanels",true);Set(I,"pilot",pilot);
            Set(Fx,"economy",E);
            Root.SetActive(true);Call(G,"Start");G.enabled=false;M.enabled=false;P.enabled=false;I.enabled=false;
            // Disabling the controller clears it, but methods remain available for deterministic tests.
            P.BeginRun();P.CompleteRunStart();
        }
        public bool Grant(ArtifactDefinition d)=>I.TryTake(d);
        public void Empty(){I.Clear();Fx.Clear();P.RestoreHealth();P.RecoverMoves(100);Set(P,"criticalHitChancePercent",0f);}
        public Vector3 Find(int type)
        {for(int y=3;y<150;y++)for(int x=-60;x<60;x++){var p=new Vector3(x*3,-y*3,0);if(G.GetRockTypeIdAt(p)==type&&G.GetRockHealthAt(p)>0)return p;}throw new Exception("Missing rock "+type);}
        public void Break(int type)=>G.HitRockAt(Find(type),999);
        public Vector3 Pair(int first,int next,Vector2Int direction)
        {for(int y=3;y<150;y++)for(int x=-60;x<60;x++){var p=new Vector3(x*3,-y*3,0);var q=p+new Vector3(direction.x*3,direction.y*3,0);if(G.GetRockTypeIdAt(p)==first&&G.GetRockHealthAt(p)>0&&G.GetRockTypeIdAt(q)==next&&G.GetRockHealthAt(q)==5)return p;}throw new Exception("Missing adjacent rock pair");}
        public void Dispose(){var pilot=I.Pilot;Root.SetActive(false);Object.DestroyImmediate(Root);Object.DestroyImmediate(pilot);}
    }
    private void Test(int n,Action<Fixture> body)
    {try{using(var f=new Fixture(rocks,artifacts)){Check(f.Grant(Def(n)),"Acquire "+n.ToString("D2"));body(f);}}catch(Exception e){Check(false,"Item "+n+": "+e);}}
    private void Verify()
    {
        var economy=FindFirstObjectByType<RockEconomy>();rocks=economy.Catalog;artifacts=economy.Artifacts;
        Check(artifacts.Count==41,"Forty original entries and the stacking antenna");
        Check(Enumerable.Range(1,40).All(n=>Def(n).ItemNumber==n&&Def(n).Icon!=null&&Def(n).MaxRank==3),"Correct icon mapping and three ranks for every entry");
        Check(Enumerable.Range(1,40).All(n=>Def(n).Describe(1)!=Def(n).Describe(2)&&Def(n).Describe(2)!=Def(n).Describe(3)),"Every rank has a meaningful described change");
        var old=new Memory{Json="{\"balance\":321,\"artifacts\":[\"tip\",\"impulse\"],\"upgrades\":[{\"id\":\"Moves\",\"level\":2}]}"};var migrated=new RockProgression(rocks,old,artifacts);
        Check(migrated.Balance==321&&migrated.IsArtifactOwned("tip")&&migrated.IsArtifactOwned("impulse")&&migrated.UpgradeLevel(PlayerUpgradeStat.Moves)==2,"Existing wallet, IDs and upgrades survive migration");
        Check(migrated.IsArtifactOwned(Def(1).Id)&&!migrated.IsArtifactOwned(Def(2).Id),"Starter unlocks shared with shop; unopened items remain locked");
        var inv=new RunItemInventory();Check(inv.TryTake(Def(1))&&!inv.TryTake(Def(1)),"A bonus cannot rank up while its group has room");
        foreach(int n in new[]{3,5,9,10,18})Check(inv.TryTake(Def(n)),"Fill distinct slot "+n);
        Check(inv.Count==6&&!inv.TryTake(Def(23))&&!inv.TryTake(Def(13))&&inv.TryTake(Def(1))&&inv.TryTake(Def(1))&&!inv.TryTake(Def(1)),"Each full group allows only existing upgrades, capped at III");
        inv.SetCapacities(5,4);
        foreach(int n in new[]{13,19,23})Check(inv.TryTake(Def(n)),"Additional slot accepts "+n);
        Check(inv.Count==9&&!inv.CanTake(Def(2))&&!inv.CanTake(Def(14)),"Upgraded groups enforce separate limits");
        inv.SetCapacities(5,5);
        Check(inv.TryTake(Def(14))&&inv.Count==10,"Five bonuses and five attachments fit");
        Test(1,f=>{Check(f.P.DrillDamage==2,"01 damage bonus");var clay=f.Find(9);Check(!f.G.HitRockAt(clay,999).Destroyed&&f.G.GetRockHealthAt(clay)==1,"01 pickaxe cannot bypass clay hit count");Check(f.G.HitRockAt(clay,1).Destroyed,"01 clay breaks on the second hit");});
        Test(2,f=>{var p=f.Find(3);f.I.Attack(p,Vector2Int.down,false,2,false);Check(f.G.GetRockHealthAt(p)==3,"02 threshold checks stock before payment");});
        Test(3,f=>{var p=f.Find(3);f.I.Attack(p,Vector2Int.down,false,5,false);Check(f.G.GetRockHealthAt(p)==2,"03 pristine first hit");f.I.Attack(p,Vector2Int.down,false,5,false);Check(f.G.GetRockHealthAt(p)==1,"03 does not repeat on damaged stone");});
        Test(4,f=>{var p=f.Find(3);f.I.Attack(p,Vector2Int.down,false,5,false);Set(f.P,"<CurrentMoves>k__BackingField",0);Check(f.I.TryPayStep(p,out bool paid,out bool free)&&free&&!paid,"04 repeat works with no moves");Check(!f.I.TryPayStep(p,out paid,out free),"04 only one free repeat per target");});
        Test(5,f=>Check(f.P.MaxMoves==6&&f.P.CurrentMoves==6,"05 percentage capacity and current delta"));
        Test(6,f=>{var p=f.Find(3);f.I.Attack(p,Vector2Int.down,false,5,false);f.I.Attack(p,Vector2Int.down,false,5,false);Check(f.I.PendingHitCount==1,"06 one pending tick per stone");f.I.Advance(.199f);Check(f.G.GetRockHealthAt(p)==3,"06 delay not premature");f.I.Advance(.002f);Check(f.G.GetRockHealthAt(p)==2&&f.I.PendingHitCount==0,"06 exactly one delayed damage");});
        Test(7,f=>{var p=f.Pair(1,3,Vector2Int.down);f.I.Attack(p,Vector2Int.down,false,5,false);Check(f.G.GetRockHealthAt(p+Vector3.down*3)==4,"07 actual one-hit destruction damages forward neighbor");});
        Test(8,f=>{Set(f.P,"<CurrentMoves>k__BackingField",1);f.P.TrySpendMove();Check(f.P.CurrentMoves==1,"08 stock-empty refill");f.P.TrySpendMove();Check(f.P.CurrentMoves==0,"08 cooldown prevents recursion");f.I.Advance(8);f.P.RecoverMoves(1);f.P.TrySpendMove();Check(f.P.CurrentMoves==1,"08 recovers after game-time cooldown");});
        Test(9,f=>{Set(f.P,"<CurrentMoves>k__BackingField",1);for(int i=0;i<4;i++)f.I.SuccessfulStep(false);Check(f.P.CurrentMoves==1,"09 free steps do not count");for(int i=0;i<4;i++)f.I.SuccessfulStep(true);Check(f.P.CurrentMoves==2,"09 four paid successful steps refund one");});
        Test(10,f=>Check(Mathf.Abs(f.P.MoveRecoveryTime-.46f)<.0001f,"10 starter cooling recovery"));
        Test(11,f=>{for(int i=0;i<4;i++)f.I.Attack(f.Find(3),Vector2Int.down,false,5,false);var p=f.Find(3);while(f.G.GetRockHealthAt(p)!=5){f.G.HitRockAt(p,999);p=f.Find(3);}f.I.Attack(p,Vector2Int.down,false,5,false);Check(f.G.GetRockHealthAt(p)==1,"11 fifth direct hit damage");});
        Test(12,f=>{Set(f.P,"criticalHitChancePercent",100f);Set(f.P,"<CurrentMoves>k__BackingField",1);f.I.Attack(f.Find(1),Vector2Int.down,false,5,false);Check(f.P.CurrentMoves==2,"12 critical restores a move");f.I.Attack(f.Find(1),Vector2Int.down,false,5,false);Check(f.P.CurrentMoves==2,"12 critical cooldown");});
        Test(13,f=>Check(f.P.MaxHealth==3&&f.P.CurrentHealth==3,"13 health bonus exceeds permanent workshop cap"));
        Test(14,f=>{var p=f.Find(3);f.Actor.transform.position=p+Vector3.up*3;Check(f.M.TryMove(Vector2Int.down),"14 actual rebound step accepted");var tween=Get<Sequence>(f.M,"moveSequence");Check(Mathf.Abs(tween.Duration()-.136f)<.001f,"14 reduced rebound duration");tween.Complete(true);});
        Test(15,f=>{Check(f.P.CriticalHitChancePercent==5,"15 additive critical percentage points");Set(f.P,"criticalHitChancePercent",100f);var p=f.Find(3);f.I.Attack(p,Vector2Int.down,false,5,false);Check(f.G.GetRockHealthAt(p)==3,"15 actual critical doubles damage once");});
        Test(16,f=>{var p=f.Find(3);int type=f.G.GetRockTypeIdAt(p);Check(Get<float>(f.G,"lastWeightMultiplier")==1.2f&&f.G.GetRockTypeIdAt(p)==type,"16 weighted future bands retain existing cells");});
        Test(17,f=>{long c=f.E.Inventory.Coins;for(int i=0;i<5;i++)f.Break(1);Check(f.E.Inventory.Coins-c==6,"17 fractional coin bonus accumulates");c=f.E.Inventory.Coins;f.Break(3);Check(f.E.Inventory.Coins-c==6,"17 five-coin rock retains module bonus");});
        Test(18,f=>{int xp=0;f.P.ExperienceCollected+=x=>xp+=x.Amount;for(int i=0;i<20;i++)f.Break(2);Check(xp==22,"18 fractional experience is retained");});
        Test(19,f=>{int xp=0;f.P.ExperienceCollected+=x=>xp+=x.Amount;for(int i=0;i<8;i++)f.Break(1);Check(xp==1,"19 eighth gray grants base XP");});
        Test(20,f=>{Call(f.I,"DepthChanged",100f);Call(f.I,"DepthChanged",90f);Call(f.I,"DepthChanged",100f);Check(f.E.Inventory.BonusCoins==5,"20 only new depth threshold rewards");Call(f.I,"DepthChanged",200f);Check(f.E.Inventory.BonusCoins==10,"20 second depth threshold");});
        Test(21,f=>{for(int i=0;i<4;i++)f.Break(1);var p=f.Pair(1,3,Vector2Int.down);long before=f.E.Inventory.TotalRocks;f.G.HitRockAt(p,999);Check(f.I.Inventory.Find(21).Counter==0&&f.E.Inventory.TotalRocks>before&&f.E.Inventory.TotalRocks-before<=5&&f.G.GetRockHealthAt(p+Vector3.down*3)==4,"21 actual fifth destruction explodes without recursive chains");});
        Test(22,f=>{Set(f.P,"criticalHitChancePercent",100f);var p=f.Pair(1,3,Vector2Int.right);f.I.Attack(p,Vector2Int.down,false,5,false);Check(f.G.GetRockHealthAt(p+Vector3.right*3)==4,"22 actual critical side damage");});
        Test(23,f=>Check(Mathf.Abs(f.P.MovementSpeed-12.5f)<.0001f&&Mathf.Abs(f.P.MoveRecoveryTime-.55f)<.0001f,"23 engine speed and recovery penalty"));
        Test(24,f=>{f.Fx.ApplyEffect(RockEffectKind.Shield,Vector3.zero,Vector2Int.down);f.P.TakeDamage(1);Check(f.Fx.FreeSteps==0,"24 shield hit is not health loss");f.P.TakeDamage(1);Check(f.P.CurrentHealth==1&&f.Fx.FreeSteps==2,"24 health loss grants two free steps");f.Fx.GiveFreeSteps(4);f.I.Advance(8);f.I.HealthLost();Check(f.Fx.FreeSteps==4,"24 never reduces a larger free-step stock");});
        Test(25,f=>{var p=f.Find(3);f.I.BeginDash();f.I.Attack(p,Vector2Int.down,true,5,false);Check(f.G.GetRockHealthAt(p)==2,"25 first dash hit bonus");p=f.Find(3);while(f.G.GetRockHealthAt(p)!=5){f.G.HitRockAt(p,999);p=f.Find(3);}f.I.Attack(p,Vector2Int.down,true,5,false);Check(f.G.GetRockHealthAt(p)==4,"25 bonus once per dash");});
        Test(26,f=>{f.P.TakeDamage(999);Check(!f.P.IsDead&&f.P.CurrentHealth==1&&f.I.Invulnerability==2,"26 lethal prevention");f.P.TakeDamage(999);Check(!f.P.IsDead,"26 temporary invulnerability");f.I.Advance(2);f.P.TakeDamage(999);Check(f.P.IsDead,"26 consumed charge cannot save twice");});
        Test(27,f=>{var p=f.Find(3);f.Actor.transform.position=p+Vector3.up*3;f.P.TakeDamage(1);Check(f.G.GetRockHealthAt(p)==4,"27 health-loss retaliation");});
        Test(28,f=>{f.P.TakeDamage(1);for(int i=0;i<30;i++)f.Break(1);Check(f.P.CurrentHealth==2,"28 direct-break healing");});
        Test(29,f=>{f.Fx.ApplyEffect(RockEffectKind.Shield,Vector3.zero,Vector2Int.down);f.Fx.ApplyEffect(RockEffectKind.Shield,Vector3.zero,Vector2Int.down);Check(f.Fx.ShieldCharges==2,"29 two shield capacity");f.P.TakeDamage(1);f.P.TakeDamage(1);Check(f.P.CurrentHealth==2&&!f.Fx.HasShield,"29 absorbs exactly two hits");});
        Test(30,f=>{f.Fx.ApplyEffect(RockEffectKind.Shield,Vector3.zero,Vector2Int.down);f.P.TakeDamage(1);Check(Mathf.Abs(f.P.MovementSpeed-12.5f)<.001f,"30 speed on shield absorption");});
        Test(31,f=>{var p=f.Find(3);f.I.Beam(p+Vector3.up*3,Vector2Int.down,1);Check(f.G.GetRockHealthAt(p)==3,"31 area damage modifier");});
        Test(32,f=>{var p=f.Find(3);f.I.Explosion(p+Vector3.up*3+Vector3.right*3,0);Check(f.G.GetRockHealthAt(p)==4,"32 diagonal explosion damage");});
        Test(33,f=>{var p=f.Find(3);f.I.Explosion(p+Vector3.up*3,1);Check(f.G.GetRockHealthAt(p)==4&&f.I.PendingHitCount>0,"33 delayed echo queued");f.I.Advance(.301f);Check(f.G.GetRockHealthAt(p)==3&&f.I.PendingHitCount==0,"33 echo hits original surviving target once");});
        Test(34,f=>{f.I.Explosion(Vector3.zero,1);Check(Mathf.Abs(f.P.MovementSpeed-12)<.001f,"34 speed after explosion");});
        Test(35,f=>{for(int i=0;i<7;i++)f.Break(1);var p=f.Pair(1,3,Vector2Int.down);f.G.HitRockAt(p,999,false,Vector2Int.down);Check(f.I.Inventory.Find(35).Counter==0&&f.G.GetRockHealthAt(p+Vector3.down*3)==4,"35 actual eighth destruction emits forward beam");});
        Test(36,f=>{f.Fx.ApplyEffect(RockEffectKind.Speed,Vector3.zero,Vector2Int.down);Check(Mathf.Abs(f.Fx.SpeedSeconds-3.75f)<.001f,"36 duration multiplier");f.Fx.ApplyEffect(RockEffectKind.Shield,Vector3.zero,Vector2Int.down);f.Fx.ApplyEffect(RockEffectKind.Stabilizer,Vector3.zero,Vector2Int.down);Check(Mathf.Abs(f.Fx.ShieldSeconds-7.5f)<.001f,"36 extends shield; stabilizer does not refresh it");});
        Test(37,f=>{f.Fx.ApplyEffect(RockEffectKind.Luck,Vector3.zero,Vector2Int.down);f.Fx.ApplyEffect(RockEffectKind.FreeSteps,Vector3.zero,Vector2Int.down);Check(f.Fx.LuckCharges==6&&f.Fx.FreeSteps==3,"37 stone charge modifier");});
        Test(38,f=>{Set(f.P,"<CurrentMoves>k__BackingField",0);for(int i=0;i<3;i++)f.Break(12);Check(f.P.CurrentMoves==1,"38 third effect-rock restores a move");});
        Test(39,f=>{f.Fx.ApplyEffect(RockEffectKind.Shield,Vector3.zero,Vector2Int.down);int xp=0;f.P.ExperienceCollected+=x=>xp+=x.Amount;f.Break(12);Check(xp==1&&f.Fx.ShieldCharges==1,"39 full-shield surplus becomes base XP");});
        Test(40,f=>{for(int i=0;i<5;i++)f.Break(12);Check(f.I.CopyPrepared,"40 prepared after five effect stones");f.Fx.Clear();f.Break(1);Check(f.Fx.ShieldCharges==1&&!f.I.CopyPrepared&&f.I.Inventory.Find(40).Counter==0,"40 gray copy does not recharge itself");});
        using(var f=new Fixture(rocks,artifacts))
        {
            f.Grant(Def(6));var p=f.Find(3);f.I.Attack(p,Vector2Int.down,false,5,false);f.G.TryCaptureRock(p,out RockTarget oldTarget);f.G.HitRockAt(p,999);f.I.Advance(1);
            Check(!f.G.Matches(oldTarget)&&f.I.PendingHitCount==0,"Destroyed logical target cancels delayed hit");
            Check(f.G.TotalRockCount<=f.G.RockObjectLimit,"Terrain pool budget retained");
            var draft=new ItemDraftService(f.I,artifacts,177);
            for(int slot=1;slot<6;slot++){draft.Roll();Check(draft.OfferCount>0&&draft.Offers.Take(draft.OfferCount).Select(x=>x.ItemNumber).Distinct().Count()==draft.OfferCount,"Draft unique valid new offers "+slot);f.Grant(draft.Offers[0]);}
            draft.Roll();Check(draft.Offers.Take(draft.OfferCount).All(x=>f.I.Inventory.Find(x.ItemNumber)!=null),"After six, all offers upgrade owned items");
            var slot26=f.I.Inventory.Find(26);if(slot26!=null){slot26.Used=true;Check(!f.I.MeetsRequirements(Def(26)),"Spent obelisk excluded from useless upgrades");}
            long before=f.E.Progression.Balance;f.E.Inventory.AddBonus(9);f.E.FinishRun();long after=f.E.Progression.Balance;f.E.FinishRun();Check(after-before==f.E.Inventory.Coins&&after==f.E.Progression.Balance,"Bonus payout settles exactly once");
        }
        using(var f=new Fixture(rocks,artifacts))
        {
            foreach(int n in new[]{1,3,5,9,13,18})Check(f.Grant(Def(n)),"Rank fixture takes "+n);
            Check(f.Grant(Def(1))&&f.Grant(Def(1))&&f.P.DrillDamage==4,"Ranks apply total +3 instead of cumulatively adding +1+2+3");
            f.P.TakeDamage(1);int health=f.P.CurrentHealth;Check(f.Grant(Def(13))&&f.P.MaxHealth==4&&f.P.CurrentHealth==health+1,"Health rank adds only new capacity delta");
            for(int i=0;i<100;i++)f.I.Advance(.01f);long bytes=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<10000;i++)f.I.Advance(.01f);
            Check(GC.GetAllocatedBytesForCurrentThread()-bytes==0,"Steady item timers allocate zero managed bytes over 10000 ticks");
            Set(f.I.Pilot,"hasDashPanels",false);Check(!f.I.MeetsRequirements(Def(25)),"Dash item excluded for pilot without dash");
            f.G.ApplySelectedTypes();bool panels=false;for(int y=2;y<20;y++)for(int x=-10;x<10;x++){int type=f.G.GetRockTypeIdAt(new Vector3(x*3,-y*3,0));if(type>=4&&type<=6)panels=true;}
            Check(!panels,"Non-dash pilot excludes panels from actual generation");
        }
        using(var first=new Fixture(rocks,artifacts))using(var second=new Fixture(rocks,artifacts))
        {
            foreach(int n in new[]{21,40,1,3,5,9})first.Grant(Def(n));foreach(int n in new[]{40,21,1,3,5,9})second.Grant(Def(n));
            foreach(var f in new[]{first,second}){Set(f.I,"<LastPositiveEffect>k__BackingField",RockEffectKind.Gold);f.I.CopyPrepared=true;f.I.Inventory.Find(21).Counter=4;f.Break(1);}
            Check(first.E.Inventory.Coins==second.E.Inventory.Coins&&first.Fx.GoldCharges==second.Fx.GoldCharges,"Copy and explosion rewards do not depend on acquisition order");
        }
        var pauseRoot=new GameObject("Pause fixture");var pause=pauseRoot.AddComponent<RunPauseController>();pause.Set(RunPauseReason.ItemChoice,true);pause.Set(RunPauseReason.Focus,true);pause.Set(RunPauseReason.ItemChoice,false);Check(Time.timeScale==0,"Closing draft preserves focus pause");pause.Set(RunPauseReason.Focus,false);Check(Time.timeScale==1,"Last pause restores prior time scale");DestroyImmediate(pauseRoot);
    }
    private IEnumerator Start()
    {
        yield return null;yield return null;
        var chaser=FindFirstObjectByType<ChazerController>();if(chaser!=null)chaser.enabled=false;
        try{Verify();}catch(Exception e){Check(false,"Verification exception: "+e);}
        var hub=FindFirstObjectByType<HubController>();var draft=FindFirstObjectByType<RunItemDraft>();
        hub.RequestLaunch();yield return null;
        Check(draft.IsOpen&&Time.timeScale==0&&draft.Service.OfferCount==3,"Actual launch opens three starter cards and pauses world");
        draft.Reroll();draft.Reroll();draft.Reroll();Check(draft.Rerolls==0&&draft.Service.OfferCount==3,"Exactly two free rerolls per run");
        try{Capture("draft-portrait",540,960);Capture("draft-landscape",960,540);}catch(Exception e){Check(false,"Preview: "+e);}
        Check(draft.Choose(0)&&!draft.Choose(0),"Double selection cannot give a second item");
        Get<Sequence>(hub,"launch")?.Complete(true);yield return null;
        Check(FindFirstObjectByType<PlayerSystem>().IsPlaying&&Time.timeScale==1,"Choice resumes existing hub departure");
        var main=FindFirstObjectByType<PlayerSystem>();main.IncreaseLevel();main.IncreaseLevel();yield return null;
        Check(draft.IsOpen&&draft.PendingRewards==2,"Multiple levels queue sequential rewards");draft.Choose(0);Check(draft.IsOpen&&Time.timeScale==0,"No world resume between queued rewards");draft.Skip();Check(!draft.IsOpen&&Time.timeScale==1,"Skip consumes only current reward");
        var view=FindFirstObjectByType<RunItemView>();Check(view.GetComponentsInChildren<TMP_Text>(true).All(t=>t.font.name=="PixeloidSans-Bold SDF"),"All item UI uses requested static font");
        Check(Get<Image[]>(FindFirstObjectByType<UIPlayer>(),"healthIcons").Length>=5,"Health HUD preallocates enough hearts for rank III armour");
        string result=report.AppendLine("RESULT: "+(checks-failures)+"/"+checks+" passed").ToString();Directory.CreateDirectory("../../Tests/RunItems");File.WriteAllText("../../Tests/RunItems/PlayMode-results.txt",result);Debug.Log(result);EditorApplication.Exit(failures==0?0:1);
    }
    private void Capture(string name,int width,int height)
    {
        var camera=Camera.main;var canvas=FindFirstObjectByType<UIPlayer>().GetComponent<Canvas>();var mode=canvas.renderMode;var cam=canvas.worldCamera;float distance=canvas.planeDistance,aspect=camera.aspect;var old=camera.targetTexture;var active=RenderTexture.active;
        var target=new RenderTexture(width,height,24);target.Create();camera.targetTexture=target;camera.aspect=(float)width/height;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
        Call(canvas.GetComponent<CanvasScaler>(),"Handle");Canvas.ForceUpdateCanvases();var view=FindFirstObjectByType<RunItemView>();Call(view,"Layout");Canvas.ForceUpdateCanvases();
        Check(view.GetComponentsInChildren<TMP_Text>().All(t=>!t.isTextOverflowing),name+" text fits");
        RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});RenderTexture.active=target;var pixels=new Texture2D(width,height,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();Directory.CreateDirectory("../../Tests/RunItems/Previews");File.WriteAllBytes("../../Tests/RunItems/Previews/"+name+".png",pixels.EncodeToPNG());DestroyImmediate(pixels);
        RenderTexture.active=active;camera.targetTexture=old;camera.aspect=aspect;canvas.renderMode=mode;canvas.worldCamera=cam;canvas.planeDistance=distance;target.Release();DestroyImmediate(target);
    }
}
#endif
