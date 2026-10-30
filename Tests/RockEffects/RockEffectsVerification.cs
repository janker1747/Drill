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

public sealed class RockEffectsVerification:MonoBehaviour
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private readonly StringBuilder report=new();private int checks,failures;
    private sealed class Memory:IRockEconomyStorage{public string Json="";public int Saves;public string Load()=>Json;public void Save(string json){Json=json;Saves++;}}
    private static T Get<T>(object o,string f)=>(T)o.GetType().GetField(f,Flags).GetValue(o);
    private static void Set(object o,string f,object v)=>o.GetType().GetField(f,Flags).SetValue(o,v);
    private void Check(bool result,string name){checks++;if(!result)failures++;report.AppendLine((result?"PASS ":"FAIL ")+name);}
    private RockCatalog catalog;private PlayerRockEffects fx;private PlayerSystem state;private RockGridSpawner grid;private RockEconomy economy;
    private void Give(int id,bool secondary=false,Vector2Int direction=default)
    {var t=catalog.Find(id);typeof(PlayerSystem).GetMethod("HandleRockDestroyed",Flags).Invoke(state,new object[]{new RockDestroyedInfo(Vector3.zero,id,t.RockSprites[0],t.BaseExperience,0,secondary,direction)});}
    private Vector3 Find(int type)
    {for(int y=2;y<80;y++)for(int x=-60;x<60;x++){var p=new Vector3(x*3,-y*3,0);if(grid.GetRockTypeIdAt(p)==type&&grid.GetRockHealthAt(p)>0)return p;}throw new Exception("Cannot locate type "+type);}
    private void Verify()
    {
        catalog=FindFirstObjectByType<RockEconomy>().Catalog;
        Check(catalog.Count==21&&Enumerable.Range(1,21).All(i=>catalog.Find(i)!=null),"Stable catalog retains all 21 IDs");
        Check(catalog.Find(2).DisplayName=="Опытняк"&&catalog.Find(3).DisplayName=="Крепняк"&&catalog.Find(3).MaxHealth==5,"Starting rocks have approved names and strong rock keeps 5 HP");
        var old=new Memory{Json="{\"balance\":123,\"rocks\":[{\"id\":2,\"owned\":false,\"enabled\":false},{\"id\":3,\"owned\":false,\"enabled\":false}],\"artifacts\":[\"tip\"],\"upgrades\":[{\"id\":\"Moves\",\"level\":2}]}"};
        var p=new RockProgression(catalog,old);
        Check(p.IsEnabled(catalog.Find(2))&&p.IsEnabled(catalog.Find(3))&&p.Balance==123&&!p.TryResearch(2)&&!p.TryResearch(3),"Old profiles receive free enabled starting rocks without spending coins");
        Check(p.IsArtifactOwned("tip")&&p.UpgradeLevel(PlayerUpgradeStat.Moves)==2,"Default-pool migration retains artifacts and purchased upgrades");
        p.BeginRun();Check(!p.TrySetEnabled(2,false),"Required experience stone cannot be disabled");var loaded=new RockProgression(catalog,old);Check(loaded.IsEnabled(catalog.Find(2))&&loaded.IsEnabled(catalog.Find(3))&&loaded.IsEnabled(catalog.Find(9)),"Required rocks remain enabled after reloading a migrated profile");
        Check(catalog.Find(8).Purchasable&&catalog.Find(19).Purchasable&&catalog.Find(9).CanSpawn&&catalog.Find(9).RequiredInPool&&catalog.Find(9).HitsToBreak==2,"Pursuer stones are available while clay remains a required two-hit stone");
        Check(Enumerable.Range(7,15).All(i=>catalog.Find(i).Prefab!=null&&catalog.Find(i).CrusherFragments.Length==3&&catalog.Find(i).DestructionFragments.Length==3),"Every new family has a native prefab and three original destruction pieces");
        var root=new GameObject("Effects fixture");root.SetActive(false);var actor=new GameObject("Effect player");actor.transform.SetParent(root.transform);state=actor.AddComponent<PlayerSystem>();var movement=actor.AddComponent<PlayerMovement>();fx=actor.AddComponent<PlayerRockEffects>();
        var terrain=new GameObject("Effect grid");terrain.transform.SetParent(root.transform);grid=terrain.AddComponent<RockGridSpawner>();economy=terrain.AddComponent<RockEconomy>();
        string json="{\"balance\":10000,\"startingRocksVersion\":1,\"rocks\":["+string.Join(",",Enumerable.Range(1,21).Select(i=>"{\"id\":"+i+",\"owned\":true,\"enabled\":"+(new[]{7,15,16}.Contains(i)?"true":"false")+"}"))+"]}";
        economy.Initialize(catalog,new Memory{Json=json});Set(economy,"player",state);Set(economy,"spawner",grid);Set(state,"rockSpawner",grid);Set(state,"maxHealth",2);Set(state,"maxMoves",5);Set(state,"movementSpeed",10f);Set(state,"experiencePerRock",1);
        Set(grid,"catalog",catalog);Set(grid,"economy",economy);Set(grid,"player",actor.transform);Set(grid,"useCameraBounds",false);Set(grid,"maxRockObjects",64);Set(grid,"horizontalRadius",2);Set(grid,"rowsAhead",4);Set(fx,"player",state);Set(fx,"grid",grid);Set(fx,"catalog",catalog);Set(movement,"rockSpawner",grid);Set(movement,"playerSystem",state);Set(movement,"limitToCameraTop",false);
        Set(fx,"economy",economy);
        root.SetActive(true);typeof(RockGridSpawner).GetMethod("Start",Flags).Invoke(grid,null);grid.enabled=false;movement.enabled=false;state.BeginRun();state.CompleteRunStart();
        state.TrySpendMove();int before=state.CurrentMoves;Give(7);Check(state.CurrentMoves==before+1,"Hodolite restores exactly one move");Give(7);Check(state.CurrentMoves==state.MaxMoves,"Charge does not overfill capacity");
        Give(10);Give(10);Check(fx.MoneyComboCount==2&&state.MovementSpeed==10,"Chargers collect combo without accelerating");Give(10);Check(fx.MoneyComboCount==3&&fx.MoneyComboSeconds==6&&fx.PendingComboCoins==6,"Third charger prepares six bonus coins and refreshes six seconds");fx.Advance(6);Check(state.MovementSpeed==10&&fx.MoneyComboCount==0,"Combo expiration leaves normal movement speed");
        Give(13);Check(Mathf.Approximately(state.MovementSpeed,13)&&fx.SpeedSeconds==3,"Gran Nitro boosts movement by 30 percent");Give(13);Check(Mathf.Approximately(state.MovementSpeed,13)&&fx.SpeedSeconds==3,"Repeated speed stones refresh rather than multiply the boost");fx.Advance(3);Check(state.MovementSpeed==10,"Temporary speed restores automatically");
        Give(10);Give(10);Give(10);actor.transform.position=new Vector3(0,3,0);typeof(PlayerMovement).GetMethod("BeginStep",Flags).Invoke(movement,new object[]{Vector2Int.right,true});
        Check(state.MovementSpeed==10&&Get<Sequence>(movement,"moveSequence").Duration()>0,"Money combo does not change movement or dash timing");Get<Sequence>(movement,"moveSequence")?.Complete(true);fx.Clear();
        Give(11);Check(fx.HasMeteor&&state.DrillDamage==1,"Meteor stores a one-hit charge without altering permanent damage");Check(state.ConsumeAttackDamage()==10&&state.ConsumeAttackDamage()==1,"Meteor damage is exactly ten for one attack");Give(11);
        var empty=new Vector3(0,3,0);actor.transform.position=Vector3.zero;movement.TryMove(Vector2Int.up);Get<Sequence>(movement,"moveSequence")?.Complete(true);Check(fx.HasMeteor,"Moving through empty cells preserves meteor damage");
        state.RecoverMoves(99);var strong=Find(3);actor.transform.position=strong+Vector3.up*3;Check(movement.TryMove(Vector2Int.down),"Actual movement can attack a strong stone");Get<Sequence>(movement,"moveSequence")?.Complete(true);Check(grid.GetRockHealthAt(strong)==0&&!fx.HasMeteor&&state.DrillDamage==1,"Actual impact spends the 10-damage charge and restores base damage");
        var clay=Find(9);long clayLoot=economy.Inventory.TotalRocks;
        var firstClay=grid.HitRockAt(clay,int.MaxValue);Check(firstClay.HadRock&&!firstClay.Destroyed&&firstClay.RemainingHealth==1&&economy.Inventory.TotalRocks==clayLoot,"Clay survives an arbitrarily strong first hit and gives no loot");
        var secondClay=grid.HitRockAt(clay,1);Check(secondClay.Destroyed&&economy.Inventory.TotalRocks==clayLoot+1,"Clay breaks on its second positive hit exactly once");
        clay=Find(9);grid.HitRockAt(clay,0);grid.HitRockAt(clay,-2);Check(grid.GetRockHealthAt(clay)==2,"Zero and negative damage do not count as clay hits");
        grid.HitRockAt(clay,2,true);Check(grid.GetRockHealthAt(clay)==1&&grid.HitRockAt(clay,10,true).CanEnter,"Secondary hits also respect the two-hit clay rule");
        clay=Find(9);actor.transform.position=clay+Vector3.up*3;state.RecoverMoves(99);Give(11);movement.TryMove(Vector2Int.down);Get<Sequence>(movement,"moveSequence")?.Complete(true);
        Check(grid.GetRockHealthAt(clay)==1&&!fx.HasMeteor&&Vector3.Distance(actor.transform.position,clay+Vector3.up*3)<.01f,"Meteor is spent on clay's first hit and the player bounces back");
        state.RecoverMoves(99);movement.TryMove(Vector2Int.down);Get<Sequence>(movement,"moveSequence")?.Complete(true);Check(grid.GetRockHealthAt(clay)==0&&Vector3.Distance(actor.transform.position,clay)<.01f,"The second movement attack enters the destroyed clay cell");
        Give(12);Give(12);int hp=state.CurrentHealth;state.TakeDamage(99);Check(state.CurrentHealth==hp&&!fx.HasShield,"Single refreshed shield absorbs one hit of any strength");state.TakeDamage(1);Check(state.CurrentHealth==hp-1,"Second hit reaches health after shield consumption");
        fx.Clear();Give(18);Set(state,"<CurrentMoves>k__BackingField",0);Check(state.CanMove&&!movement.TryMove(Vector2Int.zero)&&fx.FreeSteps==2,"Free steps enable empty budgets and invalid input does not spend them");Check(state.TrySpendMove()&&state.TrySpendMove()&&state.CurrentMoves==0&&!state.TrySpendMove(),"Exactly two steps remain free with an empty move budget");
        state.RecoverMoves(99);fx.Clear();Give(14);int xp=0;state.ExperienceCollected+=info=>xp+=info.Amount;
        for(int i=0;i<6;i++)grid.HitRockAt(Find(1),10);
        Check(xp==5&&fx.LuckCharges==0,"Luck grants one base experience for exactly five gray stones");
        Give(17);long coins=economy.Inventory.Coins;
        for(int i=0;i<6;i++)grid.HitRockAt(Find(1),10);
        Check(economy.Inventory.Coins-coins==11&&fx.GoldCharges==0,"Gold adds one coin to five genuine destructions only");Give(17);coins=economy.Inventory.Coins;grid.HitRockAt(Find(3),10);Check(economy.Inventory.Coins-coins==5,"Gold cannot raise a strong rock above the five-coin cap");
        fx.Clear();int oldXp=xp;Give(20);Check(xp-oldXp==5,"Beacon grants five base experience without changing the pursuer");
        Give(13);Give(14);Give(17);Give(18);int luckBefore=fx.LuckCharges;Give(21);Check(fx.SpeedSeconds==5&&fx.LuckCharges==luckBefore&&fx.GoldCharges==6&&fx.FreeSteps==3,"Stabilizer extends active time and charge budgets with bounded caps");
        for(int i=0;i<20;i++)Give(21);Check(fx.SpeedSeconds<=5&&fx.LuckCharges<=6&&fx.GoldCharges<=6&&fx.FreeSteps<=3,"Repeated stabilizers cannot grow bonuses without a bound");
        fx.Clear();Give(11,true);Give(12,true);Give(13,true);Give(16,true);Check(!fx.HasMeteor&&!fx.HasShield&&fx.SpeedSeconds==0,"Secondary destructions never activate special effects");
        var bomb=Find(16);var offsets=new[]{Vector3.left*3,Vector3.right*3,Vector3.down*3,Vector3.up*3};int[] health=offsets.Select(o=>Mathf.Max(0,grid.GetRockHealthAt(bomb+o)-(grid.GetRockTypeIdAt(bomb+o)==9?1:2))).ToArray();int killed=0;grid.RockDestroyed+=_=>killed++;
        grid.HitRockAt(bomb,10);Check(offsets.Select((o,i)=>grid.GetRockHealthAt(bomb+o)==health[i]).All(v=>v)&&killed<=5,"Real explosion hits four neighbors for two damage without recursive chains");
        var beam=Find(15);health=Enumerable.Range(1,3).Select(i=>Mathf.Max(0,grid.GetRockHealthAt(beam+Vector3.right*3*i)-(grid.GetRockTypeIdAt(beam+Vector3.right*3*i)==9?1:2))).ToArray();killed=0;grid.HitRockAt(beam,10,false,Vector2Int.right);
        Check(Enumerable.Range(1,3).All(i=>grid.GetRockHealthAt(beam+Vector3.right*3*i)==health[i-1])&&killed<=4,"Actual beam follows the attack direction across exactly three cells");
        fx.Clear();var charged=Find(7);coins=economy.Inventory.Coins;long rocks=economy.Inventory.TotalRocks;grid.HitRockAt(charged,10);grid.HitRockAt(charged,10);Check(economy.Inventory.TotalRocks==rocks+1&&economy.Inventory.Coins==coins,"Repeated visits do not duplicate salvage or zero-value rewards");
        Give(10);Give(12);Give(11);state.TakeDamage(99);state.TakeDamage(99);Check(state.IsDead&&!fx.HasShield&&!fx.HasMeteor&&fx.MoneyComboCount==0&&fx.SpeedSeconds==0,"Death clears every run-only bonus");
        Check(grid.TotalRockCount<=grid.RockObjectLimit,"All special hits retain the existing terrain object budget");root.SetActive(false);Destroy(root);
        var mainFx=FindFirstObjectByType<PlayerRockEffects>();var mainCatalog=catalog;
        foreach(int id in new[]{10,10,10,11,12,13,14,17,18}){var t=catalog.Find(id);mainFx.ProcessDestroyed(new RockDestroyedInfo(Vector3.zero,id,t.RockSprites[0],t.BaseExperience));}
        var v=FindFirstObjectByType<RockEffectVisuals>();int objects=v.GetComponentsInChildren<Transform>(true).Length;
        for(int i=0;i<100;i++){v.Puddle(new Vector3(0,-3,0),10);v.Pulse(new Vector3(3,-3,0),Color.yellow);}
        Check(v.GetComponentsInChildren<Transform>(true).Length==objects&&Get<SpriteRenderer[]>(v,"puddles").Length==16&&Get<SpriteRenderer[]>(v,"pulses").Length==12,"Puddles and flashes reuse 16 plus 12 prebuilt visual slots");
    }
    private IEnumerator Start()
    {
        yield return null;yield return null;
        var chaser=FindFirstObjectByType<ChazerController>();if(chaser!=null)chaser.enabled=false;
        var hub=FindFirstObjectByType<HubController>();
        if(hub!=null&&hub.RequestLaunch())Get<Sequence>(hub,"launch")?.Complete(true);
        try{Verify();}catch(Exception e){Check(false,"Exception: "+e);}
        yield return null;
        Check(FindFirstObjectByType<RockEffectsHud>().GetComponent<TMP_Text>().text.Contains("ЩИТ"),"HUD displays active shield and run bonuses once per frame");
        try
        {
            var aura=Get<SpriteRenderer>(FindFirstObjectByType<PlayerRockEffects>(),"shieldAura");
            aura.enabled=false;Capture("shield-hidden",540,960);aura.enabled=true;Capture("effects-portrait",540,960);
            Check(!File.ReadAllBytes("../../Tests/RockEffects/Previews/shield-hidden.png").SequenceEqual(File.ReadAllBytes("../../Tests/RockEffects/Previews/effects-portrait.png")),"Shield aura is visible in actual rendered pixels");
            Capture("effects-landscape",960,540);
        }
        catch(Exception e){Check(false,"Capture: "+e);}
        string result=report.AppendLine("RESULT: "+(checks-failures)+"/"+checks+" passed").ToString();Directory.CreateDirectory("../../Tests/RockEffects");File.WriteAllText("../../Tests/RockEffects/PlayMode-results.txt",result);Debug.Log(result);EditorApplication.Exit(failures==0?0:1);
    }
    private void Capture(string name,int width,int height)
    {
        var camera=Camera.main;var ui=FindFirstObjectByType<UIPlayer>();var canvas=ui.GetComponent<Canvas>();var mode=canvas.renderMode;var cam=canvas.worldCamera;float distance=canvas.planeDistance,aspect=camera.aspect;var old=camera.targetTexture;var active=RenderTexture.active;
        var target=new RenderTexture(width,height,24);target.Create();camera.targetTexture=target;camera.aspect=(float)width/height;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
        typeof(CanvasScaler).GetMethod("Handle",Flags).Invoke(ui.GetComponent<CanvasScaler>(),null);Canvas.ForceUpdateCanvases();
        Check(!FindFirstObjectByType<RockEffectsHud>().GetComponent<TMP_Text>().isTextOverflowing,name+" status text fits");
        RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});RenderTexture.active=target;var pixels=new Texture2D(width,height,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();Directory.CreateDirectory("../../Tests/RockEffects/Previews");File.WriteAllBytes("../../Tests/RockEffects/Previews/"+name+".png",pixels.EncodeToPNG());DestroyImmediate(pixels);
        RenderTexture.active=active;camera.targetTexture=old;camera.aspect=aspect;canvas.renderMode=mode;canvas.worldCamera=cam;canvas.planeDistance=distance;target.Release();DestroyImmediate(target);
    }
}
#endif
