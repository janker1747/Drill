#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEditor;

public sealed class WorkshopVerification:MonoBehaviour
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private readonly StringBuilder report=new();private int checks,failures;
    private sealed class Memory:IRockEconomyStorage {public string Json="";public int Saves;public string Load()=>Json;public void Save(string json){Json=json;Saves++;}}
    private static T Get<T>(object o,string field)=>(T)o.GetType().GetField(field,Flags).GetValue(o);
    private static void Set(object o,string field,object value)=>o.GetType().GetField(field,Flags).SetValue(o,value);
    private void Check(bool value,string label){checks++;if(!value)failures++;report.AppendLine((value?"PASS ":"FAIL ")+label);}
    private static void Finish(MetaProgressionMenu menu)=>Get<Tween>(menu,"slideTween")?.Complete(true);
    private void ModelAndPlayer(RockEconomy source)
    {
        var catalog=FindFirstObjectByType<PlayerSystem>().UpgradeCatalog;
        Check(catalog.Count==5&&catalog.Get(1).stat==PlayerUpgradeStat.Recovery,"Catalog offers exactly the five agreed base stats");
        var store=new Memory{Json="{\"version\":1,\"balance\":2000,\"runSequence\":7,\"paidRunNumber\":7,\"rocks\":[{\"id\":2,\"owned\":true,\"enabled\":true}],\"artifacts\":[\"tip\"]}"};
        var p=new RockProgression(source.Catalog,store,source.Artifacts);
        Check(p.Balance==2000&&p.IsOwned(source.Catalog.Find(2))&&p.IsArtifactOwned("tip")&&p.UpgradeLevel(PlayerUpgradeStat.Moves)==0,"Old saves retain currency, research and artifacts without an upgrades field");
        Check(p.TryBuyUpgrade(catalog,PlayerUpgradeStat.Moves)&&p.Balance==1975&&p.UpgradeLevel(PlayerUpgradeStat.Moves)==1&&store.Saves==1,"Upgrade purchase commits cost and level in one save");
        Check(p.TryBuyUpgrade(catalog,PlayerUpgradeStat.Moves)&&p.Balance==1935&&store.Saves==2,"Next level uses the configured increasing price");
        var restored=new RockProgression(source.Catalog,store,source.Artifacts);
        Check(restored.Balance==1935&&restored.UpgradeLevel(PlayerUpgradeStat.Moves)==2&&restored.IsArtifactOwned("tip"),"Saved levels restore alongside the shared wallet");
        Check(!new RockProgression(source.Catalog,new Memory()).TryBuyUpgrade(catalog,PlayerUpgradeStat.Health),"Insufficient money cannot buy upgrades");
        Check(!p.TryBuyUpgrade(catalog,(PlayerUpgradeStat)999)&&!p.TryBuyUpgrade(null,PlayerUpgradeStat.Moves),"Unknown upgrade and missing catalog cannot spend currency");
        var actorStore=new Memory{Json="{\"balance\":10000}"};
        var root=new GameObject("Player upgrade fixture");root.SetActive(false);var economy=root.AddComponent<RockEconomy>();economy.Initialize(source.Catalog,actorStore,source.Artifacts);
        var player=root.AddComponent<PlayerSystem>();Set(player,"upgradeCatalog",catalog);Set(player,"economy",economy);Set(player,"maxMoves",10);Set(player,"moveRecoveryTime",.25f);Set(player,"movementSpeed",10f);
        int lm=PlayerPrefs.GetInt("Drill.MetaProgression.Moves",0),ld=PlayerPrefs.GetInt("Drill.MetaProgression.Damage",0),lh=PlayerPrefs.GetInt("Drill.MetaProgression.Health",0);float ls=PlayerPrefs.GetFloat("Drill.MetaProgression.Speed",0);
        PlayerPrefs.SetInt("Drill.MetaProgression.Moves",2);PlayerPrefs.SetInt("Drill.MetaProgression.Damage",1);PlayerPrefs.SetInt("Drill.MetaProgression.Health",0);PlayerPrefs.SetFloat("Drill.MetaProgression.Speed",1);
        root.SetActive(true);player.enabled=false;
        Check(player.MaxMoves==12&&player.DrillDamage==2&&player.MaxHealth==1&&player.MovementSpeed==11,"Legacy permanent bonuses remain effective with the new catalog");
        int current=player.CurrentMoves;long before=economy.Progression.Balance;
        Check(player.TryPurchaseUpgrade(PlayerUpgradeStat.Moves)&&player.MaxMoves==13&&player.CurrentMoves==current+1&&economy.Progression.Balance==before-25,"Buying capacity applies immediately and adds exactly one current move");
        Check(player.TryPurchaseUpgrade(PlayerUpgradeStat.Recovery)&&Mathf.Abs(player.MoveRecoveryTime-.225f)<.00001f,"Recovery upgrade reduces the actual regeneration interval");
        for(int i=0;i<12;i++)player.TryPurchaseUpgrade(PlayerUpgradeStat.Recovery);
        before=economy.Progression.Balance;
        Check(Mathf.Abs(player.MoveRecoveryTime-.1f)<.00001f&&!player.TryPurchaseUpgrade(PlayerUpgradeStat.Recovery)&&economy.Progression.Balance==before,"Recovery stops at the existing 0.1-second limit without charging again");
        Check(player.TryPurchaseUpgrade(PlayerUpgradeStat.Health)&&player.CurrentHealth==2&&player.MaxHealth==2&&!player.TryPurchaseUpgrade(PlayerUpgradeStat.Health),"Health purchase grants the second heart and respects the two-health cap");
        for(int i=0;i<8;i++)player.TryPurchaseUpgrade(PlayerUpgradeStat.Damage);
        Check(player.DrillDamage==5&&!player.TryPurchaseUpgrade(PlayerUpgradeStat.Damage),"Damage respects the existing cap of five");
        float speed=player.MovementSpeed;Check(player.TryUpgradeMovementSpeed()&&Mathf.Abs(player.MovementSpeed-speed-1)<.00001f,"Legacy public speed API now purchases one paid level");
        int moves=player.MaxMoves;economy.Progression.TryUnlockArtifact("tip");
        Check(player.MaxMoves==moves&&player.CurrentHealth==2,"Unrelated wallet events do not stack upgrades or duplicate resources");
        var loadedRoot=new GameObject("Reloaded player fixture");loadedRoot.SetActive(false);var loadedEconomy=loadedRoot.AddComponent<RockEconomy>();loadedEconomy.Initialize(source.Catalog,new Memory{Json=actorStore.Json},source.Artifacts);
        var loadedPlayer=loadedRoot.AddComponent<PlayerSystem>();Set(loadedPlayer,"upgradeCatalog",catalog);Set(loadedPlayer,"economy",loadedEconomy);Set(loadedPlayer,"maxMoves",10);Set(loadedPlayer,"moveRecoveryTime",.25f);Set(loadedPlayer,"movementSpeed",10f);loadedRoot.SetActive(true);
        Check(loadedPlayer.MaxMoves==player.MaxMoves&&loadedPlayer.DrillDamage==player.DrillDamage&&loadedPlayer.MaxHealth==player.MaxHealth&&Mathf.Approximately(loadedPlayer.MovementSpeed,player.MovementSpeed)&&Mathf.Approximately(loadedPlayer.MoveRecoveryTime,player.MoveRecoveryTime)&&loadedPlayer.CurrentMoves==loadedPlayer.MaxMoves,"A newly loaded player restores all five upgrades exactly once with full resources");loadedRoot.SetActive(false);Destroy(loadedRoot);
        player.BeginRun();before=economy.Progression.Balance;
        Check(!player.TryPurchaseUpgrade(PlayerUpgradeStat.Speed)&&!player.TryUpgradeMaxMoves()&&economy.Progression.Balance==before,"First movement locks both new and legacy upgrade APIs");
        player.CompleteRunStart();player.TrySpendMove();Set(player,"recoveryElapsed",.11f);typeof(PlayerSystem).GetMethod("Update",Flags).Invoke(player,null);
        Check(player.CurrentMoves==player.MaxMoves,"Actual regeneration uses the purchased 0.1-second interval");
        player.TakeDamage(999);Check(!player.TryPurchaseUpgrade(PlayerUpgradeStat.Speed),"Death cannot purchase or resurrect the player");
        root.SetActive(false);Destroy(root);
        PlayerPrefs.SetInt("Drill.MetaProgression.Moves",lm);PlayerPrefs.SetInt("Drill.MetaProgression.Damage",ld);PlayerPrefs.SetInt("Drill.MetaProgression.Health",lh);PlayerPrefs.SetFloat("Drill.MetaProgression.Speed",ls);
    }
    private IEnumerator Start()
    {
        yield return null;yield return null;
        var player=FindFirstObjectByType<PlayerSystem>();var movement=FindFirstObjectByType<PlayerMovement>();var economy=FindFirstObjectByType<RockEconomy>();var menu=FindFirstObjectByType<MetaProgressionMenu>();var ui=FindFirstObjectByType<UIPlayer>();
        player.enabled=false;movement.enabled=false;var chaser=FindFirstObjectByType<ChazerController>();if(chaser!=null)chaser.enabled=false;
        try
        {
            ModelAndPlayer(economy);
            var original=economy.Progression;var fixture=new RockProgression(economy.Catalog,new Memory{Json="{\"balance\":1000}"},economy.Artifacts);Set(economy,"<Progression>k__BackingField",fixture);
            var apply=(Action)Delegate.CreateDelegate(typeof(Action),player,typeof(PlayerSystem).GetMethod("OnProgressionChanged",Flags));original.Changed-=apply;fixture.Changed+=apply;apply();
            var rows=Get<MetaUpgradeRow[]>(menu,"upgradeRows");int objects=ui.GetComponentsInChildren<Transform>(true).Length;
            Check(!menu.IsOpen&&!menu.BlocksMovement&&rows.Length==5,"New workshop starts hidden with five fixed rows");
            menu.OpenMenu();Check(menu.IsTransitioning&&!rows[0].PurchaseButton.interactable,"Opening animation blocks purchases");Finish(menu);
            Check(menu.BlocksMovement&&!movement.TryMove(Vector2Int.down),"Open workshop blocks player movement");
            rows[0].PurchaseButton.onClick.Invoke();Check(fixture.Balance==975&&fixture.UpgradeLevel(PlayerUpgradeStat.Moves)==1&&Get<TMP_Text>(menu,"walletLabel").text.Contains("975"),"Real row button buys a level and refreshes the wallet");
            for(int i=0;i<10;i++){menu.CloseMenu();Finish(menu);menu.OpenMenu();Finish(menu);}
            Check(ui.GetComponentsInChildren<Transform>(true).Length==objects,"Repeated opening creates no UI objects or extra rows");
            Capture(ui,menu,"workshop-portrait",540,960);Capture(ui,menu,"workshop-landscape",960,540);
            fixture.TryBuyUpgrade(player.UpgradeCatalog,PlayerUpgradeStat.Health);menu.CloseMenu();Finish(menu);menu.OpenMenu();Finish(menu);
            Check(Get<MetaUpgradeRow[]>(menu,"upgradeRows").First(r=>r.Stat==PlayerUpgradeStat.Health).PriceLabel=="МАКС.","Purchased final level displays MAX");
            var shop=FindFirstObjectByType<RockShopView>();shop.Open();Finish(menu);Check(shop.IsOpen&&!menu.IsOpen,"Opening the rock shop closes the workshop");menu.OpenMenu();Finish(menu);Check(menu.IsOpen&&!shop.IsOpen,"Opening the workshop closes the rock shop");
            menu.CloseMenu();Finish(menu);rows[0].PurchaseButton.onClick.Invoke();Check(fixture.UpgradeLevel(PlayerUpgradeStat.Moves)==1,"Closed workshop rejects direct button invocation");
            Set(economy,"<Progression>k__BackingField",original);
            fixture.Changed-=apply;original.Changed+=apply;apply();
        }
        catch(Exception e){Check(false,"Exception: "+e);}
        report.AppendLine("RESULT: "+(checks-failures)+"/"+checks+" passed");string result=report.ToString();Directory.CreateDirectory("../../Tests/Workshop");File.WriteAllText("../../Tests/Workshop/PlayMode-results.txt",result);Debug.Log(result);EditorApplication.Exit(failures==0?0:1);
    }
    private void Capture(UIPlayer ui,MetaProgressionMenu menu,string name,int width,int height)
    {
        var camera=Camera.main;var canvas=ui.GetComponent<Canvas>();var oldMode=canvas.renderMode;var oldCamera=canvas.worldCamera;float oldDistance=canvas.planeDistance,aspect=camera.aspect;var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
        var target=new RenderTexture(width,height,24);target.Create();camera.targetTexture=target;camera.aspect=(float)width/height;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
        typeof(CanvasScaler).GetMethod("Handle",Flags).Invoke(ui.GetComponent<CanvasScaler>(),null);Canvas.ForceUpdateCanvases();Get<MetaUpgradeWindowLayout>(menu,"windowLayout").Refresh();Canvas.ForceUpdateCanvases();
        var design=Get<RectTransform>(Get<MetaUpgradeWindowLayout>(menu,"windowLayout"),"design");var corners=new Vector3[4];design.GetWorldCorners(corners);
        Check(corners.All(c=>((RectTransform)ui.transform).rect.Contains(ui.transform.InverseTransformPoint(c))),name+" stays within the canvas");
        Check(menu.GetComponentsInChildren<TMP_Text>().All(t=>!t.isTextOverflowing),name+" text fits its assigned rectangles");
        RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});RenderTexture.active=target;
        var pixels=new Texture2D(width,height,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();Directory.CreateDirectory("../../Tests/Workshop/Previews");File.WriteAllBytes("../../Tests/Workshop/Previews/"+name+".png",pixels.EncodeToPNG());DestroyImmediate(pixels);
        RenderTexture.active=oldActive;camera.targetTexture=oldTarget;camera.aspect=aspect;canvas.renderMode=oldMode;canvas.worldCamera=oldCamera;canvas.planeDistance=oldDistance;target.Release();DestroyImmediate(target);Canvas.ForceUpdateCanvases();
    }
}
#endif
