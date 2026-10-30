using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class ScanLoadoutVerification
{
    private sealed class Memory:IRockEconomyStorage
    {public string Json="";public int Saves;public string Load()=>Json;public void Save(string json){Json=json;Saves++;}}
    private static T Get<T>(Object o,string key)where T:Object=>new SerializedObject(o).FindProperty(key).objectReferenceValue as T;
    private static void Ref(Object o,string key,Object value){var s=new SerializedObject(o);s.FindProperty(key).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void Check(bool pass,string label,List<string> log)=>log.Add((pass?"PASS ":"FAIL ")+label);
    private static string Finish(string name,List<string> log)
    {
        int failed=log.Count(l=>l.StartsWith("FAIL"));log.Add("RESULT: "+(log.Count-failed)+" passed, "+failed+" failed");
        Directory.CreateDirectory("Tests/ScanLoadout");File.WriteAllLines("Tests/ScanLoadout/"+name+"-results.txt",log);return string.Join("\n",log);
    }
    public static string Model()
    {
        var catalog=Object.FindFirstObjectByType<RockEconomy>().Catalog;var log=new List<string>();
        var store=new Memory();var p=new RockProgression(catalog,store);
        Check(p.UnlockedScanSlots==1&&p.EnabledOptionalCount==0,"One free empty slot on a new profile",log);
        Check(new[]{1,2,3,9}.All(id=>p.IsEnabled(catalog.Find(id))),"All four base rocks remain mandatory",log);
        Check(!p.TryAssignScanSlot(0,7)&&!p.TryUnlockScanSlot(1)&&!p.TryAssignScanSlot(-1,0),"Unowned stones, insufficient funds and invalid indices are rejected",log);
        Check(!p.TrySetEnabled(1,false)&&!p.TrySetEnabled(2,false)&&!p.TrySetEnabled(3,false)&&!p.TrySetEnabled(9,false),"Base stones cannot be removed",log);
        var richStore=new Memory{Json="{\"balance\":10000}"};p=new RockProgression(catalog,richStore);
        long original=p.Balance;int price=catalog.Find(7).UnlockPrice;
        Check(p.TryResearch(7)&&p.IsOwned(catalog.Find(7))&&p.Balance==original-price&&p.EnabledOptionalCount==0,"Research charges once and does not auto-select a rock",log);
        int saves=richStore.Saves;Check(!p.TryResearch(7)&&richStore.Saves==saves,"Repeated research cannot charge twice",log);
        Check(p.TryAssignScanSlot(0,7)&&p.IsEnabled(catalog.Find(7))&&p.EnabledOptionalCount==1,"Owned rock can be assigned to free slot",log);
        saves=richStore.Saves;Check(p.TryAssignScanSlot(0,7)&&richStore.Saves==saves,"Same selection does not rewrite the save",log);
        Check(!p.TryAssignScanSlot(1,7)&&!p.TryAssignScanSlot(0,1)&&!p.TryAssignScanSlot(0,999),"Locked slot, mandatory and unknown rock assignments are rejected",log);
        long before=p.Balance;saves=richStore.Saves;
        Check(!p.TryUnlockScanSlot(0)&&!p.TryUnlockScanSlot(2)&&p.Balance==before&&richStore.Saves==saves,"Free slot and out-of-order purchase cannot spend money",log);
        Check(p.TryUnlockScanSlot(1)&&p.UnlockedScanSlots==2&&p.Balance==before-250&&p.GetScanSlot(1)==0,"Second slot costs 250 and starts empty",log);
        before=p.Balance;saves=richStore.Saves;
        Check(!p.TryUnlockScanSlot(1)&&p.Balance==before&&richStore.Saves==saves,"Already opened slot cannot charge twice",log);
        Check(p.TryResearch(10)&&p.TryAssignScanSlot(1,10),"Second researched rock can occupy second slot",log);
        Check(p.TryAssignScanSlot(0,10)&&p.GetScanSlot(0)==10&&p.GetScanSlot(1)==7,"Choosing an assigned rock swaps slots without duplicates",log);
        Check(p.TryAssignScanSlot(1,0)&&p.EnabledOptionalCount==1&&!p.IsEnabled(catalog.Find(7)),"Clearing a slot retains research but removes the rock from the pool",log);
        before=p.Balance;Check(p.TryUnlockScanSlot(2)&&p.Balance==before-500&&p.UnlockedScanSlots==3,"Third slot costs 500",log);
        before=p.Balance;Check(p.TryUnlockScanSlot(3)&&p.Balance==before-1000&&p.UnlockedScanSlots==4,"Fourth slot costs 1000",log);
        Check(!p.TryUnlockScanSlot(4)&&!p.TryAssignScanSlot(4,7),"Four-slot hard limit is enforced",log);
        p.TryResearch(11);p.TryResearch(12);int[] ids={7,10,11,12};for(int i=0;i<4;i++)p.TryAssignScanSlot(i,ids[i]);
        Check(p.EnabledOptionalCount==4&&ids.All(id=>p.IsEnabled(catalog.Find(id))),"Four opened slots support four different optional rocks",log);
        var loaded=new RockProgression(catalog,richStore);
        Check(loaded.UnlockedScanSlots==4&&Enumerable.Range(0,4).All(i=>loaded.GetScanSlot(i)==ids[i])&&loaded.Balance==p.Balance,"Capacity, ordered selections and balance survive reload",log);
        var poorStore=new Memory{Json="{\"balance\":249}"};var poor=new RockProgression(catalog,poorStore);
        Check(!poor.TryUnlockScanSlot(1)&&poor.Balance==249&&poorStore.Saves==0,"Insufficient slot funds do not save or spend",log);
        var exactStore=new Memory{Json="{\"balance\":250}"};var exact=new RockProgression(catalog,exactStore);
        Check(exact.TryUnlockScanSlot(1)&&exact.Balance==0&&exactStore.Saves==1&&exact.UnlockedScanSlots==2,"Exact funds atomically save balance and capacity",log);
        string legacy="{\"balance\":777,\"artifacts\":[\"tip\"],\"upgrades\":[{\"id\":\"Moves\",\"level\":2}],\"rocks\":["+string.Join(",",ids.Select(id=>"{\"id\":"+id+",\"owned\":true,\"enabled\":true}"))+"]}";
        var legacyStore=new Memory{Json=legacy};var migrated=new RockProgression(catalog,legacyStore);
        Check(migrated.Balance==777&&ids.All(id=>migrated.IsOwned(catalog.Find(id)))&&migrated.IsArtifactOwned("tip")&&migrated.UpgradeLevel(PlayerUpgradeStat.Moves)==2,"Migration preserves money, rock purchases, artifacts and meta upgrades",log);
        Check(migrated.UnlockedScanSlots==1&&migrated.GetScanSlot(0)==7&&migrated.EnabledOptionalCount==1,"Migration retains first old selection in the free slot",log);
        migrated.BeginRun();var again=new RockProgression(catalog,legacyStore);
        Check(again.UnlockedScanSlots==1&&again.GetScanSlot(0)==7&&ids.All(id=>again.IsOwned(catalog.Find(id))),"Migrated capacity does not reset or lose research after saving",log);
        var corrupt=new RockProgression(catalog,new Memory{Json="{\"balance\":-8,\"scanSlotsVersion\":1,\"unlockedScanSlots\":99,\"scanSlots\":[7,7,999,1,10],\"rocks\":[{\"id\":7,\"owned\":true}]}"});
        Check(corrupt.Balance==0&&corrupt.UnlockedScanSlots==4&&corrupt.GetScanSlot(0)==7&&corrupt.EnabledOptionalCount==1,"Corrupt capacity, duplicate/unknown/base assignments and negative balance recover safely",log);
        var custom=ScriptableObject.CreateInstance<ScanSlotCatalog>();var so=new SerializedObject(custom);so.FindProperty("prices").GetArrayElementAtIndex(1).intValue=17;so.ApplyModifiedPropertiesWithoutUndo();
        var configured=new RockProgression(catalog,new Memory{Json="{\"balance\":100}"},null,custom);
        Check(configured.ScanSlotPrice(1)==17&&configured.TryUnlockScanSlot(1)&&configured.Balance==83,"Configured slot prices are used by both model and UI",log);Object.DestroyImmediate(custom);
        var run=loaded.BeginRun();run.Record(1,0,5);run.Freeze();before=loaded.Balance;
        Check(loaded.Settle(run)&&!loaded.Settle(run)&&loaded.Balance==before+5,"Run rewards still settle exactly once",log);
        return Finish("Model",log);
    }
    public static string UI()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
        var log=new List<string>();var economy=Object.FindFirstObjectByType<RockEconomy>();long wallet=economy.Progression.Balance;
        var real=Object.FindFirstObjectByType<HubRockSelector>(FindObjectsInactive.Include);
        var shop=Object.FindFirstObjectByType<RockShopView>();
        shop.Open();shop.SelectTab(true);
        Check(!Get<Toggle>(shop,"included").gameObject.activeSelf,"Shop scan toggle is hidden",log);
        bool hologram=false;foreach(var c in shop.Cards.Where(c=>c.IsRock)){shop.SelectCard(c);if(new SerializedObject(Get<Image>(c,"icon")).FindProperty("m_Material").objectReferenceValue!=null)hologram=true;}
        Check(!hologram,"All stone icons use the normal UI material",log);
        Check(!shop.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("В СКАНЕ")||t.text.Contains("ВЫБРАНО ПОРОД")||t.text.Contains("ИСКАТЬ В СЛЕДУЮЩЕМ")),"Shop has no scan-management labels",log);
        shop.Close();
        var hubView=Object.FindFirstObjectByType<HubView>(FindObjectsInactive.Include);
        var hubSlots=new SerializedObject(hubView).FindProperty("slots");
        Check(Enumerable.Range(0,4).All(i=>!(hubSlots.GetArrayElementAtIndex(i).FindPropertyRelative("button").objectReferenceValue as Button).interactable),"Four base hub cells cannot be reassigned",log);
        (hubSlots.GetArrayElementAtIndex(4).FindPropertyRelative("button").objectReferenceValue as Button).onClick.Invoke();
        Check(real.IsOpen&&real.SelectedSlot==0&&!shop.IsOpen,"Actual first hub cell opens the separate selector",log);
        Check(!Get<HubController>(hubView,"hub").RequestLaunch(),"Launching is blocked while slot selection is open",log);real.Close();
        var realCanvas=real.GetComponentInParent<Canvas>().rootCanvas;
        var fixture=new GameObject("Scan verification economy");fixture.SetActive(false);var testEconomy=fixture.AddComponent<RockEconomy>();
        var store=new Memory{Json="{\"balance\":5000,\"scanSlotsVersion\":1,\"unlockedScanSlots\":1,\"scanSlots\":[0,0,0,0],\"rocks\":[{\"id\":7,\"owned\":true},{\"id\":10,\"owned\":true},{\"id\":11,\"owned\":true},{\"id\":12,\"owned\":true}]}"};
        testEconomy.Initialize(economy.Catalog,store,economy.Artifacts);
        var clone=Object.Instantiate(real.gameObject,real.transform.parent,false);clone.name="Verification selector";
        var selector=clone.GetComponent<HubRockSelector>();Ref(selector,"economy",testEconomy);Ref(selector,"hubView",null);Ref(selector,"hub",null);Ref(selector,"shop",null);Ref(selector,"workshop",null);
        try
        {
            selector.Open(1);Check(selector.IsOpen&&Get<Button>(selector,"unlock").interactable&&Get<TMP_Text>(selector,"unlockLabel").text.Contains("250"),"Locked cell shows its configured purchase",log);
            Get<Button>(selector,"unlock").onClick.Invoke();
            Check(testEconomy.Progression.UnlockedScanSlots==2&&testEconomy.Progression.Balance==4750&&!Get<Button>(selector,"unlock").gameObject.activeSelf,"Actual unlock button spends 250 once and opens selection",log);
            var option=selector.Options.First(c=>c.Type.TypeId==7);option.Button.onClick.Invoke();
            Check(!selector.IsOpen&&testEconomy.Progression.GetScanSlot(1)==7,"Actual rock button assigns the clicked hub slot and closes",log);
            selector.Open(1);Get<Button>(selector,"clear").onClick.Invoke();Check(testEconomy.Progression.GetScanSlot(1)==0,"Clear button removes the optional choice",log);
            selector.Open(3);Check(!Get<Button>(selector,"unlock").interactable,"Future locked slots cannot bypass progression",log);
            selector.Open(0);int count=clone.GetComponentsInChildren<RectTransform>(true).Length;
            for(int i=0;i<30;i++){selector.Close();selector.Open(i%2);}
            Check(count==clone.GetComponentsInChildren<RectTransform>(true).Length,"30 selector opens create no new UI objects",log);
            var root=real.GetComponentInParent<Canvas>().rootCanvas;
            foreach(var size in new[]{new Vector2Int(540,960),new Vector2Int(1920,1080)})
            {
                selector.Open(0);Capture(root,size,"selector-"+size.x+"x"+size.y,selector,log);
                selector.Open(2);Capture(root,size,"unlock-"+size.x+"x"+size.y,selector,log);
            }
            Check(wallet==economy.Progression.Balance,"All purchase/selection UI tests use memory storage and preserve real wallet",log);
        }
        finally{Object.DestroyImmediate(clone);Object.DestroyImmediate(fixture);}
        Capture(realCanvas,new Vector2Int(540,960),"hub-540x960",real,log);
        Capture(realCanvas,new Vector2Int(1920,1080),"hub-1920x1080",real,log);
        return Finish("UI",log);
    }
    private static void Capture(Canvas root,Vector2Int size,string name,HubRockSelector selector,List<string> log)
    {
        Directory.CreateDirectory("Docs/Previews/ScanLoadout");var mode=root.renderMode;var previousCamera=root.worldCamera;float distance=root.planeDistance;
        var go=new GameObject("Scan capture camera");go.hideFlags=HideFlags.HideAndDontSave;var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);
        var target=new RenderTexture(size.x,size.y,24);var tex=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);var previous=RenderTexture.active;
        try
        {
            camera.targetTexture=target;root.renderMode=RenderMode.ScreenSpaceCamera;root.worldCamera=camera;root.planeDistance=10;
            for(int i=0;i<3;i++){Canvas.ForceUpdateCanvases();selector.LayoutNow();Object.FindFirstObjectByType<HubView>(FindObjectsInactive.Include)?.Layout();Canvas.ForceUpdateCanvases();camera.Render();}
            RenderTexture.active=target;tex.ReadPixels(new Rect(0,0,size.x,size.y),0,0);tex.Apply();File.WriteAllBytes("Docs/Previews/ScanLoadout/"+name+".png",tex.EncodeToPNG());
            var texts=selector.GetComponentsInChildren<TMP_Text>();foreach(var text in texts)text.ForceMeshUpdate();
            string bad=string.Join(",",texts.Where(t=>t.isTextOverflowing).Select(t=>t.name));Check(bad.Length==0,name+" text fits "+bad,log);
        }
        finally{root.renderMode=mode;root.worldCamera=previousCamera;root.planeDistance=distance;RenderTexture.active=previous;camera.targetTexture=null;Object.DestroyImmediate(go);Object.DestroyImmediate(tex);target.Release();Object.DestroyImmediate(target);Canvas.ForceUpdateCanvases();}
    }
}
