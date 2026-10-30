using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class PauseSettingsSetup
{
    private static TMP_FontAsset font;
    private static readonly Color Light=new Color32(218,241,255,255);
    [MenuItem("Tools/Drill/Build Pause Settings UI")]
    public static void Build()
    {
        var ui=Object.FindFirstObjectByType<UIPlayer>();
        if(ui==null)throw new System.InvalidOperationException("Player UI missing");
        if(ui.transform.Find("Pause Settings UI")!=null)throw new System.InvalidOperationException("Pause Settings UI already exists");
        font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/PixeloidSans-Bold SDF.asset");
        var root=Rect("Pause Settings UI",ui.transform);Stretch(root);
        var canvas=root.gameObject.AddComponent<Canvas>();canvas.overrideSorting=true;canvas.sortingOrder=120;
        root.gameObject.AddComponent<GraphicRaycaster>();
        var controller=root.gameObject.AddComponent<PauseSettingsMenu>();
        var open=Button("Open pause settings",root,"",HubPanelGraphic.PanelStyle.Panel,out _);
        var bar1=Image("Pause bar left",open.transform,new Color32(3,11,22,255));bar1.raycastTarget=false;bar1.rectTransform.anchorMin=new Vector2(.29f,.25f);bar1.rectTransform.anchorMax=new Vector2(.43f,.75f);bar1.rectTransform.offsetMin=bar1.rectTransform.offsetMax=Vector2.zero;
        var bar2=Image("Pause bar right",open.transform,new Color32(3,11,22,255));bar2.raycastTarget=false;bar2.rectTransform.anchorMin=new Vector2(.57f,.25f);bar2.rectTransform.anchorMax=new Vector2(.71f,.75f);bar2.rectTransform.offsetMin=bar2.rectTransform.offsetMax=Vector2.zero;
        var overlay=Image("Overlay",root,new Color(0,0.015f,0.03f,.82f));Stretch(overlay.rectTransform);overlay.raycastTarget=true;
        var design=Rect("Monitor",overlay.transform);design.sizeDelta=new Vector2(480,430);
        var screen=Image("Screen",design,new Color32(3,20,39,255));Stretch(screen.rectTransform);screen.rectTransform.offsetMin=new Vector2(10,10);screen.rectTransform.offsetMax=new Vector2(-10,-10);
        var bezel=Image("Bezel",design,Color.white);Stretch(bezel.rectTransform);bezel.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Workstation/Layers-v2/Monitor-Frame.png");
        if(bezel.sprite==null)throw new System.InvalidOperationException("Monitor frame not found");bezel.type=UnityEngine.UI.Image.Type.Sliced;bezel.pixelsPerUnitMultiplier=10;bezel.raycastTarget=false;
        var pausePage=Rect("Pause page",design);Stretch(pausePage);
        Text("Title",pausePage,"ПАУЗА",42,new Vector2(0,115),new Vector2(380,65),out _);
        var resume=Button("Resume",pausePage,"ПРОДОЛЖИТЬ",HubPanelGraphic.PanelStyle.Primary,out var resumeLabel);
        resume.GetComponent<RectTransform>().anchoredPosition=new Vector2(0,15);resume.GetComponent<RectTransform>().sizeDelta=new Vector2(360,66);resumeLabel.fontSize=27;
        var settings=Button("Settings",pausePage,"НАСТРОЙКИ",HubPanelGraphic.PanelStyle.Panel,out var settingsLabel);
        settings.GetComponent<RectTransform>().anchoredPosition=new Vector2(0,-75);settings.GetComponent<RectTransform>().sizeDelta=new Vector2(360,66);settingsLabel.fontSize=27;
        var settingsPage=Rect("Settings page",design);Stretch(settingsPage);
        Text("Title",settingsPage,"НАСТРОЙКИ",34,new Vector2(0,145),new Vector2(390,55),out _);
        Text("Music label",settingsPage,"МУЗЫКА",23,new Vector2(-105,87),new Vector2(190,38),out var musicLabel);musicLabel.alignment=TextAlignmentOptions.Left;
        Text("Music value",settingsPage,"100%",22,new Vector2(165,87),new Vector2(90,38),out var musicValue);musicValue.alignment=TextAlignmentOptions.Right;
        var music=Slider("Music slider",settingsPage,new Vector2(0,48));
        Text("Effects label",settingsPage,"ЭФФЕКТЫ",23,new Vector2(-105,-4),new Vector2(190,38),out var effectsLabel);effectsLabel.alignment=TextAlignmentOptions.Left;
        Text("Effects value",settingsPage,"100%",22,new Vector2(165,-4),new Vector2(90,38),out var effectsValue);effectsValue.alignment=TextAlignmentOptions.Right;
        var effects=Slider("Effects slider",settingsPage,new Vector2(0,-43));
        var back=Button("Back",settingsPage,"НАЗАД",HubPanelGraphic.PanelStyle.Panel,out var backLabel);
        back.GetComponent<RectTransform>().anchoredPosition=new Vector2(0,-145);back.GetComponent<RectTransform>().sizeDelta=new Vector2(360,58);backLabel.fontSize=23;
        overlay.gameObject.SetActive(false);
        var so=new SerializedObject(controller);
        Set(so,"overlay",overlay.gameObject);Set(so,"pausePage",pausePage.gameObject);Set(so,"settingsPage",settingsPage.gameObject);Set(so,"design",design);Set(so,"openRect",open.transform);Set(so,"openButton",open);Set(so,"resumeButton",resume);Set(so,"settingsButton",settings);Set(so,"backButton",back);
        Set(so,"musicSlider",music);Set(so,"effectsSlider",effects);Set(so,"musicValue",musicValue);Set(so,"effectsValue",effectsValue);so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);EditorSceneManager.SaveScene(ui.gameObject.scene);
    }
    private static void Set(SerializedObject o,string n,Object v)=>o.FindProperty(n).objectReferenceValue=v;
    private static RectTransform Rect(string name,Transform parent)
    {var go=new GameObject(name,typeof(RectTransform));go.layer=5;var r=(RectTransform)go.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.sizeDelta=new Vector2(100,40);return r;}
    private static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    private static Image Image(string name,Transform parent,Color color){var r=Rect(name,parent);var i=r.gameObject.AddComponent<Image>();i.color=color;return i;}
    private static void Text(string name,Transform parent,string content,float size,Vector2 pos,Vector2 dimensions,out TMP_Text result)
    {var r=Rect(name,parent);r.anchoredPosition=pos;r.sizeDelta=dimensions;var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=content;t.fontSize=size;t.color=Light;t.alignment=TextAlignmentOptions.Center;t.enableAutoSizing=true;t.fontSizeMin=12;t.fontSizeMax=size;t.raycastTarget=false;result=t;}
    private static Button Button(string name,Transform parent,string label,HubPanelGraphic.PanelStyle style,out TMP_Text text)
    {var r=Rect(name,parent);var g=r.gameObject.AddComponent<CrusherPixelPanel>();g.ConsoleTheme=true;g.Style=CrusherPixelPanel.PanelStyle.Button;var serialized=new SerializedObject(g);serialized.FindProperty("consoleOrange").boolValue=style==HubPanelGraphic.PanelStyle.Primary;serialized.ApplyModifiedPropertiesWithoutUndo();var b=r.gameObject.AddComponent<Button>();b.targetGraphic=g;Text("Label",r,label,28,Vector2.zero,new Vector2(300,44),out text);text.color=new Color32(3,11,22,255);Stretch(text.rectTransform);return b;}
    private static Slider Slider(string name,Transform parent,Vector2 position)
    {
        var r=Rect(name,parent);r.anchoredPosition=position;r.sizeDelta=new Vector2(360,30);
        var bg=Image("Track",r,new Color32(18,48,70,255));bg.rectTransform.anchorMin=new Vector2(0,0);bg.rectTransform.anchorMax=Vector2.one;bg.rectTransform.sizeDelta=Vector2.zero;bg.raycastTarget=true;
        var area=Rect("Fill Area",r);area.anchorMin=new Vector2(0,.5f);area.anchorMax=new Vector2(1,.5f);area.sizeDelta=new Vector2(-18,12);
        var fill=Image("Fill",area,new Color32(245,146,14,255));Stretch(fill.rectTransform);fill.raycastTarget=false;
        var handles=Rect("Handle Area",r);handles.anchorMin=Vector2.zero;handles.anchorMax=Vector2.one;handles.sizeDelta=new Vector2(-18,0);
        var handle=Image("Handle",handles,new Color32(255,171,37,255));handle.rectTransform.sizeDelta=new Vector2(18,28);
        var slider=r.gameObject.AddComponent<Slider>();slider.targetGraphic=handle;slider.fillRect=fill.rectTransform;slider.handleRect=handle.rectTransform;slider.minValue=0;slider.maxValue=1;slider.value=1;
        return slider;
    }
}
