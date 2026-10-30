using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class MetaProgressionSetup
{
    private static TMP_FontAsset font;
    private static readonly Color Ink=new Color32(24,20,37,255),Light=new Color32(192,203,220,255),Gold=new Color32(254,174,52,255);
    private static void Set(Object o,string name,Object value){var s=new SerializedObject(o);s.FindProperty(name).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    [MenuItem("Tools/Drill/Rebuild Player Workshop")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode before rebuilding the workshop.");
        if(EditorSceneManager.GetActiveScene().path!="Assets/Scenes/DrillGame.unity")EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        font=DrillUiFont.Load();
        var player=Object.FindFirstObjectByType<PlayerSystem>();var economy=Object.FindFirstObjectByType<RockEconomy>();var ui=Object.FindFirstObjectByType<UIPlayer>();
        var catalog=PrepareCatalog();Set(player,"upgradeCatalog",catalog);Set(player,"economy",economy);
        var menu=Object.FindFirstObjectByType<MetaProgressionMenu>();
        var root=menu!=null?(RectTransform)menu.transform:Rect("MetaProgressionMenu",ui.transform,Vector2.zero,Vector2.zero);
        if(menu==null)menu=root.gameObject.AddComponent<MetaProgressionMenu>();
        for(int i=root.childCount-1;i>=0;i--)Object.DestroyImmediate(root.GetChild(i).gameObject);
        root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.anchoredPosition=Vector2.zero;root.sizeDelta=Vector2.zero;root.localScale=Vector3.one;
        var shade=root.GetComponent<Image>();if(shade==null)shade=root.gameObject.AddComponent<Image>();shade.sprite=null;shade.color=new Color32(16,14,26,255);shade.raycastTarget=true;
        // Keep the design visible for editing; Awake hides it before the first Play frame.
        var group=root.GetComponent<CanvasGroup>();if(group==null)group=root.gameObject.AddComponent<CanvasGroup>();group.alpha=1;group.interactable=false;group.blocksRaycasts=false;
        var design=Rect("Workshop Window",root,Vector2.zero,new(300,420));Panel(design,CrusherPixelPanel.PanelStyle.Frame);
        var header=Rect("Header",design,new(0,188),new(276,26));Panel(header,CrusherPixelPanel.PanelStyle.Metal);
        var title=Text("Title",design,"МАСТЕРСКАЯ",12,Gold,new(-64,188),new(136,18));title.alignment=TextAlignmentOptions.Left;
        var wallet=Text("Wallet",design,"МОНЕТЫ: 0",7,Gold,new(74,188),new(90,18));wallet.alignment=TextAlignmentOptions.Right;
        var close=Button("Close",design,"×",new(133,188),new(14,18),10);
        Text("Hint",design,"Постоянные улучшения бура.\nСлева — сейчас, справа — после покупки.",7,Light,new(0,154),new(264,28));
        var rows=new MetaUpgradeRow[catalog.Count];
        for(int i=0;i<rows.Length;i++)rows[i]=Row(design,catalog.Get(i),player,new(0,111-i*59));
        var status=Text("Status",design,"Улучшения сохраняются между забегами.",7,Gold,new(0,-180),new(264,18));
        Text("Run Upgrades Hint",design,"Крит, пробитие, опыт и редкость — будущие находки.",6,Light,new(0,-196),new(264,14));
        var previous=ui.transform.Find("Workshop Controls");if(previous!=null)Object.DestroyImmediate(previous.gameObject);
        var controls=Rect("Workshop Controls",ui.transform,Vector2.zero,Vector2.zero);controls.anchorMin=Vector2.zero;controls.anchorMax=Vector2.one;
        var open=Button("Open Workshop",controls,"УЛУЧШЕНИЯ",new(140,-202),new(240,65),23);var openRect=(RectTransform)open.transform;openRect.anchorMin=openRect.anchorMax=new(0,1);
        Set(menu,"playerSystem",player);Set(menu,"playerMovement",player.GetComponent<PlayerMovement>());Set(menu,"economy",economy);Set(menu,"walletLabel",wallet);Set(menu,"statusLabel",status);Set(menu,"openButton",open);Set(menu,"closeButton",close);
        foreach(string legacy in new[]{"movesButton","damageButton","healthButton","speedButton","movesValue","damageValue","healthValue","speedValue"})Set(menu,legacy,null);
        var serialized=new SerializedObject(menu);var array=serialized.FindProperty("upgradeRows");array.arraySize=rows.Length;for(int i=0;i<rows.Length;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=rows[i];serialized.ApplyModifiedPropertiesWithoutUndo();
        var layout=root.GetComponent<MetaUpgradeWindowLayout>();if(layout==null)layout=root.gameObject.AddComponent<MetaUpgradeWindowLayout>();Set(layout,"design",design);Set(menu,"windowLayout",layout);layout.Refresh();
        Set(player.GetComponent<PlayerMovement>(),"metaProgressionMenu",menu);
        root.SetAsLastSibling();
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);EditorSceneManager.SaveScene(ui.gameObject.scene);
        if(Object.FindFirstObjectByType<HubController>()!=null)HubSetup.Run();
    }
    private static PlayerUpgradeCatalog PrepareCatalog()
    {
        const string path="Assets/Prefabs/DrillGame/Player Upgrade Catalog.asset";
        var catalog=AssetDatabase.LoadAssetAtPath<PlayerUpgradeCatalog>(path);if(catalog!=null)return catalog;
        catalog=ScriptableObject.CreateInstance<PlayerUpgradeCatalog>();AssetDatabase.CreateAsset(catalog,path);
        var entries=new[]{
            new PlayerUpgradeCatalog.Entry{stat=PlayerUpgradeStat.Moves,title="Запас ходов",description="Больше ходов в запасе",step=1,maxLevels=10,firstPrice=25,priceIncrease=15},
            new PlayerUpgradeCatalog.Entry{stat=PlayerUpgradeStat.Recovery,title="Восстановление",description="Меньше секунд на один ход",step=.025f,maxLevels=6,firstPrice=35,priceIncrease=20},
            new PlayerUpgradeCatalog.Entry{stat=PlayerUpgradeStat.Damage,title="Урон бура",description="Урон одного удара по камню",step=1,maxLevels=4,firstPrice=80,priceIncrease=60},
            new PlayerUpgradeCatalog.Entry{stat=PlayerUpgradeStat.Health,title="Прочность корпуса",description="Больше здоровья при старте",step=1,maxLevels=1,firstPrice=150,priceIncrease=0},
            new PlayerUpgradeCatalog.Entry{stat=PlayerUpgradeStat.Speed,title="Скорость движения",description="Быстрее переезд между клетками",step=1,maxLevels=10,firstPrice=30,priceIncrease=20}};
        int[] icons={9,30,3,10,4};
        for(int i=0;i<entries.Length;i++)entries[i].icon=AssetDatabase.LoadAllAssetsAtPath("Assets/Scenes/DigAssets_VerySmallSquares/cons/Icon31_"+icons[i].ToString("D2")+".png").OfType<Sprite>().First();
        var s=new SerializedObject(catalog);var a=s.FindProperty("entries");a.arraySize=entries.Length;
        for(int i=0;i<entries.Length;i++)
        {
            var e=entries[i];var p=a.GetArrayElementAtIndex(i);p.FindPropertyRelative("stat").enumValueIndex=(int)e.stat;p.FindPropertyRelative("title").stringValue=e.title;p.FindPropertyRelative("description").stringValue=e.description;p.FindPropertyRelative("icon").objectReferenceValue=e.icon;
            p.FindPropertyRelative("step").floatValue=e.step;p.FindPropertyRelative("maxLevels").intValue=e.maxLevels;p.FindPropertyRelative("firstPrice").intValue=e.firstPrice;p.FindPropertyRelative("priceIncrease").intValue=e.priceIncrease;
        }
        s.ApplyModifiedPropertiesWithoutUndo();return catalog;
    }
    private static MetaUpgradeRow Row(Transform parent,PlayerUpgradeCatalog.Entry entry,PlayerSystem player,Vector2 pos)
    {
        var root=Rect(entry.Id,parent,pos,new(264,56));Panel(root,CrusherPixelPanel.PanelStyle.Card);
        var well=Rect("Icon Well",root,new(-117,2),new(26,26));Panel(well,CrusherPixelPanel.PanelStyle.Slot);
        var icon=well.gameObject.AddComponent<CanvasGroup>();icon.blocksRaycasts=false;
        var image=Rect("Icon",well,Vector2.zero,new(24,24)).gameObject.AddComponent<Image>();image.sprite=entry.icon;image.preserveAspect=true;image.raycastTarget=false;
        var title=Text("Title",root,entry.title,8,Gold,new(-25,16),new(140,12));title.alignment=TextAlignmentOptions.Left;
        var culture=System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
        string suffix=entry.stat==PlayerUpgradeStat.Recovery?" с":entry.stat==PlayerUpgradeStat.Speed?" кл/с":"";
        string preview=player.UpgradeValue(entry.stat).ToString("0.###",culture)+suffix+" → "+player.NextUpgradeValue(entry).ToString("0.###",culture)+suffix;
        var value=Text("Value",root,preview,8,Light,new(-25,0),new(140,13));value.alignment=TextAlignmentOptions.Left;
        var description=Text("Description",root,entry.description,6,Light,new(-25,-17),new(140,12));description.alignment=TextAlignmentOptions.Left;
        var buy=Button("Purchase",root,entry.Price(0)+" МОНЕТ",new(95,0),new(64,32),7);
        var row=root.gameObject.AddComponent<MetaUpgradeRow>();var s=new SerializedObject(row);s.FindProperty("stat").enumValueIndex=(int)entry.stat;s.ApplyModifiedPropertiesWithoutUndo();
        Set(row,"purchase",buy);Set(row,"title",title);Set(row,"description",description);Set(row,"value",value);Set(row,"price",buy.GetComponentInChildren<TMP_Text>());Set(row,"icon",image);return row;
    }
    private static RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=new(.5f,.5f);r.anchoredPosition=position;r.sizeDelta=size;return r;}
    private static CrusherPixelPanel Panel(RectTransform r,CrusherPixelPanel.PanelStyle style){var g=r.gameObject.AddComponent<CrusherPixelPanel>();g.Style=style;g.raycastTarget=false;return g;}
    private static TMP_Text Text(string name,Transform parent,string text,int size,Color color,Vector2 pos,Vector2 dimensions)
    {var t=Rect(name,parent,pos,dimensions).gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.fontSize=size;t.text=text;t.color=color;t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.Normal;t.enableAutoSizing=true;t.fontSizeMin=Mathf.Max(5,size-1);t.fontSizeMax=size;t.raycastTarget=false;return t;}
    private static Button Button(string name,Transform parent,string label,Vector2 pos,Vector2 size,int fontSize)
    {var r=Rect(name,parent,pos,size);var g=Panel(r,CrusherPixelPanel.PanelStyle.Button);g.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=g;var c=b.colors;c.fadeDuration=0;b.colors=c;Text("Label",r,label,fontSize,Ink,Vector2.zero,size-new Vector2(6,4));return b;}
}
