using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Rebuilds only the workshop's visual children and bindings. Catalog prices,
// player saves, the authored hub and Rock Shop are never rebuilt here.
public static class WorkshopV4Setup
{
    public const string Folder="Assets/Art/Workstation/Workshop-v4/";
    private static TMP_FontAsset font;
    private static readonly Color Pale=new Color32(215,239,247,255),Gold=new Color32(255,193,54,255),Cyan=new Color32(62,221,244,255),Ink=new Color32(3,11,22,255);
    private static void Ref(Object owner,string key,Object value){var s=new SerializedObject(owner);s.FindProperty(key).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void Flag(Object owner,string key,bool value){var s=new SerializedObject(owner);s.FindProperty(key).boolValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private sealed class ArtInfo{public Texture2D texture;public Rect uv;public float aspect;}
    private static readonly Dictionary<string,ArtInfo> art=new();
    [MenuItem("Tools/Drill/Apply Approved Workshop V4")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var scene=EditorSceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/DrillGame.unity")throw new InvalidOperationException("Open DrillGame first.");
        var menu=Object.FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);
        var player=Object.FindFirstObjectByType<PlayerSystem>();var economy=Object.FindFirstObjectByType<RockEconomy>();
        font=DrillUiFont.Load();art.Clear();
        foreach(string name in new[]{"Room","Mechanic","Drill-Stand","Jacket","Toolbox","Lamp"})Import(name);
        var root=(RectTransform)menu.transform;
        for(int i=root.childCount-1;i>=0;i--)Object.DestroyImmediate(root.GetChild(i).gameObject);
        Stretch(root);root.localScale=Vector3.one;root.localRotation=Quaternion.identity;
        var shade=root.GetComponent<Image>();shade.sprite=null;shade.color=new Color32(3,13,26,255);shade.raycastTarget=true;
        var group=root.GetComponent<CanvasGroup>();group.alpha=1;group.interactable=false;group.blocksRaycasts=false;
        var layout=root.GetComponent<MetaUpgradeWindowLayout>();
        var view=root.GetComponent<WorkshopUpgradePresentation>()??root.gameObject.AddComponent<WorkshopUpgradePresentation>();
        Ref(view,"player",player);Ref(view,"economy",economy);Ref(menu,"presentation",view);
        Ref(menu,"scanSelection",Object.FindFirstObjectByType<HubRockSelector>(FindObjectsInactive.Include));
        var menuData=new SerializedObject(menu);menuData.FindProperty("upgradeRows").arraySize=0;menuData.ApplyModifiedPropertiesWithoutUndo();
        foreach(string name in new[]{"movesButton","damageButton","healthButton","speedButton","movesValue","damageValue","healthValue","speedValue"})Ref(menu,name,null);
        var roomRect=Rect("Workshop Room",root,Vector2.zero,Vector2.zero);Stretch(roomRect);
        var room=roomRect.gameObject.AddComponent<RawImage>();room.texture=art["Room"].texture;room.raycastTarget=false;
        var floorRect=Rect("Full Width Floor",roomRect,Vector2.zero,Vector2.zero);var floor=floorRect.gameObject.AddComponent<RawImage>();
        floor.texture=AssetDatabase.LoadAssetAtPath<Texture2D>(RockShopCompositionSetup.Folder+"Floor-Wide.png");floor.raycastTarget=false;
        var design=Rect("Workshop Window",root,Vector2.zero,new Vector2(360,640));
        var stage=BuildStage(design,group);stage.SetAsFirstSibling();
        var header=Rect("Header",design,new Vector2(0,290),new Vector2(352,44));Panel(header,CrusherPixelPanel.PanelStyle.Metal);
        var title=Text("Title",design,"МАСТЕРСКАЯ",23,Pale);title.alignment=TextAlignmentOptions.MidlineLeft;
        var wallet=Text("Wallet",design,"МОНЕТЫ: 0",10,Gold);wallet.alignment=TextAlignmentOptions.MidlineRight;
        var close=Button("Close",design,"×",20,true);Ref(menu,"closeButton",close);Ref(menu,"walletLabel",wallet);
        var bar=Rect("Upgrade Selectors",design,Vector2.zero,new Vector2(344,80));
        var stats=new[]{PlayerUpgradeStat.Moves,PlayerUpgradeStat.Recovery,PlayerUpgradeStat.Damage,PlayerUpgradeStat.Health,PlayerUpgradeStat.Speed};
        var names=new[]{"ХОДЫ","ВОССТ.","УРОН","ЗДОРОВЬЕ","СКОРОСТЬ"};
        var selectors=new SerializedObject(view).FindProperty("selectors");selectors.arraySize=5;
        for(int i=0;i<stats.Length;i++)
        {
            var card=Rect(stats[i]+" Selector",bar,Vector2.zero,new Vector2(65,80));var frame=Panel(card,CrusherPixelPanel.PanelStyle.Card);frame.raycastTarget=true;
            var button=card.gameObject.AddComponent<Button>();button.targetGraphic=frame;button.transition=Selectable.Transition.None;
            var iconRect=Rect("Icon",card,new Vector2(0,11),new Vector2(44,44));var icon=iconRect.gameObject.AddComponent<WorkshopStatIcon>();icon.Configure(stats[i]);
            var level=Text("Level",card,"Ур. 0",9,Gold);MenuViewport.Pin(level.rectTransform,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,15),new Vector2(61,13));
            var label=Text("Label",card,names[i],9,Pale);MenuViewport.Pin(label.rectTransform,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,2),new Vector2(61,13));
            var item=selectors.GetArrayElementAtIndex(i);item.FindPropertyRelative("stat").enumValueIndex=(int)stats[i];
            item.FindPropertyRelative("button").objectReferenceValue=button;item.FindPropertyRelative("frame").objectReferenceValue=frame;item.FindPropertyRelative("icon").objectReferenceValue=icon;
            item.FindPropertyRelative("label").objectReferenceValue=label;item.FindPropertyRelative("level").objectReferenceValue=level;
        }
        selectors.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        var monitor=Rect("Upgrade Monitor",design,Vector2.zero,new Vector2(340,210));BuildMonitor(monitor,view,menu);
        Ref(layout,"design",design);Flag(layout,"approvedWorkshop",true);Flag(layout,"workstation",true);
        Ref(layout,"workstationStage",stage);Ref(layout,"header",header);Ref(layout,"title",title.rectTransform);Ref(layout,"wallet",wallet.rectTransform);Ref(layout,"close",close.transform);
        Ref(layout,"selectorBar",bar);Ref(layout,"monitor",monitor);Ref(layout,"room",room);Ref(layout,"floor",floor);Ref(menu,"windowLayout",layout);
        layout.Invalidate();view.Refresh(false);
        PrefabUtility.SaveAsPrefabAsset(stage.gameObject,Folder+"Workshop-Stage.prefab");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Debug.Log("Workshop V4 saved: five selectable upgrades, live catalog values/prices, independent alpha layers and safe-area layout.");
    }
    private static void BuildMonitor(RectTransform monitor,WorkshopUpgradePresentation view,MetaProgressionMenu menu)
    {
        var screen=Rect("Opaque Screen",monitor,Vector2.zero,Vector2.zero);Stretch(screen);screen.offsetMin=Vector2.one*7;screen.offsetMax=Vector2.one*-7;
        var image=screen.gameObject.AddComponent<Image>();image.color=new Color32(3,20,39,255);image.raycastTarget=false;
        var frame=Rect("Physical monitor bezel",monitor,Vector2.zero,Vector2.zero);Stretch(frame);frame.offsetMin=Vector2.one*-5;frame.offsetMax=Vector2.one*5;
        var bezel=frame.gameObject.AddComponent<Image>();bezel.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Workstation/Layers-v2/Monitor-Frame.png");bezel.type=Image.Type.Sliced;bezel.pixelsPerUnitMultiplier=10;bezel.raycastTarget=false;
        var title=Text("Upgrade Title",monitor,"УРОН БУРА",23,Pale);title.alignment=TextAlignmentOptions.TopLeft;Ref(view,"upgradeTitle",title);
        var level=Text("Upgrade Level",monitor,"УРОВЕНЬ 0 → 1",11,Cyan);level.alignment=TextAlignmentOptions.TopLeft;Ref(view,"upgradeLevel",level);
        var divider=Rect("Divider",monitor,Vector2.zero,Vector2.zero);var line=divider.gameObject.AddComponent<Image>();line.color=new Color32(41,171,209,255);line.raycastTarget=false;
        var description=Text("Description",monitor,"Повышает урон каждого удара по камню.",12,Pale);description.alignment=TextAlignmentOptions.TopLeft;Ref(view,"description",description);
        var comparison=Rect("Value Comparison",monitor,Vector2.zero,new Vector2(280,45));
        foreach(string name in new[]{"Current","Next"})
        {
            var box=Rect(name,comparison,Vector2.zero,new Vector2(122,45));Panel(box,CrusherPixelPanel.PanelStyle.Inset);
            var label=Text("Caption",box,name=="Current"?"СЕЙЧАС":"ПОСЛЕ",9,Pale);
            MenuViewport.Pin(label.rectTransform,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-4),new Vector2(112,12));
            var value=Text("Value",box,name=="Current"?"1":"2",24,Pale);
            value.rectTransform.anchorMin=new Vector2(0,0);value.rectTransform.anchorMax=new Vector2(1,0);value.rectTransform.pivot=new Vector2(.5f,0);value.rectTransform.anchoredPosition=new Vector2(0,2);value.rectTransform.sizeDelta=new Vector2(-8,27);
            Ref(view,name=="Current"?"currentValue":"nextValue",value);
        }
        Text("Arrow",comparison,"→",26,Cyan);
        var purchase=Button("Purchase",monitor,"",18);Ref(view,"purchase",purchase);
        var purchaseLabel=purchase.GetComponentInChildren<TMP_Text>();purchaseLabel.text="УЛУЧШИТЬ";Ref(view,"purchaseLabel",purchaseLabel);
        var priceGroup=Rect("Price",purchase.transform,Vector2.zero,Vector2.zero);priceGroup.anchorMin=new Vector2(.68f,0);priceGroup.anchorMax=Vector2.one;priceGroup.offsetMin=new Vector2(0,2);priceGroup.offsetMax=new Vector2(-6,-2);Ref(view,"priceGroup",priceGroup.gameObject);
        var coinRect=Rect("Coin",priceGroup,new Vector2(11,0),new Vector2(17,21));coinRect.anchorMin=coinRect.anchorMax=new Vector2(0,.5f);
        var coin=coinRect.gameObject.AddComponent<Image>();coin.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Economy/Coin.png");coin.preserveAspect=true;coin.raycastTarget=false;
        var price=Text("Amount",priceGroup,"80",17,Ink);Stretch(price.rectTransform);price.rectTransform.offsetMin=new Vector2(23,0);price.rectTransform.offsetMax=new Vector2(-2,0);Ref(view,"priceLabel",price);
        var status=Text("Status",monitor,"",7,Gold);Ref(menu,"statusLabel",status);
    }
    private static RectTransform BuildStage(RectTransform design,CanvasGroup visibility)
    {
        var stage=Rect("Workstation Stage",design,Vector2.zero,new Vector2(360,360*742f/941));
        stage.gameObject.AddComponent<Canvas>();
        // Only genuine RGBA layers. No shared foreground mask or carved furniture.
        var lamp=Art("Work Lamp",stage,"Lamp",new Rect(0,963,255,355));
        var drill=Art("Drill and Stand",stage,"Drill-Stand",new Rect(9,1070,560,486),false,false);
        var mechanic=Art("Mechanic",stage,"Mechanic",new Rect(430,960,483,663),true);
        var toolbox=Art("Toolbox",stage,"Toolbox",new Rect(3,1437,447,218));
        var jacket=Art("Jacket",stage,"Jacket",new Rect(620,1543,311,126));
        var indicator=Rect("Module Indicator",drill,new Vector2(0,0),new Vector2(6,4));indicator.anchorMin=indicator.anchorMax=new Vector2(.78f,.57f);
        var light=indicator.gameObject.AddComponent<Image>();light.color=Cyan;light.raycastTarget=false;
        var menu=design.GetComponentInParent<MetaProgressionMenu>();Ref(menu.GetComponent<WorkshopUpgradePresentation>(),"moduleIndicator",light);
        var motion=stage.gameObject.AddComponent<WorkstationMotion>();var data=new SerializedObject(motion);var parts=data.FindProperty("parts");parts.arraySize=2;
        for(int i=0;i<2;i++)
        {
            var p=parts.GetArrayElementAtIndex(i);p.FindPropertyRelative("target").objectReferenceValue=i==0?jacket:toolbox;
            p.FindPropertyRelative("height").floatValue=i==0?.25f:.15f;p.FindPropertyRelative("tilt").floatValue=.05f;p.FindPropertyRelative("delay").floatValue=i*.04f;
        }
        data.FindProperty("visibility").objectReferenceValue=visibility;data.FindProperty("minimumInterval").floatValue=4;data.FindProperty("maximumInterval").floatValue=6;data.ApplyModifiedPropertiesWithoutUndo();
        return stage;
    }
    private static RectTransform Art(string name,RectTransform stage,string asset,Rect box,bool heightFit=false,bool centerY=true)
    {
        var info=art[asset];float h=heightFit?box.height:Mathf.Min(box.height,box.width/info.aspect),w=h*info.aspect;
        float x=box.x+(box.width-w)*.5f,y=box.y+(centerY?(box.height-h)*.5f:0);
        var r=Rect(name,stage,Vector2.zero,Vector2.zero);
        r.anchorMin=new Vector2(x/941,1-(y+h-930)/742);r.anchorMax=new Vector2((x+w)/941,1-(y-930)/742);r.offsetMin=r.offsetMax=Vector2.zero;
        var image=r.gameObject.AddComponent<RawImage>();image.texture=info.texture;image.uvRect=info.uv;image.raycastTarget=false;
        return r;
    }
    private static void Import(string name)
    {
        string path=Folder+name+".png";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Default;importer.mipmapEnabled=false;importer.isReadable=false;
        importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=name!="Room";importer.npotScale=TextureImporterNPOTScale.None;
        importer.maxTextureSize=name=="Room"?2048:name=="Mechanic"||name=="Drill-Stand"?1024:512;
        importer.filterMode=name=="Mechanic"||name=="Jacket"?FilterMode.Bilinear:FilterMode.Point;importer.wrapMode=TextureWrapMode.Clamp;
        if(name=="Room")importer.wrapModeU=TextureWrapMode.Mirror;
        importer.textureCompression=TextureImporterCompression.Compressed;importer.compressionQuality=90;importer.SaveAndReimport();
        var source=new Texture2D(2,2,TextureFormat.RGBA32,false);source.LoadImage(File.ReadAllBytes(path));var pixels=source.GetPixels32();
        int left=source.width,right=0,bottom=source.height,top=0;
        for(int y=0;y<source.height;y++)for(int x=0;x<source.width;x++)if(pixels[y*source.width+x].a>8){left=Mathf.Min(left,x);right=Mathf.Max(right,x+1);bottom=Mathf.Min(bottom,y);top=Mathf.Max(top,y+1);}
        left=Mathf.Max(0,left-2);right=Mathf.Min(source.width,right+2);bottom=Mathf.Max(0,bottom-2);top=Mathf.Min(source.height,top+2);
        art[name]=new ArtInfo{texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path),uv=new Rect(left/(float)source.width,bottom/(float)source.height,(right-left)/(float)source.width,(top-bottom)/(float)source.height),aspect=(right-left)/(float)(top-bottom)};
        Object.DestroyImmediate(source);
    }
    private static RectTransform Rect(string name,Transform parent,Vector2 pos,Vector2 size)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.gameObject.layer=5;r.SetParent(parent,false);MenuViewport.Pin(r,Vector2.one*.5f,Vector2.one*.5f,pos,size);return r;}
    private static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    private static CrusherPixelPanel Panel(RectTransform r,CrusherPixelPanel.PanelStyle style,bool orange=false)
    {var p=r.gameObject.AddComponent<CrusherPixelPanel>();p.Style=style;p.raycastTarget=false;Flag(p,"consoleTheme",true);Flag(p,"consoleOrange",orange);return p;}
    private static TMP_Text Text(string name,Transform parent,string value,int size,Color color)
    {
        var r=Rect(name,parent,Vector2.zero,new Vector2(100,24));var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.fontSharedMaterial=font.material;t.text=value;t.color=color;
        t.fontSize=t.fontSizeMax=size;t.fontSizeMin=Mathf.Max(6,size*.65f);t.enableAutoSizing=true;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;
        t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Truncate;return t;
    }
    private static Button Button(string name,Transform parent,string label,int size,bool orange=false)
    {
        var r=Rect(name,parent,Vector2.zero,new Vector2(80,32));var panel=Panel(r,CrusherPixelPanel.PanelStyle.Button,orange);panel.raycastTarget=true;
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=panel;b.transition=Selectable.Transition.None;
        var text=Text("Label",r,label,size,Ink);Stretch(text.rectTransform);text.rectTransform.offsetMin=Vector2.one*3;text.rectTransform.offsetMax=Vector2.one*-3;return b;
    }
}
