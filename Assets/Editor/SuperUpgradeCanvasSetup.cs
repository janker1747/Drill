using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

/// <summary>One-time editor setup. The resulting UI and all its children live in the scene.</summary>
public static class SuperUpgradeCanvasSetup
{
    static TMP_FontAsset font;
    static Sprite frame;
    static readonly Color32 Pale=new Color32(215,239,247,255),Cyan=new Color32(62,221,244,255),Gold=new Color32(255,193,54,255),Ink=new Color32(3,11,22,255);
    [MenuItem("Tools/Drill/Build Super Upgrade Canvas")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var menu=Object.FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);
        if(menu==null)throw new InvalidOperationException("Workshop menu was not found.");
        var canvas=menu.GetComponentInParent<Canvas>();if(canvas==null)throw new InvalidOperationException("Workshop Canvas was not found.");
        if(canvas.transform.Find("Super upgrades overlay")!=null||menu.transform.Find("Super upgrades button")!=null)
            throw new InvalidOperationException("Super upgrade Canvas already exists; edit the scene objects directly.");
        font=DrillUiFont.Load();frame=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Workstation/Layers-v2/Monitor-Frame.png");
        if(frame==null)throw new InvalidOperationException("Workshop monitor frame was not found.");
        SuperUpgradeArt.Generate();
        SuperModuleArt.Generate();
        var controller=menu.GetComponent<SuperUpgradeMenu>()??menu.gameObject.AddComponent<SuperUpgradeMenu>();
        var data=new SerializedObject(controller);
        var open=Button("Super upgrades button",menu.transform,"СУПЕР УЛУЧШЕНИЯ",new Vector2(.05f,.015f),new Vector2(.53f,.075f));
        Ref(data,"openButton",open);
        var panel=Shade("Super upgrades overlay",canvas.transform,new Color32(2,11,22,220));Ref(data,"panel",panel.gameObject);
        var monitor=Monitor("Super upgrades monitor",Safe(panel),new Vector2(.04f,.08f),new Vector2(.96f,.94f),.68f);
        Text("Title",monitor,"СУПЕР УЛУЧШЕНИЯ",32,Pale,new Vector2(.07f,.905f),new Vector2(.83f,.98f),TextAlignmentOptions.MidlineLeft);
        var close=Button("Close",monitor,"X",new Vector2(.86f,.91f),new Vector2(.97f,.98f));Ref(data,"closeButton",close);
        var sub=Text("Subtitle",monitor,"ОСОБЫЕ МОДУЛИ БУРА",17,Cyan,new Vector2(.07f,.86f),new Vector2(.93f,.91f),TextAlignmentOptions.MidlineLeft);
        var details=data.FindProperty("detail");var labels=data.FindProperty("buttonText");var states=data.FindProperty("statusText");var buttons=data.FindProperty("buttons");
        details.arraySize=labels.arraySize=states.arraySize=buttons.arraySize=3;
        string[] titles={"РЕАКТИВНЫЙ СТАРТ","РИКОШЕТ БУРА","ЛЕДЯНОЙ СЛЕД"};string[] icons={"Icon-Launch","Icon-Double","Icon-Freeze"};
        for(int i=0;i<3;i++)
        {
            float top=.85f-i*.265f,bottom=top-.245f;
            var card=Graphic("Upgrade "+(i+1),monitor,new Vector2(.055f,bottom),new Vector2(.945f,top),CrusherPixelPanel.PanelStyle.Card);
            var icon=Image("Module icon",card,new Vector2(.035f,.55f),new Vector2(.19f,.94f));icon.sprite=Sprite(icons[i]);icon.preserveAspect=true;
            Text("Name",card,titles[i],28,Pale,new Vector2(.21f,.76f),new Vector2(.965f,.96f),TextAlignmentOptions.MidlineLeft);
            var state=Text("Status",card,"ЗАБЛОКИРОВАНО",16,Cyan,new Vector2(.21f,.58f),new Vector2(.965f,.75f),TextAlignmentOptions.MidlineLeft);
            var description=Text("Description",card,"",20,Pale,new Vector2(.05f,.29f),new Vector2(.95f,.55f),TextAlignmentOptions.MidlineLeft);
            var buy=Button("Action",card,"",new Vector2(.05f,.045f),new Vector2(.95f,.27f));
            buttons.GetArrayElementAtIndex(i).objectReferenceValue=buy;labels.GetArrayElementAtIndex(i).objectReferenceValue=buy.GetComponentInChildren<TMP_Text>();
            details.GetArrayElementAtIndex(i).objectReferenceValue=description;states.GetArrayElementAtIndex(i).objectReferenceValue=state;
        }
        panel.gameObject.SetActive(false);
        var launch=Shade("Reactive start overlay",canvas.transform,Color.clear);Ref(data,"launchPanel",launch.gameObject);
        var tap=launch.gameObject.AddComponent<Button>();tap.targetGraphic=launch.GetComponent<Image>();tap.transition=Selectable.Transition.None;Ref(data,"launchTap",tap);
        var gauge=Rect("Player launch gauge",launch,new Vector2(.5f,.5f),new Vector2(.5f,.5f));gauge.sizeDelta=new Vector2(44,110);gauge.localScale=Vector3.one*1.5f;
        Ref(data,"launchGauge",gauge);Ref(data,"launchGaugeGroup",gauge.gameObject.AddComponent<CanvasGroup>());
        var sheet=AssetDatabase.LoadAllAssetsAtPath("Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/Pixel UI pack 3/07.png");
        Sprite outline=null,zones=null;foreach(var asset in sheet){if(asset.name=="07_49")outline=asset as Sprite;if(asset.name=="07_52")zones=asset as Sprite;}
        if(outline==null||zones==null)throw new InvalidOperationException("Missing launch gauge sprites in 07.png.");
        var gaugeFrame=Image("Meter frame 07_49",gauge,new Vector2(.5f,.5f),new Vector2(.5f,.5f));gaugeFrame.rectTransform.sizeDelta=new Vector2(33,96);gaugeFrame.sprite=outline;gaugeFrame.preserveAspect=true;
        var gaugeBar=Image("Power zones 07_52",gauge,new Vector2(.5f,.5f),new Vector2(.5f,.5f));gaugeBar.rectTransform.sizeDelta=new Vector2(9,72);gaugeBar.sprite=zones;gaugeBar.preserveAspect=true;
        var indicator=Image("Power marker",gauge,new Vector2(.5f,.12f),new Vector2(.5f,.12f));indicator.rectTransform.sizeDelta=new Vector2(36,4);indicator.color=Pale;Ref(data,"pointer",indicator.rectTransform);
        var hint=Text("Tap hint",gauge,"НАЖМИ",18,Pale,new Vector2(.5f,0),new Vector2(.5f,0),TextAlignmentOptions.Center);hint.rectTransform.sizeDelta=new Vector2(150,35);hint.rectTransform.anchoredPosition=new Vector2(0,-17);Ref(data,"launchHint",hint);
        launch.gameObject.SetActive(false);
        var celebration=Shade("Super upgrade celebration",canvas.transform,new Color32(2,11,22,225));Ref(data,"flash",celebration.gameObject);
        var flashMonitor=Monitor("Celebration monitor",Safe(celebration),new Vector2(.08f,.32f),new Vector2(.92f,.68f),1.5f);
        var glow=Image("Glow",flashMonitor,new Vector2(.06f,.08f),new Vector2(.94f,.92f));glow.color=new Color(1,.7f,.15f,.12f);Ref(data,"celebrationGlow",glow);
        var rays=data.FindProperty("celebrationRays");rays.arraySize=8;
        for(int i=0;i<8;i++){var ray=Image("Spark "+i,flashMonitor,new Vector2(.49f,.46f),new Vector2(.51f,.54f));ray.color=Gold;rays.GetArrayElementAtIndex(i).objectReferenceValue=ray.rectTransform;}
        Text("Installed label",flashMonitor,"СУПЕР МОДУЛЬ",12,Cyan,new Vector2(.1f,.71f),new Vector2(.9f,.86f),TextAlignmentOptions.Center);
        var flashText=Text("Installed message",flashMonitor,"УСТАНОВЛЕНО",24,Gold,new Vector2(.08f,.25f),new Vector2(.92f,.73f),TextAlignmentOptions.Center);Ref(data,"flashText",flashText);
        celebration.gameObject.SetActive(false);data.ApplyModifiedPropertiesWithoutUndo();
        AssignWorldSprites();
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);EditorSceneManager.SaveScene(menu.gameObject.scene);AssetDatabase.SaveAssets();
        Debug.Log("Super upgrade Canvas and pixel art saved in DrillGame scene.");
    }
    static void AssignWorldSprites()
    {
        var mines=Object.FindFirstObjectByType<RockMines>();var super=Object.FindFirstObjectByType<SuperUpgrades>();
        if(mines!=null){var s=new SerializedObject(mines);var a=s.FindProperty("mineSprites");a.arraySize=3;string[] names={"Mine-Area","Mine-Speed","Mine-Fire"};for(int i=0;i<3;i++)a.GetArrayElementAtIndex(i).objectReferenceValue=Sprite(names[i]);var fire=s.FindProperty("fireFrames");fire.arraySize=2;fire.GetArrayElementAtIndex(0).objectReferenceValue=Sprite("Fire-1");fire.GetArrayElementAtIndex(1).objectReferenceValue=Sprite("Fire-2");s.ApplyModifiedPropertiesWithoutUndo();}
        if(super!=null){var s=new SerializedObject(super);s.FindProperty("freezeMineSprite").objectReferenceValue=Sprite("Mine-Freeze");string[] fields={"launchModule","doubleModule","doubleModuleMoving","freezeModule","freezeModuleActive"};string[] names={"Module-Launch","Module-Double-1","Module-Double-2","Module-Freeze-1","Module-Freeze-2"};for(int i=0;i<fields.Length;i++)s.FindProperty(fields[i]).objectReferenceValue=Sprite(names[i]);var bonus=Object.FindFirstObjectByType<KatokRunBonuses>();var frames=bonus!=null&&bonus.Catalog!=null?bonus.Catalog.exhaustFrames:null;var trail=s.FindProperty("boostFrames");trail.arraySize=frames!=null?frames.Length:0;for(int i=0;i<trail.arraySize;i++)trail.GetArrayElementAtIndex(i).objectReferenceValue=frames[i];foreach(var asset in AssetDatabase.LoadAllAssetsAtPath("Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/DigAssets_Sheet-export.png")){if(asset.name=="DigAssets_Sheet-export_580")s.FindProperty("boostFace").objectReferenceValue=asset;if(asset.name=="DigAssets_Sheet-export_600")s.FindProperty("boostFaceOpen").objectReferenceValue=asset;}foreach(var r in super.GetComponentsInChildren<SpriteRenderer>(true))if(r.name=="Face")s.FindProperty("faceRenderer").objectReferenceValue=r;s.ApplyModifiedPropertiesWithoutUndo();}
        if(super!=null)BindRicochet(super);
    }
    private static void BindRicochet(SuperUpgrades super)
    {
        var data=new SerializedObject(super);
        var frames=data.FindProperty("ricochetBurstFrames");
        int[] frameIds={34,59,60,61,62};
        frames.arraySize=frameIds.Length;
        const string atlas="Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/DigAssets_Sheet-export.png";
        foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(atlas))
        {
            if(asset is not Sprite sprite)continue;
            if(sprite.name=="DigAssets_Sheet-export_312")data.FindProperty("ricochetBullet").objectReferenceValue=sprite;
            for(int i=0;i<frameIds.Length;i++)
                if(sprite.name=="DigAssets_Sheet-export_"+frameIds[i])frames.GetArrayElementAtIndex(i).objectReferenceValue=sprite;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }
    static Sprite Sprite(string name)=>AssetDatabase.LoadAssetAtPath<Sprite>(SuperUpgradeArt.Folder+"/"+name+".png");
    static void Ref(SerializedObject data,string name,Object value)=>data.FindProperty(name).objectReferenceValue=value;
    static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.gameObject.layer=5;r.SetParent(parent,false);r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;return r;}
    static RectTransform Shade(string name,Transform parent,Color color)
    {var r=Rect(name,parent,Vector2.zero,Vector2.one);var i=r.gameObject.AddComponent<Image>();i.color=color;i.raycastTarget=true;return r;}
    static RectTransform Safe(Transform parent)
    {var r=Rect("Safe area",parent,Vector2.zero,Vector2.one);r.gameObject.AddComponent<SuperCanvasSafeArea>();return r;}
    static RectTransform Monitor(string name,Transform parent,Vector2 min,Vector2 max,float aspect)
    {
        var r=Rect(name,parent,min,max);var fitter=r.gameObject.AddComponent<AspectRatioFitter>();fitter.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fitter.aspectRatio=aspect;
        var screen=Image("Screen",r,new Vector2(.018f,.018f),new Vector2(.982f,.982f));screen.color=new Color32(3,20,39,255);
        var border=Image("Bezel",r,Vector2.zero,Vector2.one);border.sprite=frame;border.type=UnityEngine.UI.Image.Type.Sliced;border.pixelsPerUnitMultiplier=10;
        return r;
    }
    static RectTransform Graphic(string name,Transform parent,Vector2 min,Vector2 max,CrusherPixelPanel.PanelStyle style)
    {var r=Rect(name,parent,min,max);var p=r.gameObject.AddComponent<CrusherPixelPanel>();p.ConsoleTheme=true;p.Style=style;p.raycastTarget=false;return r;}
    static Image Image(string name,Transform parent,Vector2 min,Vector2 max)
    {var r=Rect(name,parent,min,max);var image=r.gameObject.AddComponent<Image>();image.raycastTarget=false;return image;}
    static TMP_Text Text(string name,Transform parent,string value,float size,Color color,Vector2 min,Vector2 max,TextAlignmentOptions align)
    {var r=Rect(name,parent,min,max);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.fontSharedMaterial=font.material;t.text=value;t.color=color;t.fontSize=t.fontSizeMax=size;t.fontSizeMin=Mathf.Max(6,size*.62f);t.enableAutoSizing=true;t.alignment=align;t.raycastTarget=false;t.overflowMode=TextOverflowModes.Truncate;return t;}
    static Button Button(string name,Transform parent,string label,Vector2 min,Vector2 max)
    {var r=Graphic(name,parent,min,max,CrusherPixelPanel.PanelStyle.Button);var g=r.GetComponent<CrusherPixelPanel>();g.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=g;b.transition=Selectable.Transition.ColorTint;Text("Label",r,label,21,Ink,new Vector2(.03f,.05f),new Vector2(.97f,.95f),TextAlignmentOptions.Center);return b;}
}
