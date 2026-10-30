using System;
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
using Object = UnityEngine.Object;

/// <summary>Renders the real menu at multiple sizes without changing the Game View or the saved profile.</summary>
public static class MenuLayoutPreview
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static StringBuilder report;
    private static int checks, failures;
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Fields).GetValue(target);
    private static void Check(bool valid, string label)
    { checks++; if (!valid) failures++; report.AppendLine((valid ? "PASS " : "FAIL ") + label); }

    public static string VerifyMonitorAndCapture()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode in the prepared hub.");
        checks = failures = 0; report = new StringBuilder();
        foreach (var size in new[] { new Vector2Int(320,568), new Vector2Int(540,960), new Vector2Int(768,1024),
            new Vector2Int(1024,768), new Vector2Int(1280,720), new Vector2Int(2560,1080), new Vector2Int(640,360) })
            Capture("monitor-" + size.x + "x" + size.y, size.x, size.y, null, "hub");
        Capture("monitor-notch-portrait",390,844,new Rect(0,34,390,763),"hub");
        Capture("monitor-notch-landscape",844,390,new Rect(44,21,756,369),"hub");
        string result = report.AppendLine("RESULT: " + (checks - failures) + "/" + checks + " passed").ToString();
        Directory.CreateDirectory("Tests/HubMonitor"); File.WriteAllText("Tests/HubMonitor/Layout-results.txt", result);
        return result;
    }

    public static string VerifySceneLayoutAndCapture()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode in the prepared hub.");
        checks = failures = 0; report = new StringBuilder();
        foreach (var size in new[] { new Vector2Int(1080,1920), new Vector2Int(320,568), new Vector2Int(540,960),
            new Vector2Int(1080,2400), new Vector2Int(768,1024), new Vector2Int(1024,768),
            new Vector2Int(1280,720), new Vector2Int(2560,1080), new Vector2Int(640,360) })
            Capture("authored-" + size.x + "x" + size.y, size.x, size.y, null, "hub");
        Capture("authored-notch-portrait",390,844,new Rect(0,34,390,763),"hub");
        Capture("authored-notch-landscape",844,390,new Rect(44,21,756,369),"hub");
        string result = report.AppendLine("RESULT: " + (checks - failures) + "/" + checks + " passed").ToString();
        Directory.CreateDirectory("Tests/HubAuthoredLayout"); File.WriteAllText("Tests/HubAuthoredLayout/Layout-results.txt", result);
        return result;
    }

    public static string VerifyAndCapture()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode and wait for the hub first.");
        var view = Object.FindFirstObjectByType<HubView>();
        if (view == null) throw new InvalidOperationException("The player must still be in the hub.");
        checks = failures = 0; report = new StringBuilder();
        long balance = Object.FindFirstObjectByType<RockEconomy>().Progression.Balance;
        foreach (var size in new[] { new Vector2Int(320,568), new Vector2Int(360,800), new Vector2Int(390,844),
            new Vector2Int(540,960), new Vector2Int(1080,1920), new Vector2Int(768,1024), new Vector2Int(1024,768),
            new Vector2Int(1280,720), new Vector2Int(1920,1080), new Vector2Int(2560,1080), new Vector2Int(640,360) })
            Capture("hub-" + size.x + "x" + size.y, size.x, size.y, null, "hub");
        Capture("hub-notch-portrait",390,844,new Rect(0,34,390,763),"hub");
        Capture("hub-notch-landscape",844,390,new Rect(44,21,756,369),"hub");

        var wallet=Field<TMP_Text>(view,"wallet"); var depth=Field<TMP_Text>(view,"lastDepth");
        var earned=Field<TMP_Text>(view,"lastCoins");
        string oldWallet=wallet.text,oldDepth=depth.text,oldEarned=earned.text;
        try
        {
            wallet.text="999999999"; depth.text="ГЛУБИНА\n9999999 М"; earned.text="ЗАРАБОТАНО\n+99999999";
            Capture("hub-large-values",540,960,null,"hub");
        }
        finally { wallet.text=oldWallet;depth.text=oldDepth;earned.text=oldEarned; }

        var shop=Object.FindFirstObjectByType<RockShopView>();
        shop.Open();
        Check(shop.IsOpen,"The existing shop still opens from the hub");
        Capture("shop-portrait",540,960,null,"shop");Capture("shop-landscape",1280,720,null,"shop");
        shop.SelectTab(false);Capture("artifacts-portrait",390,844,null,"shop");shop.SelectTab(true);shop.Close();
        var menu=Object.FindFirstObjectByType<MetaProgressionMenu>();
        menu.OpenMenu();Field<Tween>(menu,"slideTween")?.Complete(true);
        Check(menu.IsOpen&&menu.BlocksMovement,"The workshop opens and retains its input guard");
        Capture("workshop-portrait",540,960,null,"workshop");Capture("workshop-landscape",1280,720,null,"workshop");
        menu.CloseMenu();Field<Tween>(menu,"slideTween")?.Complete(true);
        Check(balance==Object.FindFirstObjectByType<RockEconomy>().Progression.Balance,"Previewing sizes does not spend or award currency");
        Check(Object.FindFirstObjectByType<PlayerSystem>().CanUpgrade&&!shop.IsOpen&&!menu.IsOpen,"Preview returns to the prepared hub");
        string result=report.AppendLine("RESULT: "+(checks-failures)+"/"+checks+" passed").ToString();
        Directory.CreateDirectory("Tests/MenuLayout");File.WriteAllText("Tests/MenuLayout/Layout-results.txt",result);
        return result;
    }

    private static void Capture(string name,int width,int height,Rect? safePixels,string window)
    {
        var camera=Camera.main;var ui=Object.FindFirstObjectByType<UIPlayer>();var canvas=ui.GetComponent<Canvas>();
        var mode=canvas.renderMode;var previousCamera=canvas.worldCamera;float plane=canvas.planeDistance,aspect=camera.aspect;
        var target=camera.targetTexture;var active=RenderTexture.active;
        var rt=new RenderTexture(width,height,24);rt.Create();
        try
        {
            camera.targetTexture=rt;camera.aspect=(float)width/height;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            typeof(CanvasScaler).GetMethod("Handle",Fields).Invoke(ui.GetComponent<CanvasScaler>(),null);
            Canvas.ForceUpdateCanvases();
            var view=Object.FindFirstObjectByType<HubView>();
            var host=(RectTransform)view.transform;
            Rect safe=MenuViewport.ToLocal(host.rect,safePixels??new Rect(0,0,width,height),new Vector2(width,height));
            view.LayoutWithin(safe);
            var shop=Object.FindFirstObjectByType<ShopWindowLayout>(FindObjectsInactive.Include);shop.Refresh();
            var workshop=Object.FindFirstObjectByType<MetaUpgradeWindowLayout>(FindObjectsInactive.Include);workshop.Refresh();
            Canvas.ForceUpdateCanvases();
            RectTransform design=window=="hub"?Field<RectTransform>(view,"design"):
                window=="shop"?Field<RectTransform>(shop,"design"):Field<RectTransform>(workshop,"design");
            foreach(var text in design.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate();
            Check(Contains(safe,Bounds(host,design)),name+" content stays inside the safe area");
            Check(Mathf.Abs(design.localScale.x-design.localScale.y)<.0001f,name+" uses uniform scaling");
            Check(design.GetComponentsInChildren<TMP_Text>().All(t=>!t.isTextOverflowing),name+" labels fit");
            if(window=="hub" && view.GetComponent<HubSceneLayout>()?.IsConfigured == true)
                HubSceneLayoutPreview.Validate(view,host,safe,name,Check);
            else if(window=="hub")
            {
                var shade=Field<RectTransform>(view,"shade");
                Check(shade.anchorMin.x==0&&shade.anchorMax.x==1&&shade.GetComponent<Image>().color.a==1,name+" completely covers the underlying stone grid");
                var slots=Field<HubView.Slot[]>(view,"slots");
                Check(slots.All(s=>Mathf.Abs(s.rect.rect.width-s.rect.rect.height)<.01f&&s.icon.preserveAspect),name+" all eight slots and icons retain square proportions");
                Check(Clears(host,Field<RectTransform>(view,"baseTitle"),slots[0].rect)&&
                    Clears(host,Field<RectTransform>(view,"optionalTitle"),slots[4].rect)&&
                    Disjoint(Bounds(host,Field<RectTransform>(view,"statsRect")),Bounds(host,slots[4].rect)),name+" section labels clear the rock slots and statistics");
                Check(Disjoint(Bounds(host,Field<RectTransform>(view,"header")),Bounds(host,Field<RectTransform>(view,"walletRect")))&&
                    Disjoint(Bounds(host,Field<RectTransform>(view,"shopRect")),Bounds(host,Field<RectTransform>(view,"upgradeRect")))&&
                    Disjoint(Bounds(host,Field<RectTransform>(view,"statsRect")),Bounds(host,Field<RectTransform>(view,"startRect"))),name+" key controls do not overlap");
                Rect portrait=Bounds(host,Field<RectTransform>(view,"pilotRect"));
                Rect badge=Bounds(host,Field<RectTransform>(view,"badge"));
                Check(Contains(safe,portrait)&&Contains(safe,badge)&&portrait.yMin>=Bounds(host,shade).yMax-.1f,name+" pilot and badge clear the menu and screen insets");
                var monitor=Field<Image>(view,"monitorFrame");
                if (monitor != null)
                {
                    Rect frame=Bounds(host,monitor.rectTransform);
                    Check(monitor.type==Image.Type.Sliced&&monitor.fillCenter&&monitor.sprite.border.x>0&&
                        monitor.sprite.border.y>0,name+" monitor preserves sliced corners and fills the screen");
                    Check(Contains(safe,frame)&&Contains(frame,Bounds(host,design)),name+" monitor and its content fit the safe area");
                    Check(Contains(MenuViewport.Inset(frame,36),Bounds(host,design)),name+" controls stay inside the monitor bezel");
                    var top=monitor.transform.Find("Contoured top") as RectTransform;
                    Check(top!=null&&Contains(safe,Bounds(host,top))&&top.GetComponent<Image>().type==Image.Type.Sliced,
                        name+" contoured upper shoulders retain their shape inside the safe area");
                }
            }
            Object.FindFirstObjectByType<BackgroundScroll>()?.RefreshBackground();
            RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=rt});
            RenderTexture.active=rt;var pixels=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();
                Directory.CreateDirectory("Tests/MenuLayout/Previews");
                File.WriteAllBytes("Tests/MenuLayout/Previews/"+name+".png",pixels.EncodeToPNG());
            }
            finally {Object.DestroyImmediate(pixels);}
        }
        finally
        {
            camera.targetTexture=target;camera.aspect=aspect;canvas.renderMode=mode;canvas.worldCamera=previousCamera;canvas.planeDistance=plane;
            RenderTexture.active=active;rt.Release();Object.DestroyImmediate(rt);
            typeof(CanvasScaler).GetMethod("Handle",Fields).Invoke(ui.GetComponent<CanvasScaler>(),null);Canvas.ForceUpdateCanvases();
            Object.FindFirstObjectByType<HubView>()?.Layout();
            Object.FindFirstObjectByType<BackgroundScroll>()?.RefreshBackground();
        }
    }
    private static Rect Bounds(RectTransform host,RectTransform item)
    {
        var corners=new Vector3[4];item.GetWorldCorners(corners);
        Vector2 a=host.InverseTransformPoint(corners[0]),b=host.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(a.x,a.y,b.x,b.y);
    }
    private static bool Contains(Rect outer,Rect inner)=>inner.xMin>=outer.xMin-.1f&&inner.xMax<=outer.xMax+.1f&&inner.yMin>=outer.yMin-.1f&&inner.yMax<=outer.yMax+.1f;
    private static bool Clears(RectTransform host,RectTransform label,RectTransform item)
        => label==null||Disjoint(Bounds(host,label),Bounds(host,item));
    private static bool Disjoint(Rect a,Rect b)=>a.xMax<=b.xMin+.1f||b.xMax<=a.xMin+.1f||a.yMax<=b.yMin+.1f||b.yMax<=a.yMin+.1f;
}
