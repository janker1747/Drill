using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class RockComboVerification
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static void Set(object o,string key,object v)=>o.GetType().GetField(key,Flags).SetValue(o,v);
    static T Get<T>(object o,string key)=>(T)o.GetType().GetField(key,Flags).GetValue(o);
    static void Property(object o,string key,object v)=>o.GetType().GetProperty(key,Flags).SetValue(o,v);
    static void Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Flags).Invoke(o,args);
    static Action<float> Tick(object o,string method)=>(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),o,o.GetType().GetMethod(method,Flags));
    sealed class Memory:IRockEconomyStorage
    {
        public int Saves;public string Json="{\"balance\":1000,\"scanSlotsVersion\":1,\"unlockedScanSlots\":4,\"scanSlots\":[10,12,13,8],\"rocks\":[{\"id\":8,\"owned\":true},{\"id\":10,\"owned\":true},{\"id\":12,\"owned\":true},{\"id\":13,\"owned\":true}],\"artifacts\":[\"item_29\",\"item_36\",\"item_39\",\"item_40\"]}";
        public string Load()=>Json;public void Save(string json){Json=json;Saves++;}
    }
    sealed class Fixture:IDisposable
    {
        public GameObject Root,Actor;public PlayerSystem P;public PlayerMovement M;public PlayerRockEffects Fx;
        public RockEconomy E;public RunItemController I;public ChazerController C;public KatokAnimation Animation;
        public Camera Camera;public RockEffectVisuals Visuals;public Memory Storage=new();public Vector3 Origin;
        public Action<float> Chase,Animate;readonly ArtifactCatalog artifacts;readonly RockCatalog catalog;
        public Fixture(RockEconomy source,ChazerController chaser)
        {
            artifacts=source.Artifacts;catalog=source.Catalog;
            Root=new GameObject("Rock combo fixture");Root.SetActive(false);
            Actor=new GameObject("Combo player");Actor.transform.SetParent(Root.transform,false);Actor.transform.position=new Vector3(40000,0,0);
            P=Actor.AddComponent<PlayerSystem>();M=Actor.AddComponent<PlayerMovement>();Fx=Actor.AddComponent<PlayerRockEffects>();I=Actor.AddComponent<RunItemController>();
            var bank=new GameObject("Memory economy");bank.transform.SetParent(Root.transform,false);E=bank.AddComponent<RockEconomy>();E.Initialize(catalog,Storage,artifacts);Set(E,"player",P);
            var visualSource=Object.FindFirstObjectByType<RockEffectVisuals>();var visualObject=Object.Instantiate(visualSource.gameObject,Root.transform,false);Visuals=visualObject.GetComponent<RockEffectVisuals>();
            var enemy=Object.Instantiate(chaser.gameObject,Root.transform,false);enemy.name="Combo test Katok";enemy.transform.position=Actor.transform.position+Vector3.right*9;
            C=enemy.GetComponent<ChazerController>();Animation=enemy.GetComponent<KatokAnimation>();
            foreach(var r in enemy.GetComponentsInChildren<SpriteRenderer>(true))if(r.sprite!=null)r.enabled=true;
            var grid=Object.FindFirstObjectByType<RockGridSpawner>();
            Set(C,"playerMovement",M);Set(C,"playerSystem",P);Set(C,"rockSpawner",grid);Set(C,"logDamage",false);
            Set(P,"maxHealth",2);Set(P,"movementSpeed",10f);Set(P,"economy",E);
            Set(M,"playerSystem",P);Set(M,"rockSpawner",grid);Set(M,"limitToCameraTop",false);
            Set(Fx,"player",P);Set(Fx,"grid",grid);Set(Fx,"catalog",catalog);Set(Fx,"economy",E);Set(Fx,"pursuer",C);Set(Fx,"visuals",Visuals);
            Set(I,"player",P);Set(I,"grid",grid);Set(I,"economy",E);Set(I,"rockEffects",Fx);
            var cameraObject=new GameObject("Combo test camera");cameraObject.transform.SetParent(Root.transform,false);Camera=cameraObject.AddComponent<Camera>();Camera.orthographic=true;Camera.orthographicSize=5;Camera.enabled=true;
            Set(Animation,"playerSystem",P);Set(Animation,"gameCamera",Camera);
            Root.SetActive(true);P.enabled=false;M.enabled=false;I.enabled=false;Set(P,"rockSpawner",null);
            Call(C,"Start");Origin=C.transform.position;Actor.transform.position=Origin+Vector3.right*100;Camera.transform.position=Origin+Vector3.back*10;
            Call(P,"BeginRun");Call(P,"CompleteRunStart",false);
            Chase=Tick(C,"Advance");Animate=Tick(Animation,"Advance");
        }
        public ArtifactDefinition Def(int number)=>Enumerable.Range(0,artifacts.Count).Select(artifacts.Get).First(d=>d.ItemNumber==number);
        public RockDestroyedInfo Info(int id,Vector3? p=null,bool secondary=false)
        {var t=catalog.Find(id);return new RockDestroyedInfo(p??Actor.transform.position,id,t.RockSprites[0],t.BaseExperience,0,secondary,Vector2Int.down);}
        public void Give(int id,bool secondary=false)=>Fx.ApplyDestroyedEffect(Info(id,null,secondary));
        public void Activate(){Property(C,"IsChasing",true);Call(C,"SetVisible",true);}
        public void Step(Vector3 start,Vector3 target)
        {
            C.transform.position=start;Property(C,"StoppedSeconds",0f);Property(C,"CooldownRemaining",0f);Property(C,"IsRetreating",false);
            Set(C,"moving",true);Set(C,"stepStart",start);Set(C,"stepTarget",target);Set(C,"stepElapsed",0f);Set(C,"stepArrived",false);Set(C,"hasPreviousRelative",false);
            Actor.transform.position=start+Vector3.right*100;Camera.transform.position=start+Vector3.back*10;
        }
        public void Dispose(){Root.SetActive(false);Object.DestroyImmediate(Root);}
    }
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode in the hub.");
        var source=Object.FindFirstObjectByType<RockEconomy>();var original=Object.FindFirstObjectByType<ChazerController>();
        var originalPlayer=Object.FindFirstObjectByType<PlayerSystem>();string realSave=PlayerPrefs.GetString("Drill.RockEconomy.v1","");
        int realHealth=originalPlayer.CurrentHealth;long realBalance=source.Progression.Balance;Vector3 realPosition=original.transform.position;
        var log=new List<string>();Action<bool,string> check=(pass,text)=>log.Add((pass?"PASS ":"FAIL ")+text);
        try
        {
            check((int)RockEffectKind.MoneyCombo==3&&source.Catalog.Find(10).Effect==RockEffectKind.MoneyCombo&&source.Catalog.Find(10).DisplayName=="Зарядник","Charger keeps permanent rock/effect IDs and has the new display name");
            check(source.Catalog.Find(8).Purchasable&&source.Catalog.Find(19).Purchasable,"Pursuer rocks 8 and 19 can be researched");
            using(var f=new Fixture(source,original))
            {
                int saves=f.Storage.Saves;
                f.Give(10);check(f.Fx.MoneyComboCount==1&&f.Fx.PendingComboCoins==1&&f.Fx.MoneyComboSeconds==6,"First Charger starts a six-second one-coin combo");
                f.Fx.Advance(5);f.Give(10);check(f.Fx.MoneyComboCount==2&&f.Fx.PendingComboCoins==3&&f.Fx.MoneyComboSeconds==6,"Second Charger increases reward to three and refreshes, rather than adding, six seconds");
                f.Give(10);check(f.Fx.PendingComboCoins==6,"Three Chargers yield six coins");f.Give(10);check(f.Fx.PendingComboCoins==10,"Four Chargers yield ten coins");
                f.Fx.Advance(2);f.Give(1);f.Give(13);f.Fx.ApplyEffect(RockEffectKind.Stabilizer,Vector3.zero,Vector2Int.down);f.Fx.ApplyEffect(RockEffectKind.MoneyCombo,Vector3.zero,Vector2Int.down);f.Give(10,true);
                check(f.Fx.MoneyComboCount==4&&f.Fx.MoneyComboSeconds==4,"Ordinary rocks, Stabilizer, copied effects and secondary destruction cannot extend the combo");
                f.Give(12);f.Give(11);f.Give(14);f.Give(17);f.Give(18);
                var hudSource=Object.FindFirstObjectByType<RockEffectsHud>(FindObjectsInactive.Include);
                var hudHolder=new GameObject("Combo HUD fixture",typeof(RectTransform));hudHolder.SetActive(false);hudHolder.transform.SetParent(hudSource.GetComponentInParent<Canvas>(true).rootCanvas.transform,false);
                var hudRect=(RectTransform)hudHolder.transform;hudRect.anchorMin=Vector2.zero;hudRect.anchorMax=Vector2.one;hudRect.offsetMin=hudRect.offsetMax=Vector2.zero;
                try
                {
                    var hud=Object.Instantiate(hudSource.gameObject,hudHolder.transform,false).GetComponent<RockEffectsHud>();Set(hud,"effects",f.Fx);hud.gameObject.SetActive(true);hudHolder.SetActive(true);Call(hud,"Refresh");
                    var label=hud.GetComponent<TMP_Text>();label.ForceMeshUpdate();
                    check(label.text.Contains("ЗАРЯД ×4")&&label.text.Contains("ЩИТ")&&!label.text.Contains("СПИДФОРС")&&!label.isTextOverflowing&&!label.isTextTruncated,"HUD shows combo reward and shield timer with all other buffs without clipping");
                }
                finally{Object.DestroyImmediate(hudHolder);}
                check(Mathf.Approximately(f.Fx.MovementSpeed(10),13),"Only the separate speed stone changes movement speed");
                check(f.Storage.Saves==saves&&f.E.Inventory.BonusCoins==0,"Combo collection neither saves nor pays before expiration");
                f.Fx.Advance(4);check(f.Fx.MoneyComboCount==0&&f.E.Inventory.BonusCoins==10,"Expiration deposits ten coins as a run bonus, without the five-coin rock limit");
                f.Fx.Advance(20);f.Fx.CashOutCombo();check(f.E.Inventory.BonusCoins==10,"Expired combo cannot pay twice");
                f.Give(10);f.Give(10);f.Fx.Advance(6);check(f.E.Inventory.BonusCoins==13,"A new series starts from zero after cash-out");
                f.Fx.Clear();f.Give(12);f.Fx.Advance(5);check(f.Fx.HasShield&&f.Fx.ShieldSeconds==1,"Shield lasts for six game seconds");
                f.Give(12);check(f.Fx.ShieldCharges==1&&f.Fx.ShieldSeconds==6,"Shield stone refreshes the clock without exceeding the one-hit cap");
                f.Fx.Advance(6);check(!f.Fx.HasShield&&f.Fx.ShieldCharges==0,"Expired shield removes all stored protection");
                check(f.I.TryTake(f.Def(29)),"Buffer of Protection remains eligible with shield rocks selected");
                f.Give(12);f.Give(12);f.Give(12);check(f.Fx.ShieldCharges==2,"Buffer of Protection caps shield storage at two hits");
                f.Fx.Advance(2);f.Fx.AbsorbHit();check(f.Fx.ShieldCharges==1&&f.Fx.ShieldSeconds==4,"Absorbing damage consumes a charge without refreshing its timer");
                f.Fx.Advance(4);check(!f.Fx.HasShield,"The remaining buffered charge also expires on the shared timer");
                check(f.I.TryTake(f.Def(36)),"Green Catalyst remains eligible for a selected speed stone");
                f.Give(13);f.Give(10);f.Give(12);f.Fx.ApplyEffect(RockEffectKind.Stabilizer,Vector3.zero,Vector2Int.down);
                check(f.Fx.MoneyComboSeconds==6&&f.Fx.ShieldSeconds==6&&f.Fx.SpeedSeconds>5,"Duration modifiers and Stabilizer leave combo/shield at six seconds while extending ordinary speed");
                check(f.I.TryTake(f.Def(39))&&f.I.TryTake(f.Def(40)),"Shield overflow and effect-copy artifacts remain eligible");
                f.Give(12);int xp=0;f.P.ExperienceCollected+=info=>xp+=info.Amount;f.I.ResolveDestroyed(f.Info(12));
                check(xp>0&&f.Fx.ShieldCharges==2&&f.Fx.ShieldSeconds==6,"A full shield still grants overflow experience and refreshes its timer");
                f.Fx.Clear();f.I.ResolveDestroyed(f.Info(12));f.I.ResolveDestroyed(f.Info(10));f.Fx.Advance(2);Property(f.I,"CopyPrepared",true);
                f.I.ResolveDestroyed(f.Info(1));check(f.Fx.MoneyComboCount==1&&f.Fx.MoneyComboSeconds==4&&f.Fx.ShieldSeconds==6&&!RunItemController.CanCopyEffect(RockEffectKind.MoneyCombo),"Gray-rock copying can repeat a shield but cannot repeat or refresh Charger combo");
                f.Fx.Clear();long coins=f.E.Inventory.Coins;for(int i=0;i<4;i++)f.I.ResolveDestroyed(f.Info(10));f.Fx.CashOutCombo();
                check(f.E.Inventory.Coins-coins==14,"Real destruction pipeline includes four stone values plus the ten-coin combo exactly once");
                Set(f.Fx,"<MoneyComboCount>k__BackingField",int.MaxValue);check(f.Fx.PendingComboCoins>0,"Large combo reward arithmetic does not overflow");f.Fx.Clear();

                f.Fx.ApplyEffect(RockEffectKind.Scream,f.Actor.transform.position,Vector2Int.down);check(!f.C.IsStopped,"Scream does not bank a stun before the pursuer activates");
                f.Activate();f.Step(f.Origin,f.Origin+Vector3.down*3);f.Fx.ApplyEffect(RockEffectKind.Scream,f.Actor.transform.position,Vector2Int.down);
                check(f.C.StoppedSeconds==1,"Krikvartz immediately stops the active pursuer for one second");f.Chase(.4f);f.Chase(.6f);
                check(f.C.transform.position==f.Origin&&!f.C.IsStopped,"Stopping freezes a pending dash without losing the target cell");
                float halfDash=Get<float>(f.C,"cellDashTime")*.5f;
                f.Chase(halfDash);var half=f.C.transform.position;float elapsed=Get<float>(f.C,"stepElapsed");f.C.StopFor(1);f.Animate(.04f);
                check(!f.Animation.IsAnimating&&!f.Animation.IsDriveAnimating,"Stopped Katok immediately freezes its drive and beacon animations");
                f.Chase(.5f);f.Chase(.5f);check(f.C.transform.position==half&&Get<float>(f.C,"stepElapsed")==elapsed,"A mid-dash stop preserves exact movement progress");
                f.Chase(halfDash);f.Animate(.04f);check(Vector3.Distance(f.C.transform.position,f.Origin+Vector3.down*3)<.001f&&f.Animation.IsDriveAnimating,"After the stop the same dash resumes, without teleportation or lost path");
                f.C.StopFor(3);f.Fx.ApplyEffect(RockEffectKind.Scream,Vector3.zero,Vector2Int.down);check(f.C.StoppedSeconds==3,"A one-second scream never shortens or adds to a longer stop");
                f.Chase(3);f.Actor.transform.position=f.C.transform.position;f.P.RestoreHealth();f.C.StopFor(1);f.Chase(.9f);
                check(f.P.CurrentHealth==2,"A stopped pursuer cannot damage an overlapping player");f.Chase(.11f);check(f.P.CurrentHealth==1,"Contact damage resumes only after the stop ends");f.P.RestoreHealth();

                f.Fx.Clear();var start=f.Origin;var target=start+Vector3.down*3;f.Step(start,target);f.Fx.ApplyEffect(RockEffectKind.Puddle,target,Vector2Int.down);
                check(!f.C.IsStopped&&f.Fx.HasArmedPuddles,"Luzhnyak creates a hazard instead of stopping the enemy remotely");
                f.Chase(.15f);check(f.C.transform.position==target&&f.C.StoppedSeconds==3&&!f.Fx.HasArmedPuddles,"Entering a puddle cell stops Katok for three seconds and disarms that puddle");
                f.Chase(3);check(!f.Fx.TryTriggerPuddle(f.C,target)&&!f.C.IsStopped,"Standing in or revisiting the same spent puddle cannot stop the enemy forever");
                f.Fx.Clear();f.Fx.ApplyEffect(RockEffectKind.Puddle,target,Vector2Int.down);f.Fx.Advance(10);check(!f.Fx.HasArmedPuddles&&!f.Fx.TryTriggerPuddle(f.C,target),"Unused puddles expire after ten seconds");
                int visualObjects=f.Visuals.GetComponentsInChildren<Transform>(true).Length;
                for(int i=0;i<100;i++)f.Fx.ApplyEffect(RockEffectKind.Puddle,new Vector3(i*3,0),Vector2Int.down);
                check(Get<int>(f.Fx,"armedPuddles")==16&&visualObjects==f.Visuals.GetComponentsInChildren<Transform>(true).Length,"A hundred puddles reuse exactly sixteen logical/visual slots");f.Fx.Clear();

                // A long frame crossing several retreat cells must still hit the intervening puddle.
                Vector3 anchor=f.Origin+Vector3.up*9;f.Step(anchor,anchor);Set(f.C,"moving",false);Property(f.C,"IsRetreating",true);
                Set(f.C,"retreatCount",3);Set(f.C,"retreatHasPartialCell",false);Set(f.C,"retreatElapsed",0f);Set(f.C,"retreatAnchor",anchor);Set(f.C,"retreatDestination",f.Origin);
                var returnTrail=Get<Vector3[]>(f.C,"returnTrail");returnTrail[1]=f.Origin+Vector3.up*6;returnTrail[0]=f.Origin+Vector3.up*3;
                f.Fx.ApplyEffect(RockEffectKind.Puddle,returnTrail[1],Vector2Int.down);f.Chase(.35f);
                check(f.C.IsStopped&&f.C.IsRetreating&&Vector3.Distance(f.C.transform.position,returnTrail[1])<.001f,"A long retreat frame cannot skip an intervening puddle");
                f.Chase(3);f.Chase(.35f);check(!f.C.IsRetreating&&Vector3.Distance(f.C.transform.position,f.Origin)<.001f,"Retreat resumes to its original destination after a puddle stop");
                f.Camera.transform.position=Vector3.back*10;f.C.StopFor(1);f.Animate(.1f);f.Chase(.5f);f.Chase(.5f);
                check(!f.C.IsStopped&&!f.Animation.IsAnimating,"Offscreen status timers expire without enabling offscreen animation");
                f.Fx.Clear();f.Give(10);f.Give(12);f.C.StopFor(1);f.Fx.Advance(0);f.Chase(0);
                check(f.Fx.MoneyComboSeconds==6&&f.Fx.ShieldSeconds==6&&f.C.StoppedSeconds==1,"Zero game time freezes combos, shields and enemy stops");
                for(int i=0;i<100;i++)f.Fx.Advance(.000001f);long before=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<10000;i++)f.Fx.Advance(.000001f);long allocation=GC.GetAllocatedBytesForCurrentThread()-before;
                check(allocation==0,"10000 active effect-timer updates allocate "+allocation+" managed bytes");
                f.Fx.Clear();
            }
            foreach(bool effectsFirst in new[]{false,true})
            using(var f=new Fixture(source,original))
            {
                if(effectsFirst){f.E.enabled=false;f.E.enabled=true;}
                for(int i=0;i<4;i++)f.I.ResolveDestroyed(f.Info(10));int saves=f.Storage.Saves;
                f.P.TakeDamage(99);long paid=f.E.Progression.Balance;
                f.E.FinishRun();f.Fx.CashOutCombo();f.Fx.Advance(60);
                check(f.P.IsDead&&f.E.Inventory.Frozen&&f.E.Inventory.BonusCoins==10&&paid==1014&&f.E.Progression.Balance==paid&&f.Storage.Saves==saves+1,
                    "Death settles an unfinished combo once, listener order effectsFirst="+effectsFirst);
                var reload=new RockProgression(source.Catalog,f.Storage,source.Artifacts);
                check(reload.Balance==paid&&reload.IsOwned(source.Catalog.Find(12)),"Final combo coins and owned research survive reloading");
            }
        }
        catch(Exception e){log.Add("FAIL "+e);}
        finally
        {
            Call(original,"UpdateProtection");
            check(realSave==PlayerPrefs.GetString("Drill.RockEconomy.v1","")&&source.Progression.Balance==realBalance&&originalPlayer.CurrentHealth==realHealth&&original.transform.position==realPosition,"Real save, wallet, health and pursuer position remain unchanged");
        }
        log.Add("RESULT: "+log.Count(x=>x.StartsWith("PASS"))+" passed, "+log.Count(x=>x.StartsWith("FAIL"))+" failed");
        Directory.CreateDirectory("Docs/Previews/RockCombos");File.WriteAllLines("Docs/Previews/RockCombos/verification.txt",log);return string.Join("\n",log);
    }
}
