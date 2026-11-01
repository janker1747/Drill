using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class KatokBonusesSetup
{
    public const string ConfigPath="Assets/Prefabs/DrillGame/Katok Bonuses.asset";
    const string Atlas="Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/DigAssets_Sheet-export.png";
    static TMP_FontAsset font;
    static Sprite[] sprites;
    static Sprite Sprite(int id)=>sprites.First(s=>s.name=="DigAssets_Sheet-export_"+id);
    static void Ref(Object owner,string field,Object value){var s=new SerializedObject(owner);s.FindProperty(field).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    static T Ensure<T>(GameObject go)where T:Component=>go.GetComponent<T>()??go.AddComponent<T>();
    public static string Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var player=Object.FindFirstObjectByType<PlayerSystem>();var chaser=Object.FindFirstObjectByType<ChazerController>();
        if(player==null||chaser==null)throw new InvalidOperationException("DrillGame scene required.");
        sprites=AssetDatabase.LoadAllAssetsAtPath(Atlas).OfType<Sprite>().ToArray();font=DrillUiFont.Load();
        var config=AssetDatabase.LoadAssetAtPath<KatokBonusCatalog>(ConfigPath);
        if(config==null)
        {
            config=ScriptableObject.CreateInstance<KatokBonusCatalog>();
            string[] names={"Разогнанный двигатель","Реактивный ускоритель","Ледышка","Смолёт","Разрядник","Перегрев","Маячок","Ударная ракета"};
            int[] icons={0,431,371,343,342,402,401,401};
            Color[] colors={new Color32(60,220,245,255),new Color32(255,161,32,255),new Color32(85,221,255,255),new Color32(112,230,66,255),new Color32(173,187,220,255),new Color32(255,152,30,255),new Color32(246,54,150,255),new Color32(255,60,45,255)};
            float[] normal={.1f,.35f,0,.25f,1,.3f,.25f,1},strong={.2f,.35f,0,.4f,2,.5f,.25f,2};
            float[] duration={0,1.5f,.4f,2,0,3,3,0},strongDuration={0,2.5f,.7f,3,0,4,5,0};
            for(int i=0;i<8;i++)config.entries[i]=new KatokBonusCatalog.Entry{kind=(KatokBonusKind)i,title=names[i],icon=Sprite(icons[i]),color=colors[i],normalPower=normal[i],strongPower=strong[i],normalDuration=duration[i],strongDuration=strongDuration[i]};
            var bodyRenderer=new SerializedObject(chaser.GetComponent<KatokAnimation>()).FindProperty("body").objectReferenceValue as SpriteRenderer;
            if(bodyRenderer!=null)config.entries[0].icon=bodyRenderer.sprite;
            config.exhaustFrames=sprites.Where(s=>s.rect.y==96&&s.rect.x>=128&&s.rect.x<=400&&s.rect.height==32).OrderBy(s=>s.rect.x).ToArray();
            AssetDatabase.CreateAsset(config,ConfigPath);
        }
        var status=Ensure<PlayerPursuitStatus>(player.gameObject);
        var bonuses=Ensure<KatokRunBonuses>(chaser.gameObject);
        Ref(status,"player",player);Ref(status,"movement",player.GetComponent<PlayerMovement>());Ref(status,"catalog",config);Ref(status,"source",bonuses);
        Ref(bonuses,"catalog",config);Ref(bonuses,"controller",chaser);Ref(bonuses,"player",player);Ref(bonuses,"movement",player.GetComponent<PlayerMovement>());
        Ref(bonuses,"statuses",status);Ref(bonuses,"pause",player.GetComponent<RunPauseController>());Ref(bonuses,"gameCamera",Camera.main);
        const string materialPath="Assets/Art/Katok/Bonus-VFX.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(material==null)
        {
            var shader=Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")??Shader.Find("Sprites/Default");
            material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);
        }
        var previous=GameObject.Find("Katok Bonus VFX");if(previous!=null)Object.DestroyImmediate(previous);
        var world=new GameObject("Katok Bonus VFX");
        var body=player.GetComponentsInChildren<SpriteRenderer>().First(r=>r.sprite!=null);
        SpriteRenderer Part(string name,float scale)
        {
            var go=new GameObject(name);go.transform.SetParent(world.transform,false);go.transform.localScale=Vector3.one*scale;
            var r=go.AddComponent<SpriteRenderer>();r.sharedMaterial=material;r.sortingLayerID=body.sortingLayerID;r.sortingOrder=202;r.enabled=false;return r;
        }
        LineRenderer Line(string name)
        {
            var go=new GameObject(name);go.transform.SetParent(world.transform,false);var line=go.AddComponent<LineRenderer>();
            line.sharedMaterial=material;line.sortingLayerID=body.sortingLayerID;line.sortingOrder=203;line.useWorldSpace=true;
            line.positionCount=5;line.startWidth=line.endWidth=.07f;line.numCapVertices=0;line.numCornerVertices=0;line.enabled=false;return line;
        }
        Ref(bonuses,"rocket",Part("Rocket",1.5f));Ref(bonuses,"rocketExhaust",Part("Rocket exhaust",.55f));
        Ref(bonuses,"warningIcon",Part("Launch warning",1));Ref(bonuses,"turboExhaust",Part("Turbo exhaust",.85f));
        Ref(bonuses,"targetOutline",Line("Fixed target warning"));Ref(bonuses,"targetCountdown",Line("Landing countdown"));Ref(bonuses,"impactOutline",Line("Rocket impact"));Ref(status,"statusOutline",Line("Player status"));
        var canvas=Object.FindFirstObjectByType<UIPlayer>().GetComponent<Canvas>();
        var old=canvas.transform.Find("Katok Slots HUD");if(old!=null)Object.DestroyImmediate(old.gameObject);
        var root=Rect("Katok Slots HUD",canvas.transform,Vector2.zero,Vector2.zero);
        root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
        var view=root.gameObject.AddComponent<KatokReelsView>();Ref(view,"source",bonuses);Ref(view,"statuses",status);
        var cabinet=Rect("Reel Cabinet",root,Vector2.zero,new Vector2(76,248));Panel(cabinet,HubPanelGraphic.PanelStyle.Panel);Ref(view,"cabinet",cabinet);
        for(int i=0;i<4;i++)
        {
            foreach(int sign in new[]{-1,1})
            {
                var light=Rect("Cyan rail",cabinet,new Vector2(sign*34,85-i*48),new Vector2(2,18));Image(light,new Color32(30,217,245,255));
                var bolt=Rect("Cabinet bolt",cabinet,new Vector2(sign*29,i<2?119-i*7:-112-(i-2)*7),new Vector2(3,3));Image(bolt,new Color32(149,173,193,255));
            }
        }
        var header=Rect("Katok header",cabinet,new Vector2(0,112),new Vector2(62,17));Panel(header,HubPanelGraphic.PanelStyle.Badge);Label("Label",header,"КАТОК",11,Vector2.zero,new Vector2(58,15));
        var so=new SerializedObject(view);var reels=so.FindProperty("reels");reels.arraySize=3;
        for(int i=0;i<3;i++)
        {
            var frame=Rect("Reel "+(i+1),cabinet,new Vector2(-2,70-i*58),new Vector2(56,54));Panel(frame,HubPanelGraphic.PanelStyle.Inset);
            var viewport=Rect("Stationary mask",frame,Vector2.zero,new Vector2(48,48));viewport.gameObject.AddComponent<RectMask2D>();
            var reel=reels.GetArrayElementAtIndex(i);reel.FindPropertyRelative("window").objectReferenceValue=viewport;
            var symbols=reel.FindPropertyRelative("symbols");symbols.arraySize=3;
            for(int j=0;j<3;j++)
            {
                var symbol=Rect("Moving symbol "+j,viewport,new Vector2(0,(j-1)*40),new Vector2(40,40));
                var image=Image(symbol,Color.white);image.preserveAspect=true;image.sprite=config.entries[(i*2+j)%7].icon;
                symbols.GetArrayElementAtIndex(j).objectReferenceValue=image;
            }
            var lamp=Rect("Match lamp",cabinet,new Vector2(30,70-i*58),new Vector2(4,8));
            reel.FindPropertyRelative("lamp").objectReferenceValue=Image(lamp,new Color32(52,67,81,255));
            if(i<2)Label("Reel arrow",cabinet,"▼",7,new Vector2(0,40-i*58),new Vector2(12,7)).color=new Color32(50,225,255,255);
        }
        var footer=Rect("Next milestone",cabinet,new Vector2(0,-85),new Vector2(62,16));Panel(footer,HubPanelGraphic.PanelStyle.Badge);
        so.ApplyModifiedPropertiesWithoutUndo();
        var counter=Label("Distance",footer,Mathf.RoundToInt(config.MilestoneAt(0))+" М",9,Vector2.zero,new Vector2(58,14));Ref(view,"counter",counter);
        so.Update();var badges=so.FindProperty("badges");badges.arraySize=8;
        for(int i=0;i<8;i++)
        {
            var cell=Rect("Bonus "+(i+1),cabinet,new Vector2(-25+i%4*17,-103-i/4*14),new Vector2(16,13));
            var frame=Panel(cell,HubPanelGraphic.PanelStyle.Inset);frame.raycastTarget=true;
            var button=cell.gameObject.AddComponent<Button>();button.targetGraphic=frame;button.transition=Selectable.Transition.None;
            var icon=Image(Rect("Icon",cell,new Vector2(-2,0),new Vector2(10,10)),Color.white);icon.sprite=config.entries[i].icon;icon.preserveAspect=true;
            var rank=Label("Rank",cell,"",5,new Vector2(5,-2),new Vector2(7,8));
            var b=badges.GetArrayElementAtIndex(i);b.FindPropertyRelative("button").objectReferenceValue=button;b.FindPropertyRelative("icon").objectReferenceValue=icon;b.FindPropertyRelative("rank").objectReferenceValue=rank;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        Ref(view,"statusText",Label("Negative effects",cabinet,"",8,new Vector2(0,-144),new Vector2(76,40)));
        var tooltip=Rect("Bonus explanation",cabinet,new Vector2(80,0),new Vector2(184,88));Panel(tooltip,HubPanelGraphic.PanelStyle.Panel);
        Ref(view,"tooltip",tooltip);Ref(view,"tooltipTitle",Label("Title",tooltip,"",11,new Vector2(0,27),new Vector2(168,22)));
        var description=Label("Description",tooltip,"",10,new Vector2(0,-10),new Vector2(168,48));description.alignment=TextAlignmentOptions.TopLeft;Ref(view,"tooltipDescription",description);
        tooltip.gameObject.SetActive(false);view.Layout();cabinet.gameObject.SetActive(false);
        EditorUtility.SetDirty(config);EditorSceneManager.MarkSceneDirty(player.gameObject.scene);EditorSceneManager.SaveScene(player.gameObject.scene);AssetDatabase.SaveAssets();
        return "Seven Katok bonuses, original sheet rockets, preallocated VFX and responsive three-reel HUD saved.";
    }
    static RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);MenuViewport.Pin(r,Vector2.one*.5f,Vector2.one*.5f,position,size);return r;}
    static HubPanelGraphic Panel(RectTransform r,HubPanelGraphic.PanelStyle style)
    {var g=r.gameObject.AddComponent<HubPanelGraphic>();g.Style=style;g.raycastTarget=false;return g;}
    static Image Image(RectTransform r,Color color)
    {var im=r.gameObject.AddComponent<Image>();im.color=color;im.raycastTarget=false;return im;}
    static TMP_Text Label(string name,Transform parent,string value,float max,Vector2 position,Vector2 size)
    {
        var r=Rect(name,parent,position,size);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=value;
        t.fontSize=max;t.enableAutoSizing=true;t.fontSizeMax=max;t.fontSizeMin=Mathf.Max(5,max*.65f);t.alignment=TextAlignmentOptions.Center;
        t.color=new Color32(220,241,250,255);t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Ellipsis;t.raycastTarget=false;return t;
    }

    public static string UpgradeLandingMarker()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Run outside Play Mode.");
        var bonuses=Object.FindFirstObjectByType<KatokRunBonuses>();var so=new SerializedObject(bonuses);
        var reference=so.FindProperty("targetCountdown");var line=reference.objectReferenceValue as LineRenderer;
        if(line==null)
        {
            var original=(LineRenderer)so.FindProperty("targetOutline").objectReferenceValue;
            var go=new GameObject("Landing countdown");go.transform.SetParent(original.transform.parent,false);
            line=go.AddComponent<LineRenderer>();line.sharedMaterial=original.sharedMaterial;
            line.sortingLayerID=original.sortingLayerID;line.sortingOrder=original.sortingOrder;
            line.useWorldSpace=true;line.positionCount=5;line.numCapVertices=line.numCornerVertices=0;
            line.startWidth=line.endWidth=.055f;line.enabled=false;
            reference.objectReferenceValue=line;so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.MarkSceneDirty(bonuses.gameObject.scene);EditorSceneManager.SaveScene(bonuses.gameObject.scene);AssetDatabase.SaveAssets();
        return "Landing countdown bound; existing HUD and menus retained.";
    }
}
