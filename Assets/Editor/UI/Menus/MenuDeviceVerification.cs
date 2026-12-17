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

// Runs on real Editor frames, including CanvasScaler's pre-render pass.
public static class MenuDeviceVerification
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private const string Output="Docs/Previews/MenuDevices";
    private static IEnumerator run;
    private static readonly Stack<IEnumerator> stack=new();
    private static readonly List<string> log=new();
    private static T Get<T>(Object o,string key)where T:Object=>new SerializedObject(o).FindProperty(key).objectReferenceValue as T;
    private static void Check(bool pass,string text)=>log.Add((pass?"PASS ":"FAIL ")+text);
    public static string Start()
    {
        if(!Application.isPlaying||run!=null)throw new InvalidOperationException("Enter Play Mode; no verification may already be running.");
        Directory.CreateDirectory(Output);log.Clear();run=Verify();stack.Push(run);EditorApplication.update+=Tick;return "Verification started";
    }
    private static void Tick()
    {
        try
        {
            while(stack.Count>0)
            {
                var current=stack.Peek();
                if(!current.MoveNext()){stack.Pop();continue;}
                if(current.Current is IEnumerator child){stack.Push(child);continue;}
                return;
            }
        }
        catch(Exception e){log.Add("FAIL "+e);while(stack.Count>0)(stack.Pop() as IDisposable)?.Dispose();}
        run=null;EditorApplication.update-=Tick;
        log.Add("RESULT: "+log.Count(l=>l.StartsWith("PASS"))+" passed, "+log.Count(l=>l.StartsWith("FAIL"))+" failed");
        File.WriteAllLines(Output+"/verification.txt",log);Debug.Log(log.Last());
    }
    private static IEnumerator Wait(float seconds)
    {double end=EditorApplication.timeSinceStartup+seconds;while(EditorApplication.timeSinceStartup<end)yield return null;}
    private static GameObject PointerTarget(Button button)
    {
        var root=button.GetComponentInParent<Canvas>().rootCanvas;
        var rect=(RectTransform)button.transform;
        var data=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,
            position=RectTransformUtility.WorldToScreenPoint(root.renderMode==RenderMode.ScreenSpaceOverlay?null:root.worldCamera,rect.TransformPoint(rect.rect.center))};
        var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);
        if(hits.Count==0||ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject)!=button.gameObject)
            throw new InvalidOperationException("Pointer blocked for "+button.name+" by "+(hits.Count==0?"no hit":hits[0].gameObject.name));
        return hits[0].gameObject;
    }
    private static void PointerClick(Button button)
    {
        PointerTarget(button);
        var data=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
        ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(button.gameObject,data,ExecuteEvents.pointerClickHandler);
    }
    private static void CaptureSimulator(EditorWindow window,string path)
    {
        // ScreenCapture reads the Game View when both views are open. Read the
        // Simulator's own render buffer, including its native device resolution.
        var rt=(RenderTexture)window.GetType().BaseType.GetField("m_TargetTexture",Flags).GetValue(window);
        var previous=RenderTexture.active;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        try
        {
            RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
            if(SystemInfo.graphicsUVStartsAtTop)
            {
                var pixels=tex.GetPixels32();var row=new Color32[rt.width];
                for(int y=0;y<rt.height/2;y++)
                {
                    int opposite=rt.height-1-y;
                    Array.Copy(pixels,y*rt.width,row,0,rt.width);
                    Array.Copy(pixels,opposite*rt.width,pixels,y*rt.width,rt.width);
                    Array.Copy(row,0,pixels,opposite*rt.width,rt.width);
                }
                tex.SetPixels32(pixels);tex.Apply();
            }
            File.WriteAllBytes(path,tex.EncodeToPNG());
        }
        finally{RenderTexture.active=previous;Object.DestroyImmediate(tex);}
    }
    private static IEnumerator Verify()
    {
        var player=Object.FindFirstObjectByType<PlayerSystem>();
        if(!player.CanUpgrade)throw new InvalidOperationException("Start verification in the hub.");
        var movement=Object.FindFirstObjectByType<PlayerMovement>();bool movementEnabled=movement.enabled;
        float timeScale=Time.timeScale;movement.enabled=false;Time.timeScale=0;
        var economy=Object.FindFirstObjectByType<RockEconomy>();long balance=economy.Progression.Balance;
        var shop=Object.FindFirstObjectByType<RockShopView>();
        var selector=Object.FindFirstObjectByType<HubRockSelector>(FindObjectsInactive.Include);
        shop.Close();selector.Close();
        var windowType=AppDomain.CurrentDomain.GetAssemblies().First(a=>a.GetName().Name=="UnityEditor.DeviceSimulatorModule").GetType("UnityEditor.DeviceSimulation.SimulatorWindow");
        var window=EditorWindow.GetWindow(windowType);var main=windowType.GetProperty("main",Flags).GetValue(window);
        var device=main.GetType().GetProperty("deviceIndex",Flags);int previousDevice=(int)device.GetValue(main);
        var screen=main.GetType().GetProperty("ScreenSimulation",Flags).GetValue(main);
        var orientation=screen.GetType().GetProperty("orientation",Flags);var previousOrientation=orientation.GetValue(screen);
        try
        {
            window.Focus();yield return Wait(.6f);
            // Use an in-memory profile so pointer tests cannot change the real save.
            var fixture=new GameObject("Pointer test economy");fixture.SetActive(false);
            var testEconomy=fixture.AddComponent<RockEconomy>();testEconomy.Initialize(economy.Catalog,new Memory(),economy.Artifacts);
            var clone=Object.Instantiate(selector.gameObject,selector.transform.parent,false);
            var test=clone.GetComponent<HubRockSelector>();var so=new SerializedObject(test);
            // Re-running verification can clone a selector which already has its
            // runtime cards. Its nonserialized options list is new, so remove
            // those copied cards before Awake populates the fixture's own list.
            var template=Get<ScanRockOption>(test,"cardTemplate");
            foreach(var copied in clone.GetComponentsInChildren<ScanRockOption>(true))
                if(copied!=template)Object.DestroyImmediate(copied.gameObject);
            so.FindProperty("economy").objectReferenceValue=testEconomy;
            foreach(string name in new[]{"hubView","hub","shop","workshop"})so.FindProperty(name).objectReferenceValue=null;
            so.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                test.Open(1);yield return Wait(.4f);PointerClick(Get<Button>(test,"unlock"));
                Check(testEconomy.Progression.UnlockedScanSlots==2&&testEconomy.Progression.Balance==4750,"Pointer unlock spends exactly 250");
                Check(test.Options.Count==1&&test.Options[0].Type.TypeId==7,"Only the researched rock is instantiated; locked research has no card");
                Check(test.Options[0].Description==economy.Catalog.Find(7).EffectDescription,"Card explains the rock effect from the catalog");
                yield return Wait(.3f);PointerClick(test.Options.First(o=>o.Type.TypeId==7).Button);
                Check(!test.IsOpen&&testEconomy.Progression.GetScanSlot(1)==7,"Pointer selects rock and closes popup");
                test.Open(1);yield return Wait(.3f);PointerClick(Get<Button>(test,"clear"));
                Check(!test.IsOpen&&testEconomy.Progression.GetScanSlot(1)==0,"Pointer clears the slot");
                test.Open(0);testEconomy.Progression.TryResearch(21);yield return Wait(.3f);
                Check(test.Options.Count==2&&test.Options.Any(o=>o.Type.TypeId==21),"New research appears while the selector is open");
                Check(test.Options.All(o=>o.Description==o.Type.EffectDescription),"All owned cards show their own effect");
                foreach(var text in test.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate();
                Check(!test.GetComponentsInChildren<TMP_Text>().Any(t=>t.isTextOverflowing),"Fixture descriptions fit the portrait cards");
            }
            finally{Object.DestroyImmediate(clone);Object.DestroyImmediate(fixture);}
            var layout=shop.GetComponentInChildren<ShopWindowLayout>(true);var design=Get<RectTransform>(layout,"design");
            var stage=Get<RectTransform>(layout,"workstationStage");var host=(RectTransform)layout.transform;
            var pose=stage.anchoredPosition;var dimensions=stage.sizeDelta;
            foreach(int index in new[]{3,0,5,6,10})
            {
                device.SetValue(main,index);window.Focus();yield return Wait(.5f);
                screen=main.GetType().GetProperty("ScreenSimulation",Flags).GetValue(main);
                orientation=screen.GetType().GetProperty("orientation",Flags);
                foreach(var direction in new[]{ScreenOrientation.Portrait,ScreenOrientation.LandscapeLeft,ScreenOrientation.Portrait})
                {
                    orientation.SetValue(screen,direction);window.Focus();shop.Open();shop.SelectTab(true);
                    yield return Wait(.5f);
                    var safe=MenuViewport.SafeRect(host);var corners=new Vector3[4];design.GetWorldCorners(corners);
                    string tag="device-"+index+"-"+direction;
                    Check(corners.All(p=>{var q=host.InverseTransformPoint(p);return safe.Contains(new Vector2(Mathf.Clamp(q.x,safe.xMin+.001f,safe.xMax-.001f),Mathf.Clamp(q.y,safe.yMin+.001f,safe.yMax-.001f)))&&q.x>=safe.xMin-.1f&&q.x<=safe.xMax+.1f&&q.y>=safe.yMin-.1f&&q.y<=safe.yMax+.1f;}),tag+" design fits safe area "+safe+" viewport="+design.GetComponentInParent<Canvas>().rootCanvas.pixelRect);
                    Check(Mathf.Abs(design.localScale.x-design.localScale.y)<.0001f,tag+" uniform scale");
                    if(direction==ScreenOrientation.Portrait)Check(Vector2.Distance(stage.anchoredPosition,pose)<.01f&&Vector2.Distance(stage.sizeDelta,dimensions)<.01f,tag+" authored stage survives orientation round trip");
                    foreach(var text in layout.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate();
                    Check(!layout.GetComponentsInChildren<TMP_Text>().Any(t=>t.isTextOverflowing),tag+" labels fit");
                    CaptureSimulator(window,Output+"/"+tag+".png");
                    selector.Open(0);yield return Wait(.3f);
                    var option=selector.Options.FirstOrDefault(o=>o.gameObject.activeInHierarchy);
                    if(option!=null){PointerTarget(option.Button);Check(true,tag+" real selector card receives pointer");}
                    Check(selector.Options.Where(o=>o.gameObject.activeInHierarchy).All(o=>economy.Progression.IsOwned(o.Type)&&!o.Type.RequiredInPool),tag+" selector displays only researched optional rocks");
                    Check(selector.Options.Where(o=>o.gameObject.activeInHierarchy).All(o=>!string.IsNullOrWhiteSpace(o.Description)&&o.Description==o.Type.EffectDescription),tag+" every card shows its effect");
                    foreach(var text in selector.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate();
                    Check(!selector.GetComponentsInChildren<TMP_Text>().Any(t=>t.isTextOverflowing),tag+" selector descriptions fit");
                    Check(selector.Options.Where(o=>o.gameObject.activeInHierarchy).All(o=>
                    {
                        var text=Get<TMP_Text>(o,"effectDescription");
                        return text.textWrappingMode==TextWrappingModes.Normal&&!text.isTextTruncated&&
                            text.textInfo.characterInfo.Take(text.textInfo.characterCount).Where(c=>c.isVisible)
                                .All(c=>c.bottomLeft.x>=text.rectTransform.rect.xMin-1&&c.topRight.x<=text.rectTransform.rect.xMax+1);
                    }),tag+" complete effect text wraps inside its own card");
                    CaptureSimulator(window,Output+"/selector-"+tag+".png");
                    PointerClick(Get<Button>(selector,"close"));Check(!selector.IsOpen,tag+" real popup closes through pointer");
                    shop.Open();
                }
            }
            Check(balance==economy.Progression.Balance,"Real wallet unchanged");
        }
        finally
        {
            device.SetValue(main,previousDevice);
            screen=main.GetType().GetProperty("ScreenSimulation",Flags).GetValue(main);
            screen.GetType().GetProperty("orientation",Flags).SetValue(screen,previousOrientation);
            Time.timeScale=timeScale;movement.enabled=movementEnabled;selector.Close();shop.Open();
        }
    }
    private sealed class Memory:IRockEconomyStorage
    {
        private string json="{\"balance\":5000,\"scanSlotsVersion\":1,\"unlockedScanSlots\":1,\"scanSlots\":[0,0,0,0],\"rocks\":[{\"id\":7,\"owned\":true}]}";
        public string Load()=>json;public void Save(string value)=>json=value;
    }
}
