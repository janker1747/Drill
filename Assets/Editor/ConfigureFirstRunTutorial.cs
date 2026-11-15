using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class ConfigureFirstRunTutorial
{
    private static TMP_FontAsset font;
    public static string Setup()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/DrillGame.unity"||scene.isDirty)throw new InvalidOperationException("Open the saved game scene first.");
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>(FindObjectsInactive.Include);
        var oldHud=UnityEngine.Object.FindFirstObjectByType<RockEffectsHud>(FindObjectsInactive.Include);
        var oldLabel=new SerializedObject(oldHud).FindProperty("label").objectReferenceValue as TMP_Text;
        if(player==null||oldLabel==null||!(oldLabel.transform.parent is RectTransform host))throw new InvalidOperationException("Player canvas not found.");
        font=oldLabel.font;
        var root=host.Find("First Run Tutorial");
        FirstRunTutorialView view;
        if(root==null)
        {
            var obj=new GameObject("First Run Tutorial",typeof(RectTransform),typeof(FirstRunTutorialView));
            var rt=(RectTransform)obj.transform;rt.SetParent(host,false);rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;
            view=obj.GetComponent<FirstRunTutorialView>();
            var panelObj=new GameObject("Tutorial Panel",typeof(RectTransform),typeof(CanvasRenderer),typeof(HubPanelGraphic));
            var panel=(RectTransform)panelObj.transform;panel.SetParent(rt,false);panelObj.GetComponent<HubPanelGraphic>().Style=HubPanelGraphic.PanelStyle.Panel;panelObj.GetComponent<HubPanelGraphic>().raycastTarget=false;
            var title=Text(panel,"Title",36,TextAlignmentOptions.Center);Position(title.rectTransform,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-25),new Vector2(650,48));
            var body=Text(panel,"Explanation",27,TextAlignmentOptions.Center);body.textWrappingMode=TextWrappingModes.Normal;Position(body.rectTransform,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-84),new Vector2(650,112));
            var imageObj=new GameObject("Instruction illustration",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            var image=imageObj.GetComponent<Image>();image.raycastTarget=false;image.preserveAspect=true;
            var imageRect=image.rectTransform;imageRect.SetParent(panel,false);Position(imageRect,new Vector2(1,1),new Vector2(1,1),new Vector2(-32,-80),new Vector2(120,110));imageObj.SetActive(false);
            var skip=MakeButton(panel,"Skip tutorial",false,new Vector2(-180,24),out var skipText);
            var next=MakeButton(panel,"Continue",true,new Vector2(180,24),out var nextText);
            var vs=new SerializedObject(view);vs.FindProperty("panel").objectReferenceValue=panel;vs.FindProperty("title").objectReferenceValue=title;
            vs.FindProperty("body").objectReferenceValue=body;vs.FindProperty("primaryLabel").objectReferenceValue=nextText;vs.FindProperty("skipLabel").objectReferenceValue=skipText;
            vs.FindProperty("primaryButton").objectReferenceValue=next;vs.FindProperty("skipButton").objectReferenceValue=skip;vs.FindProperty("illustration").objectReferenceValue=image;
            vs.ApplyModifiedPropertiesWithoutUndo();panel.gameObject.SetActive(false);
        }
        else view=root.GetComponent<FirstRunTutorialView>();
        var tutorial=player.GetComponent<FirstRunTutorial>();if(tutorial==null)tutorial=player.gameObject.AddComponent<FirstRunTutorial>();
        var ts=new SerializedObject(tutorial);ts.FindProperty("view").objectReferenceValue=view;
        var chaser=UnityEngine.Object.FindFirstObjectByType<ChazerController>(FindObjectsInactive.Include);Sprite chaserSprite=null;
        if(chaser!=null)foreach(var r in chaser.GetComponentsInChildren<SpriteRenderer>(true))if(r.sprite!=null){chaserSprite=r.sprite;break;}
        ts.FindProperty("pursuerIllustration").objectReferenceValue=chaserSprite;
        var bonuses=UnityEngine.Object.FindFirstObjectByType<KatokRunBonuses>(FindObjectsInactive.Include);
        if(bonuses!=null&&bonuses.Catalog!=null)ts.FindProperty("rocketIllustration").objectReferenceValue=bonuses.Catalog.Get(KatokBonusKind.Ice).icon;
        var mines=UnityEngine.Object.FindFirstObjectByType<RockMines>(FindObjectsInactive.Include);
        if(mines!=null){var mineSettings=new SerializedObject(mines);mineSettings.FindProperty("unlockDepth").floatValue=2500f;var sprites=mineSettings.FindProperty("mineSprites");if(sprites.arraySize>0)ts.FindProperty("beaconIllustration").objectReferenceValue=sprites.GetArrayElementAtIndex(0).objectReferenceValue;if(sprites.arraySize>1)ts.FindProperty("otherMineIllustration").objectReferenceValue=sprites.GetArrayElementAtIndex(1).objectReferenceValue;mineSettings.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(mines);}
        var battery=player.GetComponent<EnergyBatteryPowerup>();if(battery!=null)ts.FindProperty("batteryIllustration").objectReferenceValue=new SerializedObject(battery).FindProperty("batterySprite").objectReferenceValue;
        ts.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(tutorial);EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        return "First-run tutorial configured on the player canvas; control illustration slots remain empty.";
    }
    private static TextMeshProUGUI Text(Transform parent,string name,float size,TextAlignmentOptions alignment)
    {
        var obj=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));obj.transform.SetParent(parent,false);
        var text=obj.GetComponent<TextMeshProUGUI>();if(font!=null)text.font=font;text.fontSize=size;text.fontSizeMax=size;text.fontSizeMin=size*.65f;text.enableAutoSizing=true;
        text.alignment=alignment;text.color=new Color32(222,242,255,255);text.raycastTarget=false;text.overflowMode=TextOverflowModes.Ellipsis;return text;
    }
    private static Button MakeButton(Transform parent,string name,bool primary,Vector2 pos,out TMP_Text caption)
    {
        var obj=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(HubPanelGraphic),typeof(Button));var rt=(RectTransform)obj.transform;rt.SetParent(parent,false);
        Position(rt,new Vector2(.5f,0),new Vector2(.5f,0),pos,new Vector2(310,58));var graphic=obj.GetComponent<HubPanelGraphic>();graphic.Style=primary?HubPanelGraphic.PanelStyle.Primary:HubPanelGraphic.PanelStyle.Badge;
        var button=obj.GetComponent<Button>();button.targetGraphic=graphic;var text=Text(rt,"Label",22,TextAlignmentOptions.Center);text.color=primary?new Color32(4,20,33,255):new Color32(222,242,255,255);
        var tr=text.rectTransform;tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=new Vector2(8,4);tr.offsetMax=new Vector2(-8,-4);caption=text;return button;
    }
    private static void Position(RectTransform rt,Vector2 anchor,Vector2 pivot,Vector2 pos,Vector2 size)
    {rt.anchorMin=rt.anchorMax=anchor;rt.pivot=pivot;rt.anchoredPosition=pos;rt.sizeDelta=size;}
}
