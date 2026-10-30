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

public static class ResponsiveMenuVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    const string Folder="Docs/Previews/ResponsiveFix";
    static readonly Stack<IEnumerator> stack=new();
    static readonly List<string> log=new();
    static bool running;
    static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,F).GetValue(o);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
    static void Check(bool ok,string text)=>log.Add((ok?"PASS ":"FAIL ")+text);
    public static string Start()
    {
        if(!Application.isPlaying||running)throw new InvalidOperationException("Play Mode in hub required.");
        Directory.CreateDirectory(Folder);log.Clear();running=true;stack.Push(Verify());EditorApplication.update+=Tick;
        return "Responsive menu and camera verification started";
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
        File.WriteAllLines(Folder+"/verification.txt",log);Debug.Log(log.Last());
    }
    static IEnumerator Wait(float seconds){double end=EditorApplication.timeSinceStartup+seconds;while(EditorApplication.timeSinceStartup<end)yield return null;}
    static void Capture(EditorWindow window,string name)=>typeof(MenuDeviceVerification).GetMethod("CaptureSimulator",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{window,Folder+"/"+name+".png"});
    static bool Fits(RectTransform rect,RectTransform host,Rect bounds)
    {
        var corners=new Vector3[4];rect.GetWorldCorners(corners);
        return corners.All(c=>{var p=host.InverseTransformPoint(c);return p.x>=bounds.xMin-.5f&&p.x<=bounds.xMax+.5f&&p.y>=bounds.yMin-.5f&&p.y<=bounds.yMax+.5f;});
    }
    static bool TextFits(TMP_Text t)
    {
        t.ForceMeshUpdate(true);
        return !t.isTextTruncated&&!t.isTextOverflowing&&t.textInfo.characterInfo.Take(t.textInfo.characterCount).Where(c=>c.isVisible)
            .All(c=>c.bottomLeft.x>=t.rectTransform.rect.xMin-1&&c.topRight.x<=t.rectTransform.rect.xMax+1&&c.bottomLeft.y>=t.rectTransform.rect.yMin-1&&c.topRight.y<=t.rectTransform.rect.yMax+1);
    }
    static void Pointer(Button b,string tag)
    {
        var root=b.GetComponentInParent<Canvas>().rootCanvas;var r=(RectTransform)b.transform;
        var data=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(root.renderMode==RenderMode.ScreenSpaceOverlay?null:root.worldCamera,r.TransformPoint(r.rect.center))};
        var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);
        Check(hits.Count>0&&ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject)==b.gameObject,tag+" pointer "+b.name);
    }
    static IEnumerator Verify()
    {
        var shop=Object.FindFirstObjectByType<RockShopView>();
        var menu=Object.FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);
        var hub=Object.FindFirstObjectByType<HubView>();
        var economy=Object.FindFirstObjectByType<RockEconomy>();
        var movement=Object.FindFirstObjectByType<PlayerMovement>();
        string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");long balance=economy.Progression.Balance;
        bool background=Application.runInBackground,enabled=movement.enabled;float time=Time.timeScale;
        Application.runInBackground=true;movement.enabled=false;Time.timeScale=0;
        var type=AppDomain.CurrentDomain.GetAssemblies().First(a=>a.GetName().Name=="UnityEditor.DeviceSimulatorModule").GetType("UnityEditor.DeviceSimulation.SimulatorWindow");
        var window=EditorWindow.GetWindow(type);var main=type.GetProperty("main",F).GetValue(window);
        var device=main.GetType().GetProperty("deviceIndex",F);int oldDevice=(int)device.GetValue(main);
        var screen=main.GetType().GetProperty("ScreenSimulation",F).GetValue(main);var oldOrientation=screen.GetType().GetProperty("orientation",F).GetValue(screen);
        try
        {
            VerifyCamera();
            foreach(int index in new[]{3,0,5,6,10})
            {
                device.SetValue(main,index);window.Focus();yield return Wait(.3f);
                screen=main.GetType().GetProperty("ScreenSimulation",F).GetValue(main);
                foreach(var direction in new[]{ScreenOrientation.Portrait,ScreenOrientation.LandscapeLeft})
                {
                    screen.GetType().GetProperty("orientation",F).SetValue(screen,direction);window.Focus();yield return Wait(.3f);
                    string tag=index+"-"+direction+"-"+Screen.width+"x"+Screen.height;
                    shop.Open();shop.SelectTab(false);yield return Wait(.3f);
                    var layout=Get<ShopWindowLayout>(shop,"layout");var host=(RectTransform)layout.transform;
                    var design=Get<RectTransform>(layout,"design");var stage=Get<RectTransform>(layout,"workstationStage");
                    var safe=MenuViewport.ToLocal(host.rect,Screen.safeArea,layout.GetComponentInParent<Canvas>().rootCanvas.pixelRect.size);
                    Check(Fits(design,host,safe),tag+" shop fits safe area");
                    Check(Mathf.Abs(design.localScale.x-design.localScale.y)<.001f,tag+" shop uniform scale");
                    var desk=stage.Find("Workstation Art/Complete Desk") as RectTransform;
                    Check(desk!=null&&Fits(desk,stage,stage.rect),tag+" complete table fits stage");
                    Check(Get<RawImage>(layout,"cabinBackground").material.shader.name=="Drill/UI/CabinBackground",tag+" room uses nonstretch ceiling extension");
                    if(direction==ScreenOrientation.Portrait)
                    {
                        var bottom=design.InverseTransformPoint(stage.TransformPoint(stage.rect.min));
                        Check(Mathf.Abs(bottom.y-design.rect.yMin)<.1f,tag+" stage anchored to bottom");
                    }
                    var bad=new List<string>();
                    foreach(bool rocks in new[]{false,true})
                    {
                        shop.SelectTab(rocks);
                        foreach(var card in shop.Cards.Where(c=>c.IsRock==rocks))
                        {
                            shop.SelectCard(card);
                            foreach(var t in new[]{Get<TMP_Text>(card,"itemName"),Get<TMP_Text>(shop,"selectedName"),Get<TMP_Text>(shop,"description")})
                                if(!TextFits(t))bad.Add(card.name+"/"+t.name+"="+t.text);
                        }
                    }
                    Check(bad.Count==0,tag+" all rock/artifact names and descriptions fit "+string.Join("; ",bad));
                    shop.SelectTab(false);shop.SelectCard(shop.Cards.First(c=>!c.IsRock&&c.Artifact.ItemNumber==2));
                    yield return Wait(.15f);Capture(window,"shop-"+tag);Pointer(Get<Button>(shop,"closeButton"),tag);
                    shop.Close();menu.OpenMenu();yield return Wait(.45f);
                    var ml=menu.GetComponent<MetaUpgradeWindowLayout>();var md=Get<RectTransform>(ml,"design");
                    var mh=(RectTransform)ml.transform;var ms=MenuViewport.ToLocal(mh.rect,Screen.safeArea,ml.GetComponentInParent<Canvas>().rootCanvas.pixelRect.size);
                    Check(Fits(md,mh,ms),tag+" workshop fits safe area");
                    Check(Get<RawImage>(ml,"room").material.shader.name=="Drill/UI/CabinBackground",tag+" workshop ceiling keeps texel scale");
                    var wb=menu.GetComponent<WorkshopUpgradePresentation>();
                    var badWorkshop=new List<string>();
                    foreach(var selector in wb.Selectors)
                    {
                        selector.button.onClick.Invoke();
                        foreach(var t in wb.GetComponentsInChildren<TMP_Text>().Where(t=>t.gameObject.activeInHierarchy))if(!TextFits(t))badWorkshop.Add(t.name);
                    }
                    Check(badWorkshop.Count==0,tag+" workshop labels fit "+string.Join(",",badWorkshop));
                    Capture(window,"workshop-"+tag);menu.CloseMenu();yield return Wait(.45f);
                    hub.Layout();var hl=hub.GetComponent<HubSceneLayout>();var hp=Get<RectTransform>(hub,"shade");
                    var hs=MenuViewport.SafeRect((RectTransform)hub.transform);
                    var corners=new Vector3[4];hp.GetWorldCorners(corners);var hr=(RectTransform)hub.transform;
                    float left=hr.InverseTransformPoint(corners[0]).x,right=hr.InverseTransformPoint(corners[2]).x;
                    Check(left<=hs.xMin+.5f&&right>=hs.xMax-.5f,tag+" hub console fills width without black side strips");
                    var bezel=hp.Find("Monitor bezel").GetComponent<Image>();
                    Check(bezel.gameObject.activeSelf&&bezel.sprite.name=="All_111"&&hp.Find("Monitor bezel (1)").gameObject.activeSelf&&!hp.Find("Responsive console surround").gameObject.activeSelf,tag+" authored cyan hub style preserved");
                    Capture(window,"hub-"+tag);Pointer(Get<Button>(shop,"openButton"),tag);
                }
            }
            Check(save==PlayerPrefs.GetString("Drill.RockEconomy.v1","")&&balance==economy.Progression.Balance,"Real wallet/save unchanged");
        }
        finally
        {
            shop.Close();menu.CloseMenu();device.SetValue(main,oldDevice);
            screen=main.GetType().GetProperty("ScreenSimulation",F).GetValue(main);screen.GetType().GetProperty("orientation",F).SetValue(screen,oldOrientation);
            movement.enabled=enabled;Time.timeScale=time;Application.runInBackground=background;
        }
    }
    static void VerifyCamera()
    {
        var target=new GameObject("Camera verification target");var root=new GameObject("Camera verification");root.SetActive(false);
        var view=root.AddComponent<Camera>();view.enabled=false;view.orthographic=true;view.orthographicSize=17.77f;view.aspect=.5f;
        var follow=root.AddComponent<CameraFollow>();Set(follow,"target",target.transform);Set(follow,"offset",Vector2.zero);
        Set(follow,"snapToScreenPixels",false);root.transform.position=new Vector3(0,0,-10);root.SetActive(true);follow.enabled=false;
        var advance=(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),follow,typeof(CameraFollow).GetMethod("Follow",F));
        try
        {
            target.transform.position=new Vector3(1,-1);advance(1/60f);
            Check(root.transform.position==new Vector3(0,0,-10),"Camera stationary inside dead zone");
            target.transform.position=new Vector3(6,-9);advance(1/60f);Check(root.transform.position.x>0&&root.transform.position.y<0,"Camera follows outside zone");
            float y=root.transform.position.y;target.transform.position+=Vector3.up;advance(1/60f);
            Check(root.transform.position.y==y,"Upward reversal immediately stops vertical follow");
            Set(follow,"followDownOnly",false);advance(1/60f);Check(root.transform.position.y!=y,"Two-way inspector option remains available");
            foreach(int fps in new[]{30,60,120})
            {
                root.transform.position=new Vector3(0,0,-10);target.transform.position=Vector3.zero;
                for(int frame=0;frame<fps*3;frame++){target.transform.position+=new Vector3(.3f,-60f/fps);advance(1f/fps);}
                Check(Mathf.Abs(target.transform.position.x-root.transform.position.x)<=view.orthographicSize*view.aspect*.7f+.01f&&Mathf.Abs(target.transform.position.y-root.transform.position.y)<=view.orthographicSize*.65f+.01f,"High-speed hard limits at "+fps+" FPS");
                for(int frame=0;frame<fps*3;frame++)advance(1f/fps);
                Vector3 settled=root.transform.position;for(int frame=0;frame<fps;frame++)advance(1f/fps);
                Check(root.transform.position==settled,"No camera tail drift at "+fps+" FPS");
            }
            Vector3 before=root.transform.position;target.transform.position+=Vector3.down*20;advance(0);
            Check(root.transform.position==before,"Pause freezes follow");
            Set(follow,"snapToScreenPixels",true);advance(1/60f);
            float pixel=view.orthographicSize*2/Mathf.Max(1,view.pixelHeight);
            Check(Mathf.Abs(root.transform.position.x/pixel-Mathf.Round(root.transform.position.x/pixel))<.001f,"Camera aligns to rendered pixel grid");
        }
        finally{Object.DestroyImmediate(root);Object.DestroyImmediate(target);}
    }
}

