using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Migrates only the two windows. Player saves, catalogs and authored hub are retained.
public static class WorkstationSetup
{
    private static readonly Color Light=new Color32(209,230,237,255),Gold=new Color32(255,193,54,255);
    private static TMP_FontAsset font;
    private static SerializedProperty Property(Object o,string key)=>new SerializedObject(o).FindProperty(key);
    private static T Get<T>(Object o,string key)where T:Object=>Property(o,key).objectReferenceValue as T;
    private static void Ref(Object o,string key,Object value){var s=new SerializedObject(o);s.FindProperty(key).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void Flag(Object o,string key,bool value){var s=new SerializedObject(o);s.FindProperty(key).boolValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    [MenuItem("Tools/Drill/Apply Workstation Windows")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var scene=EditorSceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/DrillGame.unity")throw new InvalidOperationException("Open DrillGame first.");
        font=DrillUiFont.Load();
        Import("Workstation-Base",1024,false);Import("Geologist",1024,true);Import("Desk-Lamp",256,false);Import("Mug",128,false);Import("Clipboard",256,false);
        foreach(string name in new[]{"Background","Chair","Desk","Floor","Geologist","Lamp","Clipboard","Mug","Rock-Gray","Rock-Small","Rock-Pink","Monitor-Frame","Specimen-Base"})
            Import("Layers-v2/"+name,name=="Background"||name=="Geologist"||name=="Monitor-Frame"?1024:name=="Chair"||name=="Desk"||name=="Floor"?512:256,name=="Geologist");
        var economy=Object.FindFirstObjectByType<RockEconomy>();
        var shop=Object.FindFirstObjectByType<RockShopView>();
        var shopLayout=Get<ShopWindowLayout>(shop,"layout");
        // Keep the approved Rock Shop artwork when the older two-window setup is rerun.
        if(!Property(shopLayout,"approvedComposition").boolValue)ConfigureShop(shop,economy);
        var workshop=Object.FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);
        if(workshop.GetComponent<MetaUpgradeWindowLayout>()?.ApprovedWorkshop!=true)ConfigureWorkshop(workshop,economy);
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Debug.Log("Workstation windows saved: horizontal specimens, shared console style, independent character/props and bounded decorative motion.");
    }
    private static void Import(string name,int size,bool smooth)
    {
        string path="Assets/Art/Workstation/"+name+".png";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var t=(TextureImporter)AssetImporter.GetAtPath(path);t.textureType=TextureImporterType.Sprite;t.spriteImportMode=SpriteImportMode.Single;
        t.spritePixelsPerUnit=100;t.mipmapEnabled=false;t.isReadable=false;t.alphaIsTransparency=true;
        var settings=new TextureImporterSettings();t.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;t.SetTextureSettings(settings);
        if(name.EndsWith("Monitor-Frame")){settings.spriteBorder=new Vector4(120,120,120,120);t.SetTextureSettings(settings);}
        t.maxTextureSize=size;t.filterMode=smooth?FilterMode.Bilinear:FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;
        t.textureCompression=TextureImporterCompression.Compressed;t.compressionQuality=70;t.SaveAndReimport();
    }
    private static void Theme(Transform root)
    {
        foreach(var p in root.GetComponentsInChildren<CrusherPixelPanel>(true))Flag(p,"consoleTheme",true);
        foreach(var t in root.GetComponentsInChildren<TMP_Text>(true)){t.font=font;t.color=Light;}
        foreach(var b in root.GetComponentsInChildren<Button>(true))
        {
            var label=b.GetComponentInChildren<TMP_Text>(true);if(label!=null)label.color=new Color32(3,11,22,255);
        }
    }
    private static void ConfigureShop(RockShopView shop,RockEconomy economy)
    {
        var layout=Get<ShopWindowLayout>(shop,"layout");var design=Get<RectTransform>(layout,"design");
        Theme(design);Get<TMP_Text>(shop,"shopBalance").color=Gold;
        Backdrop(design);var title=Get<TMP_Text>(shop,"title");title.fontSizeMax=23;title.fontSizeMin=14;
        var wallet=Get<TMP_Text>(shop,"shopBalance");wallet.fontSize=12;wallet.enableAutoSizing=true;wallet.fontSizeMin=10;wallet.fontSizeMax=12;
        var close=Get<Button>(shop,"closeButton");Flag(close.targetGraphic,"consoleOrange",true);var closeLabel=close.GetComponentInChildren<TMP_Text>(true);closeLabel.fontSizeMax=20;closeLabel.fontSizeMin=14;
        closeLabel.rectTransform.anchorMin=Vector2.zero;closeLabel.rectTransform.anchorMax=Vector2.one;closeLabel.rectTransform.offsetMin=Vector2.one*2;closeLabel.rectTransform.offsetMax=Vector2.one*-2;
        var viewport=Get<RectTransform>(layout,"viewport");var oldMask=viewport.GetComponent<RectMask2D>();if(oldMask!=null)Object.DestroyImmediate(oldMask);
        var mask=viewport.GetComponent<Mask>()??viewport.gameObject.AddComponent<Mask>();mask.showMaskGraphic=false;
        var scroll=Get<ScrollRect>(shop,"scroll");scroll.horizontal=true;scroll.vertical=false;scroll.verticalScrollbar=null;
        scroll.scrollSensitivity=40;scroll.inertia=true;scroll.decelerationRate=.08f;scroll.movementType=ScrollRect.MovementType.Clamped;
        var track=Get<RectTransform>(layout,"scrollbar");if(track!=null)track.gameObject.SetActive(false);
        var content=Get<RectTransform>(shop,"content");content.anchorMin=content.anchorMax=new Vector2(0,.5f);content.pivot=new Vector2(0,.5f);content.anchoredPosition=Vector2.zero;
        var template=Get<ShopItemCard>(shop,"cardTemplate");
        var root=(RectTransform)template.transform;root.sizeDelta=new Vector2(88,100);
        var well=root.Find("Icon Well") as RectTransform;Pin(well,Vector2.one*.5f,new Vector2(0,8),new Vector2(64,64));well.GetComponent<CrusherPixelPanel>().enabled=false;
        var icon=Get<Image>(template,"icon");icon.rectTransform.sizeDelta=Vector2.one*60;
        var baseOld=root.Find("Specimen pedestal");if(baseOld!=null)Object.DestroyImmediate(baseOld.gameObject);
        var pedestal=Art("Specimen pedestal",root,"Layers-v2/Specimen-Base",new Vector2(0,-25),new Vector2(72,24),true);pedestal.SetSiblingIndex(0);
        var name=Get<TMP_Text>(template,"itemName");Pin(name.rectTransform,Vector2.one*.5f,new Vector2(0,-39),new Vector2(84,24));name.fontSizeMax=9;name.fontSizeMin=6;name.color=Light;
        var status=Get<TMP_Text>(template,"status");status.gameObject.SetActive(false);
        const string materialPath="Assets/Art/Workstation/Workstation-Hologram.mat";
        var hologram=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(hologram==null){hologram=new Material(Shader.Find("Drill/UI/Hologram"));AssetDatabase.CreateAsset(hologram,materialPath);}
        Ref(template,"hologram",hologram);
        var previous=FindOrButton("Previous Specimen",design,"←");var next=FindOrButton("Next Specimen",design,"→");
        var carousel=viewport.GetComponent<ShopCarousel>()??viewport.gameObject.AddComponent<ShopCarousel>();Ref(carousel,"shop",shop);Ref(carousel,"previous",previous);Ref(carousel,"next",next);
        Ref(layout,"previousButton",previous.transform);Ref(layout,"nextButton",next.transform);Flag(layout,"workstation",true);
        Ref(layout,"workstationStage",Stage(design,economy,null));
        var detail=Get<RectTransform>(layout,"detail");
        detail.GetComponent<CrusherPixelPanel>().enabled=false;
        var oldBezel=detail.Find("Physical monitor bezel");if(oldBezel!=null)Object.DestroyImmediate(oldBezel.gameObject);
        var oldScreen=detail.Find("Opaque monitor screen");if(oldScreen!=null)Object.DestroyImmediate(oldScreen.gameObject);
        var screen=Rect("Opaque monitor screen",detail,Vector2.zero,Vector2.zero);screen.anchorMin=Vector2.zero;screen.anchorMax=Vector2.one;screen.offsetMin=Vector2.one*8;screen.offsetMax=Vector2.one*-8;screen.SetAsFirstSibling();var opaque=screen.gameObject.AddComponent<Image>();opaque.color=new Color32(3,20,39,255);opaque.raycastTarget=false;
        var bezel=Art("Physical monitor bezel",detail,"Layers-v2/Monitor-Frame",Vector2.zero,Vector2.zero,false);bezel.anchorMin=Vector2.zero;bezel.anchorMax=Vector2.one;bezel.offsetMin=new Vector2(-5,-5);bezel.offsetMax=new Vector2(5,5);bezel.SetSiblingIndex(1);var bezelImage=bezel.GetComponent<Image>();bezelImage.type=Image.Type.Sliced;bezelImage.pixelsPerUnitMultiplier=10;
        TopText(Get<TMP_Text>(shop,"selectedName"),-31,28,23,13);
        TopText(Get<TMP_Text>(shop,"description"),-100,48,14,9);
        TopText(Get<TMP_Text>(shop,"source"),-58,18,11,8);Get<TMP_Text>(shop,"source").color=new Color32(62,221,244,255);
        Separator(detail,"Status divider",-72);Separator(detail,"Action divider",-133);Separator(detail,"Summary divider",-171);
        var buy=(RectTransform)Get<Button>(shop,"purchaseButton").transform;BottomWidth(buy,45,26);
        BottomWidth((RectTransform)Get<Toggle>(shop,"included").transform,45,24);
        var toggle=Get<Toggle>(shop,"included");var toggleLabel=toggle.GetComponentInChildren<TMP_Text>(true);toggleLabel.fontSize=11;toggleLabel.enableAutoSizing=true;toggleLabel.fontSizeMin=8;toggleLabel.fontSizeMax=11;
        var checkbox=toggle.transform.Find("Checkbox") as RectTransform;checkbox.sizeDelta=new Vector2(18,18);checkbox.anchoredPosition=new Vector2(12,0);
        var check=toggle.graphic as Image;check.color=Gold;check.rectTransform.sizeDelta=Vector2.one*11;
        var message=Get<TMP_Text>(shop,"message");message.color=Gold;message.fontSizeMax=11;message.fontSizeMin=8;
        var hint=Get<TMP_Text>(shop,"hint");hint.fontSize=10;hint.enableAutoSizing=true;hint.fontSizeMin=8;hint.fontSizeMax=10;
        foreach(var text in design.Find("Tabs").GetComponentsInChildren<TMP_Text>(true)){text.fontSize=14;text.enableAutoSizing=true;text.fontSizeMin=11;text.fontSizeMax=14;((RectTransform)text.transform.parent).sizeDelta=new Vector2(-6,36);}
        layout.Invalidate();
    }
    private static void ConfigureWorkshop(MetaProgressionMenu menu,RockEconomy economy)
    {
        var layout=Get<MetaUpgradeWindowLayout>(menu,"windowLayout");var design=Get<RectTransform>(layout,"design");Theme(design);
        Backdrop(design);
        Get<TMP_Text>(menu,"walletLabel").color=Gold;
        var old=design.Find("Run Upgrades Hint");if(old!=null)old.gameObject.SetActive(false);
        foreach(var row in design.GetComponentsInChildren<MetaUpgradeRow>(true))
        {
            // Anchors keep row controls in place when the wide window adds text space.
            var r=(RectTransform)row.transform;
            Pin(r.Find("Icon Well") as RectTransform,new Vector2(0,.5f),new Vector2(21,0),new Vector2(30,30));
            RowText(r.Find("Title") as RectTransform,13,20,10);
            RowText(r.Find("Value") as RectTransform,-2,18,9);
            RowText(r.Find("Description") as RectTransform,-18,13,7);
            var button=(RectTransform)row.PurchaseButton.transform;Pin(button,new Vector2(1,.5f),new Vector2(-44,0),new Vector2(72,30));
        }
        Flag(layout,"workstation",true);Ref(layout,"workstationStage",Stage(design,economy,menu.GetComponent<CanvasGroup>()));layout.Invalidate();
    }
    private static void RowText(RectTransform r,float y,float height,int fontSize)
    {
        if(r==null)return;r.anchorMin=new Vector2(0,.5f);r.anchorMax=new Vector2(1,.5f);r.pivot=new Vector2(.5f,.5f);
        r.anchoredPosition=new Vector2(-15,y);r.sizeDelta=new Vector2(-130,height);
        var t=r.GetComponent<TMP_Text>();t.fontSizeMax=fontSize;t.fontSizeMin=fontSize-1;t.enableAutoSizing=true;
    }
    private static void TopText(TMP_Text t,float y,float height,int maximum,int minimum)
    {t.rectTransform.anchorMin=new Vector2(0,1);t.rectTransform.anchorMax=new Vector2(1,1);t.rectTransform.pivot=Vector2.one*.5f;t.rectTransform.anchoredPosition=new Vector2(0,y);t.rectTransform.sizeDelta=new Vector2(-76,height);t.fontSizeMax=maximum;t.fontSizeMin=minimum;t.enableAutoSizing=true;}
    private static void BottomWidth(RectTransform r,float y,float height)
    {r.anchorMin=new Vector2(0,0);r.anchorMax=new Vector2(1,0);r.pivot=Vector2.one*.5f;r.anchoredPosition=new Vector2(0,y);r.sizeDelta=new Vector2(-24,height);}
    private static RectTransform Stage(Transform parent,RockEconomy economy,CanvasGroup visibility)
    {
        var existing=parent.Find("Workstation Stage");if(existing!=null)Object.DestroyImmediate(existing.gameObject);
        var stage=Rect("Workstation Stage",parent,Vector2.zero,new Vector2(360,225));stage.gameObject.AddComponent<RectMask2D>();
        stage.gameObject.AddComponent<Canvas>();
        Art("Floor",stage,"Layers-v2/Floor",new Vector2(0,-52.5f),new Vector2(360,120),true);
        Art("Chair",stage,"Layers-v2/Chair",new Vector2(-105,0),new Vector2(150,225),true);
        Art("Desk",stage,"Layers-v2/Desk",new Vector2(50,-47.5f),new Vector2(260,130),true);
        var parts=new List<WorkstationMotion.Part>();
        var girl=Art("Geologist",stage,"Layers-v2/Geologist",new Vector2(-30,39),new Vector2(300,150),true);parts.Add(new WorkstationMotion.Part{target=girl,height=1.4f,tilt=.35f});
        Add("Lamp","Layers-v2/Lamp",new Vector2(148,44),new Vector2(47,63),.8f,.4f,.04f);
        Add("Clipboard","Layers-v2/Clipboard",new Vector2(29,-26),new Vector2(62,21),1.8f,1.2f,.06f);
        Add("Mug","Layers-v2/Mug",new Vector2(133,4),new Vector2(23,21),2.6f,1.8f,.08f);
        Add("Desk Rock 1","Layers-v2/Rock-Gray",new Vector2(122,-9),new Vector2(28,28),3,2,0);
        Add("Desk Rock 2","Layers-v2/Rock-Small",new Vector2(143,-25),new Vector2(17,9),3.5f,3,.03f);
        Add("Desk Rock 3","Layers-v2/Rock-Pink",new Vector2(165,-10),new Vector2(24,24),4,4,.06f);
        // Anchor for the user's future animated screen graphics. The source screen is blank.
        Rect("Monitor Screen - Animation Slot",stage,new Vector2(-2,55),new Vector2(50,26));
        var motion=stage.gameObject.AddComponent<WorkstationMotion>();Ref(motion,"visibility",visibility);
        var s=new SerializedObject(motion);var a=s.FindProperty("parts");a.arraySize=parts.Count;
        for(int i=0;i<parts.Count;i++){var p=a.GetArrayElementAtIndex(i);p.FindPropertyRelative("target").objectReferenceValue=parts[i].target;p.FindPropertyRelative("height").floatValue=parts[i].height;p.FindPropertyRelative("tilt").floatValue=parts[i].tilt;p.FindPropertyRelative("delay").floatValue=parts[i].delay;}s.ApplyModifiedPropertiesWithoutUndo();
        return stage;
        void Add(string name,string sprite,Vector2 pos,Vector2 size,float height,float tilt,float delay)
        {var r=Art(name,stage,sprite,pos,size,true);parts.Add(new WorkstationMotion.Part{target=r,height=height,tilt=tilt,delay=delay});}
    }
    private static void Backdrop(RectTransform design)
    {
        var old=design.Find("Cyan cabin background");if(old!=null)Object.DestroyImmediate(old.gameObject);
        var clip=Rect("Cyan cabin background",design,Vector2.zero,Vector2.zero);clip.anchorMin=Vector2.zero;clip.anchorMax=Vector2.one;clip.offsetMin=clip.offsetMax=Vector2.zero;clip.gameObject.AddComponent<RectMask2D>();clip.SetAsFirstSibling();
        var image=Art("Wall",clip,"Layers-v2/Background",Vector2.zero,new Vector2(360,640),false);
        var fit=image.gameObject.AddComponent<AspectRatioFitter>();fit.aspectRatio=941f/1672;fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
    }
    private static void Separator(RectTransform parent,string name,float y)
    {
        var old=parent.Find(name);if(old!=null)Object.DestroyImmediate(old.gameObject);
        var r=Rect(name,parent,Vector2.zero,Vector2.zero);r.anchorMin=new Vector2(0,1);r.anchorMax=new Vector2(1,1);r.anchoredPosition=new Vector2(0,y);r.sizeDelta=new Vector2(-56,1);
        var line=r.gameObject.AddComponent<Image>();line.color=new Color32(40,152,206,255);line.raycastTarget=false;
    }
    private static RectTransform Art(string name,Transform parent,string sprite,Vector2 pos,Vector2 size,bool preserve)
    {var r=Rect(name,parent,pos,size);var image=r.gameObject.AddComponent<Image>();image.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Workstation/"+sprite+".png");image.preserveAspect=preserve;image.raycastTarget=false;return r;}
    private static RectTransform Rect(string name,Transform parent,Vector2 pos,Vector2 size)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);Pin(r,Vector2.one*.5f,pos,size);return r;}
    private static void Pin(RectTransform r,Vector2 anchor,Vector2 pos,Vector2 size)=>MenuViewport.Pin(r,anchor,Vector2.one*.5f,pos,size);
    private static Button FindOrButton(string name,Transform parent,string value)
    {
        var old=parent.Find(name);if(old!=null)return old.GetComponent<Button>();
        var r=Rect(name,parent,Vector2.zero,new Vector2(22,34));var face=r.gameObject.AddComponent<CrusherPixelPanel>();face.Style=CrusherPixelPanel.PanelStyle.Button;Flag(face,"consoleTheme",true);
        var button=r.gameObject.AddComponent<Button>();button.targetGraphic=face;
        var t=Rect("Label",r,Vector2.zero,new Vector2(20,24)).gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.fontSize=14;t.text=value;t.alignment=TextAlignmentOptions.Center;t.color=new Color32(3,11,22,255);t.raycastTarget=false;
        return button;
    }
}
