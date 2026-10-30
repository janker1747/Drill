using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Editor-frame integration checks. All purchases use an isolated in-memory save.
public static class WorkshopV4Verification
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    const string Output="Docs/Previews/Workshop-v4";
    static readonly Stack<IEnumerator> stack=new();
    static readonly List<string> log=new();
    static bool running;
    sealed class Memory:IRockEconomyStorage
    {
        public string Json="{\"balance\":10000}";
        public string Load()=>Json;
        public void Save(string json)=>Json=json;
    }
    static T Get<T>(object o,string key)=>(T)o.GetType().GetField(key,Flags).GetValue(o);
    static void Set(object o,string key,object value)=>o.GetType().GetField(key,Flags).SetValue(o,value);
    static void Check(bool pass,string label)=>log.Add((pass?"PASS ":"FAIL ")+label);
    public static string Start()
    {
        if(!Application.isPlaying||running)throw new InvalidOperationException("Enter Play Mode first; no concurrent verification.");
        Directory.CreateDirectory(Output);log.Clear();stack.Push(Verify());running=true;EditorApplication.update+=Tick;return "Workshop integration checks started";
    }
    static void Tick()
    {
        try
        {
            while(stack.Count>0)
            {
                var e=stack.Peek();if(!e.MoveNext()){stack.Pop();continue;}
                if(e.Current is IEnumerator child){stack.Push(child);continue;}return;
            }
        }
        catch(Exception e){log.Add("FAIL "+e);while(stack.Count>0)(stack.Pop() as IDisposable)?.Dispose();}
        running=false;EditorApplication.update-=Tick;
        log.Add("RESULT: "+log.Count(x=>x.StartsWith("PASS"))+" passed, "+log.Count(x=>x.StartsWith("FAIL"))+" failed");
        File.WriteAllLines(Output+"/verification.txt",log);Debug.Log(log.Last());
    }
    static IEnumerator Wait(float seconds)
    {double until=EditorApplication.timeSinceStartup+seconds;while(EditorApplication.timeSinceStartup<until)yield return null;}
    static void Pointer(Button button,bool click=true)
    {
        var c=button.GetComponentInParent<Canvas>().rootCanvas;var r=(RectTransform)button.transform;
        var data=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,
            position=RectTransformUtility.WorldToScreenPoint(c.renderMode==RenderMode.ScreenSpaceOverlay?null:c.worldCamera,r.TransformPoint(r.rect.center))};
        var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);
        if(hits.Count==0||ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject)!=button.gameObject)
            throw new InvalidOperationException("Pointer blocked for "+button.name+" by "+(hits.Count==0?"no hit":hits[0].gameObject.name));
        if(!click)return;
        ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerClickHandler);
    }
    static void Capture(EditorWindow window,string name)
    {
        typeof(MenuDeviceVerification).GetMethod("CaptureSimulator",BindingFlags.Static|BindingFlags.NonPublic)
            .Invoke(null,new object[]{window,Output+"/"+name+".png"});
    }
    static IEnumerator Verify()
    {
        var real=Object.FindFirstObjectByType<MetaProgressionMenu>();
        var realEconomy=Object.FindFirstObjectByType<RockEconomy>();
        var realPlayer=Get<PlayerSystem>(real,"playerSystem");
        string realSave=PlayerPrefs.GetString("Drill.RockEconomy.v1","");long realBalance=realEconomy.Progression.Balance;
        bool background=Application.runInBackground;Application.runInBackground=true;
        var movement=Object.FindFirstObjectByType<PlayerMovement>();bool moveEnabled=movement.enabled;movement.enabled=false;
        float oldTime=Time.timeScale;Time.timeScale=0;
        real.CloseMenu();
        var windowType=AppDomain.CurrentDomain.GetAssemblies().First(a=>a.GetName().Name=="UnityEditor.DeviceSimulatorModule").GetType("UnityEditor.DeviceSimulation.SimulatorWindow");
        var window=EditorWindow.GetWindow(windowType);var main=windowType.GetProperty("main",Flags).GetValue(window);
        var device=main.GetType().GetProperty("deviceIndex",Flags);int oldDevice=(int)device.GetValue(main);
        var screen=main.GetType().GetProperty("ScreenSimulation",Flags).GetValue(main);
        var orientation=screen.GetType().GetProperty("orientation",Flags);var oldOrientation=orientation.GetValue(screen);
        GameObject fixture=null,holder=null;
        try
        {
            device.SetValue(main,3);window.Focus();yield return Wait(.6f);
            screen=main.GetType().GetProperty("ScreenSimulation",Flags).GetValue(main);orientation=screen.GetType().GetProperty("orientation",Flags);
            orientation.SetValue(screen,ScreenOrientation.Portrait);yield return Wait(.5f);
            fixture=new GameObject("Workshop memory profile");fixture.SetActive(false);
            var economy=fixture.AddComponent<RockEconomy>();var memory=new Memory();economy.Initialize(realEconomy.Catalog,memory,realEconomy.Artifacts);
            var actor=fixture.AddComponent<PlayerSystem>();Set(actor,"upgradeCatalog",realPlayer.UpgradeCatalog);Set(actor,"economy",economy);
            Set(actor,"maxMoves",10);Set(actor,"moveRecoveryTime",.25f);Set(actor,"movementSpeed",10f);Set(economy,"player",actor);
            fixture.SetActive(true);actor.enabled=false;economy.enabled=false;Set(actor,"rockSpawner",null);
            Set(actor,"legacyMoves",0);Set(actor,"legacyDamage",0);Set(actor,"legacyHealth",0);Set(actor,"legacySpeed",0f);
            typeof(PlayerSystem).GetMethod("ApplyPurchasedUpgrades",Flags).Invoke(actor,new object[]{true});
            holder=new GameObject("Workshop fixture holder",typeof(RectTransform));holder.SetActive(false);holder.transform.SetParent(real.transform.parent,false);
            var hr=(RectTransform)holder.transform;hr.anchorMin=Vector2.zero;hr.anchorMax=Vector2.one;hr.offsetMin=hr.offsetMax=Vector2.zero;
            var clone=Object.Instantiate(real.gameObject,holder.transform,false);var menu=clone.GetComponent<MetaProgressionMenu>();var view=clone.GetComponent<WorkshopUpgradePresentation>();
            ((RectTransform)clone.transform).anchoredPosition=Vector2.zero;
            Set(menu,"playerSystem",actor);Set(menu,"economy",economy);Set(menu,"playerMovement",null);Set(menu,"openButton",null);Set(menu,"scanSelection",null);
            Set(view,"player",actor);Set(view,"economy",economy);holder.SetActive(true);
            menu.OpenMenu();Check(!view.PurchaseButton.interactable,"Opening animation prevents purchases");yield return Wait(.5f);
            long balance=economy.Progression.Balance;
            foreach(var selector in view.Selectors)
            {
                Pointer(selector.button);var entry=actor.UpgradeCatalog.Find(selector.stat);
                Check(view.Selected==selector.stat&&view.PriceText==entry.Price(0).ToString(),selector.stat+" pointer selects its own catalog price");
                Check(economy.Progression.Balance==balance,selector.stat+" selection does not buy anything");
            }
            Pointer(view.Selectors.First(x=>x.stat==PlayerUpgradeStat.Moves).button);int moves=actor.MaxMoves;long price=actor.UpgradeCatalog.Find(PlayerUpgradeStat.Moves).Price(0);
            Pointer(view.PurchaseButton);
            Check(actor.MaxMoves==moves+1&&economy.Progression.Balance==balance-price&&economy.Progression.UpgradeLevel(PlayerUpgradeStat.Moves)==1,"Pointer purchase charges once and applies actual extra move");
            Check(view.PriceText==actor.UpgradeCatalog.Find(PlayerUpgradeStat.Moves).Price(1).ToString(),"Purchase displays the next configured price");
            Pointer(view.Selectors.First(x=>x.stat==PlayerUpgradeStat.Recovery).button);float recovery=actor.MoveRecoveryTime;Pointer(view.PurchaseButton);
            Check(actor.MoveRecoveryTime<recovery&&view.CurrentText.Contains("с"),"Recovery purchases reduce the real interval and show seconds");
            Pointer(view.Selectors.First(x=>x.stat==PlayerUpgradeStat.Health).button);Pointer(view.PurchaseButton);
            Check(actor.MaxHealth==2&&!view.PurchaseButton.interactable&&view.CurrentText==view.NextText,"Health cap disables purchases and keeps accurate values");
            var restored=new RockProgression(economy.Catalog,new Memory{Json=memory.Json},economy.Artifacts);
            Check(restored.Balance==economy.Progression.Balance&&restored.UpgradeLevel(PlayerUpgradeStat.Moves)==1&&restored.UpgradeLevel(PlayerUpgradeStat.Health)==1,"Purchased levels and wallet restore from the existing save format");
            int count=clone.GetComponentsInChildren<Transform>(true).Length;
            for(int i=0;i<12;i++){menu.CloseMenu();menu.OpenMenu();}yield return Wait(.5f);
            Check(count==clone.GetComponentsInChildren<Transform>(true).Length,"Repeated opening creates no UI objects");
            Pointer(view.Selectors.First(x=>x.stat==PlayerUpgradeStat.Speed).button);balance=economy.Progression.Balance;price=actor.UpgradeCatalog.Find(PlayerUpgradeStat.Speed).Price(0);Pointer(view.PurchaseButton);
            Check(economy.Progression.Balance==balance-price&&economy.Progression.UpgradeLevel(PlayerUpgradeStat.Speed)==1,"Repeated opening does not duplicate purchase callbacks");
            menu.CloseMenu();balance=economy.Progression.Balance;view.PurchaseButton.onClick.Invoke();
            Check(economy.Progression.Balance==balance,"Closed window rejects direct purchase callbacks");menu.OpenMenu();yield return Wait(.5f);
            var savedData=Get<object>(economy.Progression,"data");savedData.GetType().GetField("balance").SetValue(savedData,0L);
            Pointer(view.Selectors.First(x=>x.stat==PlayerUpgradeStat.Damage).button);
            Check(!view.PurchaseButton.interactable&&Get<TMP_Text>(view,"purchaseLabel").text=="НЕ ХВАТАЕТ МОНЕТ","Insufficient funds are clearly displayed and block purchase");
            view.PurchaseButton.onClick.Invoke();Check(economy.Progression.Balance==0&&economy.Progression.UpgradeLevel(PlayerUpgradeStat.Damage)==0,"Insufficient funds cannot charge or grant an upgrade");
            savedData.GetType().GetField("balance").SetValue(savedData,10000L);view.Refresh(true);
            var layout=clone.GetComponent<MetaUpgradeWindowLayout>();var design=Get<RectTransform>(layout,"design");var stage=Get<RectTransform>(layout,"workstationStage");var host=(RectTransform)clone.transform;
            foreach(int index in new[]{3,0,5,6,10})
            {
                device.SetValue(main,index);window.Focus();yield return Wait(.5f);
                screen=main.GetType().GetProperty("ScreenSimulation",Flags).GetValue(main);orientation=screen.GetType().GetProperty("orientation",Flags);
                foreach(var direction in new[]{ScreenOrientation.Portrait,ScreenOrientation.LandscapeLeft,ScreenOrientation.Portrait})
                {
                    orientation.SetValue(screen,direction);window.Focus();yield return Wait(.5f);
                    string tag="device-"+index+"-"+direction;
                    var safe=MenuViewport.ToLocal(host.rect,Screen.safeArea,clone.GetComponentInParent<Canvas>().rootCanvas.pixelRect.size);var corners=new Vector3[4];design.GetWorldCorners(corners);
                    Check(corners.All(p=>{var q=host.InverseTransformPoint(p);return q.x>=safe.xMin-.1f&&q.x<=safe.xMax+.1f&&q.y>=safe.yMin-.1f&&q.y<=safe.yMax+.1f;}),tag+" fits safe area");
                    Check(Mathf.Abs(design.localScale.x-design.localScale.y)<.0001f&&Mathf.Abs(stage.rect.width/stage.rect.height-941f/742)<.001f,tag+" art scales uniformly");
                    foreach(var text in view.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate();
                    var bad=view.GetComponentsInChildren<TMP_Text>().Where(t=>t.isTextOverflowing||t.isTextTruncated).Select(t=>t.name).ToArray();
                    Check(bad.Length==0,tag+" complete labels fit "+string.Join(",",bad));
                    foreach(var selector in view.Selectors)Pointer(selector.button,false);Pointer(view.PurchaseButton,false);
                    Check(true,tag+" all selectors and purchase receive pointer");
                    Capture(window,tag);
                }
            }
            Check(stage.GetComponentsInChildren<RawImage>().Length==5&&stage.GetComponentsInChildren<RawImage>().All(x=>!x.raycastTarget&&x.material==Graphic.defaultGraphicMaterial),"Five independent RGBA art layers use the shared UI material and do not intercept clicks");
            Check(stage.GetComponentInChildren<Mask>()==null&&stage.GetComponentInChildren<RectMask2D>()==null,"Foreground has no moving/shared clipping masks");
            typeof(PlayerSystem).GetMethod("BeginRun",Flags).Invoke(actor,null);view.PurchaseButton.onClick.Invoke();Check(economy.Progression.Balance==10000&&actor.Phase!=RunPhase.WaitingForStart,"Run phase rejects upgrades");
        }
        finally
        {
            if(holder!=null)Object.DestroyImmediate(holder);if(fixture!=null)Object.DestroyImmediate(fixture);
            device.SetValue(main,oldDevice);screen=main.GetType().GetProperty("ScreenSimulation",Flags).GetValue(main);screen.GetType().GetProperty("orientation",Flags).SetValue(screen,oldOrientation);
            movement.enabled=moveEnabled;Time.timeScale=oldTime;Application.runInBackground=background;
            Check(realSave==PlayerPrefs.GetString("Drill.RockEconomy.v1","")&&realBalance==realEconomy.Progression.Balance,"Real save and wallet remain unchanged");
            real.OpenMenu();
        }
        yield return Wait(.5f);Pointer(Get<Button>(real,"closeButton"));yield return Wait(.4f);
        Check(!real.IsOpen&&!real.BlocksMovement,"Actual workshop close button returns control to hub");
        Pointer(Get<Button>(real,"openButton"));yield return Wait(.4f);
        Check(real.IsOpen&&!real.IsTransitioning,"Actual hub button opens the workshop through pointer");
        Check(realSave==PlayerPrefs.GetString("Drill.RockEconomy.v1","")&&realBalance==realEconomy.Progression.Balance,"Hub open/close leaves the real save unchanged");
        Capture(window,"implemented-current-profile");
    }
}
