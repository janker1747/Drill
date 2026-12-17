using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class RunItemWorkshopSetup
{
    [MenuItem("Drill/Passive items/Style upgrade workshop")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var view=UnityEngine.Object.FindFirstObjectByType<RunItemView>(FindObjectsInactive.Include);
        var data=new SerializedObject(view);var design=(RectTransform)data.FindProperty("design").objectReferenceValue;
        Replace(design.gameObject,RunItemPanelGraphic.Surface.Hull);
        var cards=data.FindProperty("cards");
        for(int i=0;i<cards.arraySize;i++)
        {
            var card=cards.GetArrayElementAtIndex(i);var root=(RectTransform)card.FindPropertyRelative("root").objectReferenceValue;
            var panel=Replace(root.gameObject,RunItemPanelGraphic.Surface.Item);
            var button=(Button)card.FindPropertyRelative("button").objectReferenceValue;Undo.RecordObject(button,"Style choice card");button.targetGraphic=panel;EditorUtility.SetDirty(button);
        }
        var hint=(TMPro.TMP_Text)data.FindProperty("hint").objectReferenceValue;Undo.RecordObject(hint,"Style workshop hint");hint.color=new Color32(177,193,210,255);EditorUtility.SetDirty(hint);
        var title=(TMPro.TMP_Text)data.FindProperty("title").objectReferenceValue;Undo.RecordObject(title,"Style workshop title");title.fontSize=15;title.enableAutoSizing=true;title.fontSizeMin=11;title.fontSizeMax=15;EditorUtility.SetDirty(title);
        var keyboard=data.FindProperty("keyboardHint").objectReferenceValue as TMPro.TMP_Text;
        if(keyboard==null)
        {
            var obj=new GameObject("Keyboard Controls",typeof(RectTransform));Undo.RegisterCreatedObjectUndo(obj,"Add keyboard hint");obj.transform.SetParent(design,false);
            keyboard=obj.AddComponent<TMPro.TextMeshProUGUI>();keyboard.font=hint.font;keyboard.fontSize=7;keyboard.enableAutoSizing=true;keyboard.fontSizeMin=5;keyboard.fontSizeMax=7;
            keyboard.alignment=TMPro.TextAlignmentOptions.Center;keyboard.raycastTarget=false;keyboard.color=new Color32(163,180,199,255);
            keyboard.text="СТРЕЛКИ: ВЫБОР   ENTER / ПРОБЕЛ: ПРИНЯТЬ";data.FindProperty("keyboardHint").objectReferenceValue=keyboard;data.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach(string name in new[]{"reroll","skip"})
        {
            bool primary=name=="reroll";var button=(Button)data.FindProperty(name).objectReferenceValue;
            var panel=Replace(button.gameObject,primary?RunItemPanelGraphic.Surface.PrimaryAction:RunItemPanelGraphic.Surface.SecondaryAction);
            Undo.RecordObject(button,"Style workshop action");button.targetGraphic=panel;
            var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(1,1,.93f);colors.pressedColor=new Color(.75f,.75f,.75f);colors.disabledColor=new Color(.45f,.45f,.45f,.8f);button.colors=colors;EditorUtility.SetDirty(button);
            var label=button.GetComponentInChildren<TMPro.TMP_Text>(true);Undo.RecordObject(label,"Style action label");label.color=primary?new Color32(20,23,35,255):new Color32(224,232,240,255);label.enableAutoSizing=true;label.fontSizeMin=8;label.fontSizeMax=11;label.rectTransform.sizeDelta=new Vector2(124,24);EditorUtility.SetDirty(label);
        }
        var modal=(GameObject)data.FindProperty("modal").objectReferenceValue;var shade=modal.GetComponent<Image>();Undo.RecordObject(shade,"Style workshop backdrop");shade.color=new Color32(9,11,19,240);EditorUtility.SetDirty(shade);
        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);EditorSceneManager.SaveScene(view.gameObject.scene);
    }
    private static RunItemPanelGraphic Replace(GameObject go,RunItemPanelGraphic.Surface style)
    {
        var old=go.GetComponent<HubPanelGraphic>();if(old!=null)Undo.DestroyObjectImmediate(old);
        var panel=go.GetComponent<RunItemPanelGraphic>()??Undo.AddComponent<RunItemPanelGraphic>(go);
        Undo.RecordObject(panel,"Style upgrade panel");panel.Style=style;panel.raycastTarget=style!=RunItemPanelGraphic.Surface.Hull;EditorUtility.SetDirty(panel);return panel;
    }
}
