using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Rebuilds the shop alone; never resets the stone catalog or crusher window.
public static class ShopWindowSetup
{
    private const string Folder="Assets/Prefabs/DrillGame/Artifacts";
    private static readonly Color Ink=new Color32(24,20,37,255),Light=new Color32(192,203,220,255),Gold=new Color32(254,174,52,255);
    private static TMP_FontAsset font;
    private static void Set(Object o,string name,Object value){var s=new SerializedObject(o);s.FindProperty(name).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void Str(Object o,string name,string value){var s=new SerializedObject(o);s.FindProperty(name).stringValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    [MenuItem("Tools/Drill/Rebuild Research Shop")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode before rebuilding the shop.");
        var scene=EditorSceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/DrillGame.unity")scene=EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        var ui=Object.FindFirstObjectByType<UIPlayer>();var economy=Object.FindFirstObjectByType<RockEconomy>();var player=Object.FindFirstObjectByType<PlayerSystem>();
        Build(ui,player,economy,AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Economy/Coin.png"));
        RockPoolRulesSetup.Configure(economy.Catalog);DrillUiFont.ApplyToScene(scene);
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        if(Object.FindFirstObjectByType<HubController>()!=null)HubSetup.Run();
    }
    public static void Build(UIPlayer ui,PlayerSystem player,RockEconomy economy,Sprite coin)
    {
        PrepareFont();var artifacts=PrepareArtifacts();Set(economy,"artifacts",artifacts);PrepareResearch(economy.Catalog);
        var old=ui.transform.Find("Rock Economy Controls");if(old!=null)Object.DestroyImmediate(old.gameObject);
        var controls=Rect("Rock Economy Controls",ui.transform,Vector2.zero,Vector2.zero);controls.anchorMin=Vector2.zero;controls.anchorMax=Vector2.one;
        var balance=Text("Coin Balance",controls,"0",32,Gold,new(0,0),new(200,60));Anchor(balance.rectTransform,new(0,1),new(190,-48));
        var icon=Image("Coin Icon",controls,Color.white,Vector2.zero,new(85,85),coin);Anchor(icon.rectTransform,new(0,1),new(65,-48));
        var open=Button("Open Shop",controls,"МАГАЗИН",Vector2.zero,new(240,70),26);Anchor((RectTransform)open.transform,new(0,1),new(140,-122));
        var panel=Rect("Rock Shop",controls,Vector2.zero,Vector2.zero);panel.anchorMin=Vector2.zero;panel.anchorMax=Vector2.one;
        var shade=panel.gameObject.AddComponent<Image>();shade.color=new Color32(16,14,26,255);shade.raycastTarget=true;
        var design=Rect("Research Window",panel,Vector2.zero,new(240,420));Panel(design,CrusherPixelPanel.PanelStyle.Frame);
        var header=Rect("Header Plate",design,new(0,188),new(216,26));Panel(header,CrusherPixelPanel.PanelStyle.Metal);
        var title=Text("Title",design,"ГЕОРАЗВЕДКА",11,Gold,new(-46,188),new(120,18));title.alignment=TextAlignmentOptions.Left;title.enableAutoSizing=true;title.fontSizeMin=8;title.fontSizeMax=11;
        var wallet=Text("Wallet",design,"МОНЕТЫ: 0",7,Gold,new(58,188),new(72,18));wallet.alignment=TextAlignmentOptions.Right;
        var close=Button("Close Shop",design,"×",new(103,188),new(14,18),10);
        var tabs=Rect("Tabs",design,new(0,156),new(212,26));
        var rockTab=Button("Research Tab",tabs,"ПОРОДЫ",Vector2.zero,new(100,26),9);
        var artifactTab=Button("Artifacts Tab",tabs,"АРТЕФАКТЫ",Vector2.zero,new(100,26),9);
        Half((RectTransform)rockTab.transform,0,.5f);Half((RectTransform)artifactTab.transform,.5f,1);
        var hint=Text("Instructions",design,"",7,Light,new(0,127),new(208,28));hint.alignment=TextAlignmentOptions.Left;

        var viewport=Rect("Viewport",design,new(-5,40),new(202,146));viewport.gameObject.AddComponent<RectMask2D>();
        var viewportHit=viewport.gameObject.AddComponent<Image>();viewportHit.color=Ink;viewportHit.raycastTarget=true;
        var content=Rect("Content",viewport,Vector2.zero,Vector2.zero);content.anchorMin=new(0,1);content.anchorMax=new(1,1);content.pivot=new(.5f,1);
        var grid=content.gameObject.AddComponent<GridLayoutGroup>();grid.cellSize=new(103,70);grid.spacing=new(6,6);grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=2;grid.childAlignment=TextAnchor.UpperCenter;
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.scrollSensitivity=25;scroll.movementType=ScrollRect.MovementType.Clamped;
        var track=Rect("Scrollbar",design,new(103,40),new(5,146));var trackGraphic=Panel(track,CrusherPixelPanel.PanelStyle.Slot);trackGraphic.raycastTarget=true;
        var handle=Rect("Handle",track,Vector2.zero,Vector2.zero);handle.anchorMin=Vector2.zero;handle.anchorMax=Vector2.one;
        var handleGraphic=handle.gameObject.AddComponent<Image>();handleGraphic.color=Gold;handleGraphic.raycastTarget=true;
        var scrollbar=track.gameObject.AddComponent<Scrollbar>();scrollbar.handleRect=handle;scrollbar.targetGraphic=handleGraphic;scrollbar.direction=Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar=scrollbar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
        var template=CreateCard(content);

        var detail=Rect("Selected Research",design,new(0,-109),new(212,138));Panel(detail,CrusherPixelPanel.PanelStyle.Card);
        var selectedName=Text("Name",detail,"",10,Gold,new(0,51),new(188,14));StretchWidth(selectedName.rectTransform,-24);selectedName.alignment=TextAlignmentOptions.Left;selectedName.enableAutoSizing=true;selectedName.fontSizeMin=8;selectedName.fontSizeMax=10;
        var description=Text("Description",detail,"",8,Light,new(0,19),new(188,36));StretchWidth(description.rectTransform,-24);description.alignment=TextAlignmentOptions.TopLeft;description.enableAutoSizing=true;description.fontSizeMin=7;description.fontSizeMax=8;
        var source=Text("Research Explanation",detail,"",7,Light,new(0,-20),new(188,30));StretchWidth(source.rectTransform,-24);source.alignment=TextAlignmentOptions.TopLeft;source.enableAutoSizing=true;source.fontSizeMin=6;source.fontSizeMax=7;
        var buy=Button("Research or Unlock",detail,"ИССЛЕДОВАТЬ",new(0,-52),new(188,24),8);StretchWidth((RectTransform)buy.transform,-24);
        var toggleRect=Rect("Scan Criterion",detail,new(0,-52),new(188,24));StretchWidth(toggleRect,-24);
        var checkbox=Rect("Checkbox",toggleRect,new(8,0),new(12,12));Anchor(checkbox,new(0,.5f),new(8,0));var box=Panel(checkbox,CrusherPixelPanel.PanelStyle.Slot);box.raycastTarget=true;
        var included=toggleRect.gameObject.AddComponent<Toggle>();included.targetGraphic=box;
        var check=Image("Check",checkbox,Gold,Vector2.zero,new(7,7));included.graphic=check;
        var toggleLabel=Text("Label",toggleRect,"Искать горы с этим признаком",7,Light,new(14,0),new(160,24));StretchWidth(toggleLabel.rectTransform,-28);toggleLabel.alignment=TextAlignmentOptions.Left;toggleLabel.raycastTarget=true;
        var footer=Text("Scan Summary",design,"",7,Gold,new(0,-192),new(208,20));footer.alignment=TextAlignmentOptions.Left;footer.enableAutoSizing=true;footer.fontSizeMin=6;footer.fontSizeMax=7;

        var layout=panel.gameObject.AddComponent<ShopWindowLayout>();
        foreach(var pair in new[]{("design",design),("title",title.rectTransform),("wallet",wallet.rectTransform),("close",(RectTransform)close.transform),("header",header),("tabs",tabs),("hint",hint.rectTransform),("viewport",viewport),("detail",detail),("footer",footer.rectTransform),("content",content)})Set(layout,pair.Item1,pair.Item2);
        Set(layout,"grid",grid);Set(layout,"scrollbar",track);layout.Refresh();
        var view=controls.gameObject.AddComponent<RockShopView>();
        Set(view,"economy",economy);Set(view,"player",player);Set(view,"panel",panel.gameObject);Set(view,"openButton",open);Set(view,"closeButton",close);Set(view,"rocksButton",rockTab);Set(view,"artifactsButton",artifactTab);Set(view,"purchaseButton",buy);Set(view,"included",included);
        Set(view,"balance",balance);Set(view,"shopBalance",wallet);Set(view,"title",title);Set(view,"hint",hint);Set(view,"message",footer);Set(view,"selectedName",selectedName);Set(view,"description",description);Set(view,"source",source);Set(view,"purchaseLabel",buy.GetComponentInChildren<TMP_Text>());
        Set(view,"rocksTabGraphic",rockTab.targetGraphic);Set(view,"artifactsTabGraphic",artifactTab.targetGraphic);Set(view,"cardTemplate",template);Set(view,"content",content);Set(view,"scroll",scroll);Set(view,"layout",layout);
        panel.gameObject.SetActive(false);
    }

    private static ShopItemCard CreateCard(Transform parent)
    {
        var root=Rect("Card Template",parent,Vector2.zero,new(103,70));var frame=Panel(root,CrusherPixelPanel.PanelStyle.Card);frame.raycastTarget=true;
        var button=root.gameObject.AddComponent<Button>();button.targetGraphic=frame;Colors(button);
        var well=Rect("Icon Well",root,new(0,12),new(32,32));var slot=Panel(well,CrusherPixelPanel.PanelStyle.Slot);
        var icon=Image("Icon",well,Color.white,Vector2.zero,new(32,32));
        var label=Text("Name",root,"",7,Light,new(0,-13),new(93,18));StretchWidth(label.rectTransform,-10);label.enableAutoSizing=true;label.fontSizeMin=6;label.fontSizeMax=7;
        var status=Text("Status",root,"",7,Gold,new(0,-27),new(91,10));StretchWidth(status.rectTransform,-12);
        var card=root.gameObject.AddComponent<ShopItemCard>();Set(card,"button",button);Set(card,"frame",frame);Set(card,"slot",slot);Set(card,"icon",icon);Set(card,"itemName",label);Set(card,"status",status);
        root.gameObject.SetActive(false);return card;
    }
    private static void PrepareFont()
    {
        font=DrillUiFont.Load();
    }
    private static void PrepareResearch(RockCatalog catalog)
    {
        string[] signatures={"светлые слоистые выходы породы","золотистые металлические вкрапления","красные включения в плотном массиве"};
        string[] labels={"серые слои","золотые вкрапления","красные включения"};
        for(int i=0;i<3;i++)
        {
            var type=catalog.Find(i+1);if(type==null)continue;var s=new SerializedObject(type);
            if(string.IsNullOrWhiteSpace(s.FindProperty("researchSignature").stringValue))s.FindProperty("researchSignature").stringValue=signatures[i];
            if(string.IsNullOrWhiteSpace(s.FindProperty("scanLabel").stringValue))s.FindProperty("scanLabel").stringValue=labels[i];
            s.ApplyModifiedPropertiesWithoutUndo();
        }
    }
    private static ArtifactCatalog PrepareArtifacts()
    {
        Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
        string[] ids={"tip","flywheel","repair","resonator","memory","impulse","catalyst","cooler"};
        string[] names={"Ударный наконечник","Маховик","Аварийный ремонт","Алмазный резонатор","Кристалл памяти","Импульсный привод","Золотой катализатор","Теплоотвод"};
        string[] descriptions={"Первый удар по целому камню наносит на 1 больше урона.","Каждые 5 разрушенных камней восстанавливают 1 ход. Запас не превышает максимум.","Один раз за забег предотвращает смертельный удар и оставляет 1 здоровье.","Критическое разрушение наносит по 1 урону камням слева и справа. Вторичные удары не запускают резонатор повторно.","Каждый 8-й разрушенный камень дополнительно даёт 1 опыт, в том числе обычный.","Панели рывка перемещают на 1 клетку дальше. Прочный камень по-прежнему прерывает рывок.","Каждый 10-й разрушенный камень приносит на 1 монету больше. Ценность одного камня не выше 5.","Время восстановления одного хода сокращается на 15%."};
        int[] icons={3,9,10,21,25,4,20,30},prices={80,80,120,140,100,100,120,80},triggers={0,5,1,0,8,0,10,0};
        var definitions=new ArtifactDefinition[ids.Length];
        for(int i=0;i<ids.Length;i++)
        {
            string path=Folder+"/"+ids[i]+".asset";var artifact=AssetDatabase.LoadAssetAtPath<ArtifactDefinition>(path);
            if(artifact==null)
            {
                string iconPath="Assets/Scenes/DigAssets_VerySmallSquares/cons/Icon31_"+icons[i].ToString("D2")+".png";
                var importer=(TextureImporter)AssetImporter.GetAtPath(iconPath);importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
                var icon=AssetDatabase.LoadAllAssetsAtPath(iconPath).OfType<Sprite>().FirstOrDefault();if(icon==null)throw new InvalidOperationException("Missing artifact icon: "+iconPath);
                artifact=ScriptableObject.CreateInstance<ArtifactDefinition>();AssetDatabase.CreateAsset(artifact,path);
                Str(artifact,"artifactId",ids[i]);Str(artifact,"displayName",names[i]);Str(artifact,"description",descriptions[i]);Set(artifact,"icon",icon);
                var serialized=new SerializedObject(artifact);serialized.FindProperty("unlockPrice").intValue=prices[i];serialized.FindProperty("effect").enumValueIndex=i;
                serialized.FindProperty("triggerEvery").intValue=triggers[i];serialized.FindProperty("magnitude").floatValue=i==7?.15f:1;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            definitions[i]=artifact;
        }
        const string catalogPath="Assets/Prefabs/DrillGame/Artifact Catalog.asset";
        var catalog=AssetDatabase.LoadAssetAtPath<ArtifactCatalog>(catalogPath);
        if(catalog==null)
        {
            catalog=ScriptableObject.CreateInstance<ArtifactCatalog>();AssetDatabase.CreateAsset(catalog,catalogPath);
            var s=new SerializedObject(catalog);var array=s.FindProperty("artifacts");array.arraySize=definitions.Length;
            for(int i=0;i<definitions.Length;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=definitions[i];s.ApplyModifiedPropertiesWithoutUndo();
        }
        return catalog;
    }
    private static RectTransform Rect(string name,Transform parent,Vector2 pos,Vector2 size)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=new(.5f,.5f);r.anchoredPosition=pos;r.sizeDelta=size;return r;}
    private static void Anchor(RectTransform r,Vector2 anchor,Vector2 pos){r.anchorMin=r.anchorMax=anchor;r.anchoredPosition=pos;}
    private static void StretchWidth(RectTransform r,float delta){r.anchorMin=new(0,.5f);r.anchorMax=new(1,.5f);r.sizeDelta=new(delta,r.sizeDelta.y);}
    private static void Half(RectTransform r,float from,float to){r.anchorMin=new(from,.5f);r.anchorMax=new(to,.5f);r.anchoredPosition=Vector2.zero;r.sizeDelta=new(-6,26);}
    private static CrusherPixelPanel Panel(RectTransform r,CrusherPixelPanel.PanelStyle style){var g=r.gameObject.AddComponent<CrusherPixelPanel>();g.Style=style;g.raycastTarget=false;return g;}
    private static Image Image(string name,Transform parent,Color color,Vector2 position,Vector2 size,Sprite sprite=null)
    {var image=Rect(name,parent,position,size).gameObject.AddComponent<Image>();image.color=color;image.sprite=sprite;image.preserveAspect=sprite!=null;image.raycastTarget=false;return image;}
    private static TMP_Text Text(string name,Transform parent,string value,int size,Color color,Vector2 position,Vector2 dimensions)
    {var text=Rect(name,parent,position,dimensions).gameObject.AddComponent<TextMeshProUGUI>();text.font=font;text.fontSize=size;text.text=value;text.color=color;text.alignment=TextAlignmentOptions.Center;text.textWrappingMode=TextWrappingModes.Normal;text.raycastTarget=false;return text;}
    private static Button Button(string name,Transform parent,string label,Vector2 position,Vector2 size,int fontSize)
    {var r=Rect(name,parent,position,size);var graphic=Panel(r,CrusherPixelPanel.PanelStyle.Button);graphic.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=graphic;Colors(b);Text("Label",r,label,fontSize,Ink,Vector2.zero,size-Vector2.one*4);var text=b.GetComponentInChildren<TMP_Text>();StretchWidth(text.rectTransform,-4);text.enableAutoSizing=true;text.fontSizeMin=Mathf.Max(6,fontSize-2);text.fontSizeMax=fontSize;return b;}
    private static void Colors(Button button){var c=button.colors;c.highlightedColor=new Color(1,1,.85f);c.pressedColor=new Color(.8f,.8f,.8f);c.fadeDuration=0;button.colors=c;}
}
