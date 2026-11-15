using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class RunItemsSetup
{
    private const string Folder="Assets/Prefabs/DrillGame/Artifacts";
    private static TMP_FontAsset font;
    private static readonly string[] Names={"Закалённая кирка","Кирка последнего шанса","Ударный наконечник","Гидроудар","Разгрузочная лопата","Терморезак","Проходной шнек","Аварийная лампа","Маховик","Теплоотвод","Стальная сердцевина","Матрица возврата","Каменная обшивка","Гравийный амортизатор","Стальной слиток","Рудный сканер","Сборщик мелочи","Просеиватель","Опытная крошка","Золотая печать","Кристалл-детонатор","Осколочный веер","Хладокамень","Импульсные осколки","Инерционный блок","Белый оберег","Осколочный панцирь","Ремонтный порошок","Буфер защиты","Белый слиток","Пороховое сердце","Фугасные осколки","Повторный заряд","Жаркие самородки","Жарослиток","Зелёный катализатор","Реактивные осколки","Питательная смесь","Стабилизирующие осколки","Катализатор-слиток"};
    private static readonly int[] Starters={1,3,5,9,10,13,14,18,19,21,23,26};
    public static string Id(int n)
    {switch(n){case 3:return "tip";case 9:return "flywheel";case 26:return "repair";case 22:return "resonator";case 19:return "memory";case 24:return "impulse";case 17:return "catalyst";case 10:return "cooler";default:return "item_"+n.ToString("D2");}}
    public static ItemRankSettings[] Ranks(int n)
    {
        if(PassiveModuleCatalog.Contains(n))return Enumerable.Range(1,3).Select(rank=>PassiveModuleCatalog.Rank(PassiveModuleCatalog.Index(n),rank)).ToArray();
        var result=new ItemRankSettings[3];
        for(int i=0;i<3;i++)
        {
            int level=i+1;var r=new ItemRankSettings(level);
            switch(n)
            {
                case 2:break;case 3:r.amount=2+i;break;case 4:r.amount=i;break;case 5:r.amount=2+i;break;
                case 6:r.duration=.2f;break;case 8:r.amount=1;r.cooldown=8-2*i;break;
                case 9:r.amount=1;r.every=4-i;break;
                case 10:r.amount=new[]{.15f,.22f,.3f}[i];break;
                case 11:r.amount=3;r.every=5-i;break;
                case 12:r.amount=1;r.cooldown=1-.25f*i;break;
                case 14:r.amount=.4f+.1f*i;break;case 15:r.amount=10*level;break;
                case 16:r.amount=new[]{.25f,.4f,.6f}[i];break;
                case 17:r.amount=1;r.every=6-i;break;
                case 18:r.amount=new[]{.25f,.4f,.6f}[i];break;
                case 19:r.amount=1;r.every=8-2*i;break;
                case 20:r.amount=new[]{5,7,10}[i];break;
                case 21:r.amount=1;r.every=5-i;break;
                case 23:r.amount=.15f+.1f*i;break;
                case 24:r.amount=2;r.cooldown=8-2*i;break;
                case 25:r.amount=2+i;break;
                case 26:r.amount=1;r.duration=2+i;break;
                case 27:r.cooldown=2;break;
                case 28:r.amount=1;r.every=30-6*i;break;
                case 29:r.amount=1;r.duration=.5f*i;break;
                case 30:r.amount=.25f+.1f*i;r.duration=2;r.cooldown=5;break;
                case 33:r.duration=.3f;r.cooldown=2;break;
                case 34:r.amount=.2f+.1f*i;r.duration=2;r.cooldown=3;break;
                case 35:r.amount=1;r.every=8-2*i;break;
                case 36:r.amount=new[]{.3f,.5f,.75f}[i];break;
                case 38:r.amount=1;r.every=3-i;break;
                case 40:r.amount=1;r.every=5-i;break;
            }
            result[i]=r;
        }
        return result;
    }
    public static ItemBuildTags Tags(int n)
    {
        if(new[]{1,2,3,4,7,11,12,15}.Contains(n))return ItemBuildTags.Drill;
        if(new[]{5,8,9,10,23,25}.Contains(n))return ItemBuildTags.Mobility;
        if(n==24)return ItemBuildTags.Mobility|ItemBuildTags.Defence;
        if(new[]{6,21,22,31,32,33,34,35}.Contains(n))return ItemBuildTags.Demolition;
        if(new[]{13,14,26,27,28,29,30}.Contains(n))return ItemBuildTags.Defence;
        if(n>=16&&n<=20)return ItemBuildTags.Mining;return ItemBuildTags.Catalyst;
    }
    public static ItemRequirement Requirements(int n)
    {
        switch(n)
        {
            case 16:return ItemRequirement.OptionalRocks;case 25:return ItemRequirement.Dash;
            case 24:case 27:case 28:return ItemRequirement.Health;case 29:case 30:case 39:return ItemRequirement.Shield;
            case 31:return ItemRequirement.AreaAttack;case 32:case 33:case 34:return ItemRequirement.Explosion;
            case 36:return ItemRequirement.TimedRock;case 37:return ItemRequirement.ChargedRock;
            case 38:case 40:return ItemRequirement.EffectRock;default:return ItemRequirement.None;
        }
    }
    public static ItemCategory Category(int n)
    {
        if(n==1)return ItemCategory.Stats|ItemCategory.Gameplay;
        if(new[]{5,10,13,15,16,18,23,31,36}.Contains(n))return ItemCategory.Stats;
        if(new[]{4,6,7,14,21,22,29,32,33,35,37,39,40}.Contains(n))return ItemCategory.Gameplay;
        return ItemCategory.Conditional;
    }
    public static ArtifactCatalog PrepareCatalog()
    {
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Prefabs/DrillGame","Artifacts");
        string path="Assets/Prefabs/DrillGame/Artifact Catalog.asset";
        var catalog=AssetDatabase.LoadAssetAtPath<ArtifactCatalog>(path);
        if(catalog==null){catalog=ScriptableObject.CreateInstance<ArtifactCatalog>();AssetDatabase.CreateAsset(catalog,path);}
        var definitions=new List<ArtifactDefinition>(40);
        for(int n=1;n<=40;n++)
        {
            string id=Id(n),itemPath=Folder+"/"+id+".asset";
            var item=catalog.Find(id);if(item==null)item=AssetDatabase.LoadAssetAtPath<ArtifactDefinition>(itemPath);
            if(item==null){item=ScriptableObject.CreateInstance<ArtifactDefinition>();AssetDatabase.CreateAsset(item,itemPath);}
            var so=new SerializedObject(item);
            if(so.FindProperty("runItemsSetupVersion").intValue<1)
            {
                so.FindProperty("artifactId").stringValue=id;so.FindProperty("displayName").stringValue=Names[n-1];
                so.FindProperty("itemNumber").intValue=n;so.FindProperty("unlockedByDefault").boolValue=Starters.Contains(n);
                so.FindProperty("buildTags").intValue=(int)Tags(n);so.FindProperty("requirements").intValue=(int)Requirements(n);
                if(so.FindProperty("unlockPrice").intValue==0)so.FindProperty("unlockPrice").intValue=80+20*((n-1)%5);
                var ranks=Ranks(n);var array=so.FindProperty("ranks");array.arraySize=3;
                for(int i=0;i<3;i++)
                {
                    var p=array.GetArrayElementAtIndex(i);var r=ranks[i];p.FindPropertyRelative("amount").floatValue=r.amount;
                    p.FindPropertyRelative("every").intValue=r.every;p.FindPropertyRelative("cooldown").floatValue=r.cooldown;
                    p.FindPropertyRelative("duration").floatValue=r.duration;p.FindPropertyRelative("auxiliary").floatValue=r.auxiliary;
                }
                string iconPath="Assets/Scenes/DigAssets_VerySmallSquares/cons/Icon31_"+n.ToString("D2")+".png";
                var icon=AssetDatabase.LoadAllAssetsAtPath(iconPath).OfType<Sprite>().FirstOrDefault();
                if(icon==null)throw new InvalidOperationException("Missing icon "+iconPath);
                so.FindProperty("icon").objectReferenceValue=icon;so.FindProperty("description").stringValue=RunItemDescriptions.Describe(n,ranks[0]);
                so.FindProperty("runItemsSetupVersion").intValue=1;so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(item);
            }
            if(so.FindProperty("runItemsSetupVersion").intValue<2)
            {
                so.FindProperty("category").intValue=(int)Category(n);
                if(n==24||n==27)so.FindProperty("requirements").intValue|=(int)ItemRequirement.Health;
                so.FindProperty("runItemsSetupVersion").intValue=2;so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(item);
            }
            definitions.Add(item);
        }
        definitions.Add(JammerAntennaSetup.PrepareDefinition());
        for(int i=0;i<catalog.Count;i++){var old=catalog.Get(i);if(old!=null&&!definitions.Contains(old))definitions.Add(old);}
        var serialized=new SerializedObject(catalog);var list=serialized.FindProperty("artifacts");list.arraySize=definitions.Count;
        for(int i=0;i<definitions.Count;i++)list.GetArrayElementAtIndex(i).objectReferenceValue=definitions[i];serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);PassiveModulesSetup.ConfigureCatalog(catalog);return catalog;
    }
    private static void Ref(Object o,string key,Object value){var s=new SerializedObject(o);s.FindProperty(key).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    [MenuItem("Tools/Drill/Set Up Run Items")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode before setup.");
        var scene=EditorSceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/DrillGame.unity")throw new InvalidOperationException("Open DrillGame first.");
        var player=Object.FindFirstObjectByType<PlayerSystem>();var economy=Object.FindFirstObjectByType<RockEconomy>();var grid=Object.FindFirstObjectByType<RockGridSpawner>();
        if(player==null||economy==null||grid==null)throw new InvalidOperationException("Player, economy and grid are required.");
        var catalog=PrepareCatalog();Ref(economy,"artifacts",catalog);
        bool first=player.GetComponent<RunItemController>()==null;
        var items=player.GetComponent<RunItemController>()??player.gameObject.AddComponent<RunItemController>();
        var pause=player.GetComponent<RunPauseController>()??player.gameObject.AddComponent<RunPauseController>();
        var draft=player.GetComponent<RunItemDraft>()??player.gameObject.AddComponent<RunItemDraft>();
        Ref(items,"player",player);Ref(items,"grid",grid);Ref(items,"economy",economy);Ref(items,"rockEffects",player.GetComponent<PlayerRockEffects>());
        var hubView=Object.FindFirstObjectByType<HubView>();
        if(hubView!=null)
        {
            var pilot=new SerializedObject(hubView).FindProperty("pilot").objectReferenceValue as PilotDefinition;Ref(items,"pilot",pilot);
            if(first&&pilot!=null){var p=new SerializedObject(pilot);p.FindProperty("hasDashPanels").boolValue=true;p.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(pilot);}
        }
        Ref(draft,"items",items);Ref(draft,"movement",player.GetComponent<PlayerMovement>());Ref(draft,"hub",player.GetComponent<HubController>());Ref(draft,"pause",pause);
        font=DrillUiFont.Load();var ui=Object.FindFirstObjectByType<UIPlayer>();var canvas=ui.GetComponentInParent<Canvas>();
        var uiSO=new SerializedObject(ui);var hearts=uiSO.FindProperty("healthIcons");int oldHeartCount=hearts.arraySize;
        int requiredHearts=PlayerSystem.MaxHealthValue+Mathf.CeilToInt(catalog.Find(Id(13)).Rank(3).amount);
        if(oldHeartCount>0&&oldHeartCount<requiredHearts)
        {
            var template=hearts.GetArrayElementAtIndex(0).objectReferenceValue as Image;hearts.arraySize=requiredHearts;
            for(int i=oldHeartCount;i<requiredHearts;i++)
            {var heart=Object.Instantiate(template,template.transform.parent,false);heart.name="Heart "+(i+1);heart.gameObject.SetActive(false);hearts.GetArrayElementAtIndex(i).objectReferenceValue=heart;}
            uiSO.ApplyModifiedPropertiesWithoutUndo();
        }
        var existing=canvas.transform.Find("Run Items UI");RunItemView view;
        if(existing==null)view=BuildUI(canvas.transform);else view=existing.GetComponent<RunItemView>();
        Ref(draft,"view",view);
        var crusher=Object.FindFirstObjectByType<RockCrusherView>(FindObjectsInactive.Include);
        if(crusher!=null)
        {
            var crusherSO=new SerializedObject(crusher);var earned=crusherSO.FindProperty("earnedLabel").objectReferenceValue as TMP_Text;
            if(earned!=null&&crusherSO.FindProperty("bonusLabel").objectReferenceValue==null)
            {
                var bonus=Text("Item Bonuses",earned.transform.parent.parent,new Vector2(208,14),new Vector2(0,-85),7,new Color32(149,199,210,255));
                Ref(crusher,"bonusLabel",bonus);
            }
        }
        if(first)
        {
            // Initial cadence only. Re-running setup preserves inspector balancing.
            var p=new SerializedObject(player);p.FindProperty("startingExperienceRequirement").intValue=20;p.FindProperty("experienceRequirementGrowth").intValue=10;p.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Debug.Log("Run items ready: 41 definitions, six slots, ranked items and stacking antenna, draft and HUD.");
    }
    private static RectTransform Rect(string name,Transform parent,Vector2 size,Vector2 position)
    {var go=new GameObject(name,typeof(RectTransform));var r=(RectTransform)go.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=size;r.anchoredPosition=position;return r;}
    private static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    private static HubPanelGraphic Panel(RectTransform r,HubPanelGraphic.PanelStyle style)
    {var p=r.gameObject.AddComponent<HubPanelGraphic>();p.Style=style;p.raycastTarget=false;return p;}
    private static TMP_Text Text(string name,Transform parent,Vector2 size,Vector2 pos,float fontSize,Color color)
    {
        var r=Rect(name,parent,size,pos);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.fontSize=fontSize;t.color=color;
        t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;t.enableWordWrapping=true;t.margin=Vector4.zero;return t;
    }
    private static Button Button(string name,Transform parent,Vector2 size,Vector2 pos,string label)
    {
        var r=Rect(name,parent,size,pos);var g=Panel(r,HubPanelGraphic.PanelStyle.Primary);g.raycastTarget=true;
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=g;var t=Text("Label",r,size-Vector2.one*8,Vector2.zero,11,new Color32(17,27,41,255));t.text=label;return b;
    }
    private static RunItemView BuildUI(Transform parent)
    {
        Color light=new Color32(209,230,237,255),gold=new Color32(255,185,55,255),muted=new Color32(120,171,191,255);
        var root=Rect("Run Items UI",parent,Vector2.zero,Vector2.zero);Stretch(root);var canvas=root.gameObject.AddComponent<Canvas>();canvas.overrideSorting=true;canvas.sortingOrder=80;root.gameObject.AddComponent<GraphicRaycaster>();
        var view=root.gameObject.AddComponent<RunItemView>();
        var hud=Rect("Six Items",root,new Vector2(64,360),new Vector2(-24,0));hud.anchorMin=hud.anchorMax=hud.pivot=new Vector2(1,.5f);Panel(hud,HubPanelGraphic.PanelStyle.Panel);
        var viewSO=new SerializedObject(view);var hudSlots=viewSO.FindProperty("slots");hudSlots.arraySize=6;
        for(int i=0;i<6;i++)
        {
            var slot=Rect("Slot "+(i+1),hud,new Vector2(48,50),new Vector2(0,(2.5f-i)*56));var frame=Panel(slot,HubPanelGraphic.PanelStyle.Brackets);frame.SetPopulated(false);
            var iconRect=Rect("Icon",slot,new Vector2(30,30),new Vector2(0,4));var icon=iconRect.gameObject.AddComponent<Image>();icon.preserveAspect=true;icon.raycastTarget=false;icon.enabled=false;
            var rank=Text("Rank",slot,new Vector2(20,12),new Vector2(-12,-17),9,gold);var status=Text("Status",slot,new Vector2(26,12),new Vector2(12,-17),8,light);
            var p=hudSlots.GetArrayElementAtIndex(i);p.FindPropertyRelative("icon").objectReferenceValue=icon;p.FindPropertyRelative("rank").objectReferenceValue=rank;p.FindPropertyRelative("status").objectReferenceValue=status;p.FindPropertyRelative("frame").objectReferenceValue=frame;
        }
        var modal=Rect("Item Choice",root,Vector2.zero,Vector2.zero);Stretch(modal);var shade=modal.gameObject.AddComponent<Image>();shade.color=new Color32(3,9,19,244);shade.raycastTarget=true;
        var design=Rect("Console",modal,new Vector2(360,600),Vector2.zero);Panel(design,HubPanelGraphic.PanelStyle.Panel);
        var title=Text("Title",design,new Vector2(328,24),new Vector2(0,272),16,gold);title.text="ВЫБЕРИТЕ ПРЕДМЕТ";
        var hint=Text("Hint",design,new Vector2(328,20),new Vector2(0,248),9,muted);
        var cards=viewSO.FindProperty("cards");cards.arraySize=3;
        for(int i=0;i<3;i++)
        {
            var card=Rect("Choice "+(i+1),design,new Vector2(328,140),new Vector2(0,150-i*150));var face=Panel(card,HubPanelGraphic.PanelStyle.Inset);face.raycastTarget=true;
            var button=card.gameObject.AddComponent<Button>();button.targetGraphic=face;
            var icon=Rect("Icon",card,new Vector2(36,36),new Vector2(-136,42)).gameObject.AddComponent<Image>();icon.preserveAspect=true;icon.raycastTarget=false;
            var name=Text("Name",card,new Vector2(250,27),new Vector2(23,50),13,gold);name.enableAutoSizing=true;name.fontSizeMin=10;name.fontSizeMax=13;
            var rank=Text("Rank",card,new Vector2(250,16),new Vector2(23,29),9,light);
            var description=Text("Description",card,new Vector2(304,64),new Vector2(0,-6),11,light);description.enableAutoSizing=true;description.fontSizeMin=7;description.fontSizeMax=11;
            var tags=Text("Build",card,new Vector2(304,14),new Vector2(0,-57),8,muted);
            var p=cards.GetArrayElementAtIndex(i);p.FindPropertyRelative("root").objectReferenceValue=card;p.FindPropertyRelative("button").objectReferenceValue=button;p.FindPropertyRelative("icon").objectReferenceValue=icon;
            p.FindPropertyRelative("title").objectReferenceValue=name;p.FindPropertyRelative("rank").objectReferenceValue=rank;p.FindPropertyRelative("description").objectReferenceValue=description;p.FindPropertyRelative("tags").objectReferenceValue=tags;
        }
        var reroll=Button("Reroll",design,new Vector2(150,32),new Vector2(-82,-270),"ОБНОВИТЬ: 2");var skip=Button("Skip",design,new Vector2(150,32),new Vector2(82,-270),"ПРОПУСТИТЬ");
        viewSO.ApplyModifiedPropertiesWithoutUndo();Ref(view,"modal",modal.gameObject);Ref(view,"design",design);Ref(view,"hud",hud);Ref(view,"title",title);Ref(view,"hint",hint);Ref(view,"reroll",reroll);Ref(view,"skip",skip);Ref(view,"rerollLabel",reroll.GetComponentInChildren<TMP_Text>());
        modal.gameObject.SetActive(false);hud.gameObject.SetActive(false);return view;
    }
}
