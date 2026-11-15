using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// In-place migration: preserves the authored room, deferred art bindings and purchase model.
public static class WorkshopPixelSetup
{
    private static readonly Color Pale=new Color32(238,228,206,255),Gold=new Color32(255,199,99,255),
        Cyan=new Color32(177,180,137,255),Ink=new Color32(29,26,32,255);
    private static TMP_FontAsset font;
    private static Sprite coin;

    [MenuItem("Tools/Drill/Apply Pixel Workshop")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var menu=Object.FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);
        if(menu==null)throw new InvalidOperationException("Workshop menu was not found.");
        Undo.RegisterFullObjectHierarchyUndo(menu.gameObject,"Apply pixel workshop");
        font=DrillUiFont.Load();coin=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Economy/Coin.png");
        var view=menu.GetComponent<WorkshopUpgradePresentation>();
        var layout=menu.GetComponent<MetaUpgradeWindowLayout>();
        var data=new SerializedObject(view);
        var design=(RectTransform)new SerializedObject(layout).FindProperty("design").objectReferenceValue;
        var bar=(RectTransform)design.Find("Upgrade Selectors");
        var selectors=data.FindProperty("selectors");
        if(selectors.arraySize==5)
        {
            var template=(Button)selectors.GetArrayElementAtIndex(0).FindPropertyRelative("button").objectReferenceValue;
            selectors.arraySize=7;
            for(int i=5;i<7;i++)
            {
                var card=Object.Instantiate(template,bar,false);card.name=i==5?"Bonus slots":"Attachment slots";
                var item=selectors.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("stat").enumValueIndex=i;
                Ref(item,"button",card);Ref(item,"frame",card.GetComponent<CrusherPixelPanel>());
                Ref(item,"icon",card.GetComponentInChildren<WorkshopStatIcon>());
                Ref(item,"label",card.transform.Find("Label").GetComponent<TMP_Text>());
                Ref(item,"level",card.transform.Find("Level").GetComponent<TMP_Text>());
            }
        }
        for(int i=0;i<selectors.arraySize;i++)
        {
            var item=selectors.GetArrayElementAtIndex(i);
            var button=(Button)item.FindPropertyRelative("button").objectReferenceValue;
            var stat=(PlayerUpgradeStat)item.FindPropertyRelative("stat").enumValueIndex;
            Style(button.transform,CrusherPixelPanel.PanelStyle.Card,true);
            button.transition=Selectable.Transition.ColorTint;
            var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=Color.white;
            colors.selectedColor=Color.white;colors.pressedColor=new Color(.82f,.82f,.82f);colors.disabledColor=Color.white;button.colors=colors;
            var icon=(WorkshopStatIcon)item.FindPropertyRelative("icon").objectReferenceValue;icon.Configure(stat);
            var label=(TMP_Text)item.FindPropertyRelative("label").objectReferenceValue;
            TextStyle(label,9,Pale);label.textWrappingMode=TextWrappingModes.NoWrap;
            TextStyle((TMP_Text)item.FindPropertyRelative("level").objectReferenceValue,10,Cyan);
            var price=Rect("Price",button.transform);var amount=Text("Amount",price,9,Pale);
            Place(amount.rectTransform,7,0,44,14);Coin(price,"Coin",-22,0,8,10);
            Ref(item,"price",amount);
        }
        var monitor=design.Find("Upgrade Monitor");
        Style(monitor,CrusherPixelPanel.PanelStyle.Frame,false);
        foreach(string name in new[]{"Physical monitor bezel","Opaque Screen"})
        {var old=monitor.Find(name);if(old!=null)old.GetComponent<Graphic>().enabled=false;}
        Style(design.Find("Header"),CrusherPixelPanel.PanelStyle.Metal,false);
        Coin(design.Find("Header"),"Wallet Coin",0,0,14,16);
        Style(design.Find("Close"),CrusherPixelPanel.PanelStyle.Button,true);
        TextStyle(design.Find("Close/Label").GetComponent<TMP_Text>(),20,Ink);
        design.Find("Close/Label").GetComponent<TMP_Text>().text="×";
        TextStyle(design.Find("Title").GetComponent<TMP_Text>(),23,Pale);
        TextStyle(design.Find("Wallet").GetComponent<TMP_Text>(),14,Gold);
        TextStyle(monitor.Find("Upgrade Title").GetComponent<TMP_Text>(),23,Pale);
        TextStyle(monitor.Find("Upgrade Level").GetComponent<TMP_Text>(),11,Cyan);
        TextStyle(monitor.Find("Description").GetComponent<TMP_Text>(),11,Pale);
        foreach(string name in new[]{"Current","Next"})
        {
            var box=monitor.Find("Value Comparison/"+name);Style(box,CrusherPixelPanel.PanelStyle.Inset,false);
            TextStyle(box.Find("Caption").GetComponent<TMP_Text>(),9,Pale);
            TextStyle(box.Find("Value").GetComponent<TMP_Text>(),26,Pale);
        }
        TextStyle(monitor.Find("Value Comparison/Arrow").GetComponent<TMP_Text>(),24,Gold);
        var purchase=monitor.Find("Purchase");Style(purchase,CrusherPixelPanel.PanelStyle.Button,true);
        TextStyle(purchase.Find("Label").GetComponent<TMP_Text>(),18,Ink);
        TextStyle(purchase.Find("Price/Amount").GetComponent<TMP_Text>(),17,Ink);
        var benefit=Text("Benefit",monitor,12,Gold);Ref(data,"benefit",benefit);
        var hint=Text("Purchase Hint",monitor,7,new Color32(174,194,201,255));Ref(data,"purchaseHint",hint);
        // The presentation owns its live feedback; avoid competing status writers.
        var oldStatus=monitor.Find("Status");if(oldStatus!=null)oldStatus.gameObject.SetActive(false);
        var menuData=new SerializedObject(menu);Ref(menuData,"statusLabel",null);menuData.ApplyModifiedPropertiesWithoutUndo();
        var super=menu.transform.Find("Super upgrades button")??design.Find("Super upgrades button");
        if(super!=null)
        {
            super.SetParent(design,false);Style(super,CrusherPixelPanel.PanelStyle.Metal,true);
            var label=super.GetComponentInChildren<TMP_Text>(true);TextStyle(label,13,Pale);
            label.text=DrillLanguage.Choose("СУПЕРУЛУЧШЕНИЯ","SUPER UPGRADES");
            Stretch(label.rectTransform,8,4);
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        var layoutData=new SerializedObject(layout);layoutData.FindProperty("pixelWorkshop").boolValue=true;layoutData.ApplyModifiedPropertiesWithoutUndo();
        layout.Invalidate();view.Refresh(false);
        foreach(var component in menu.GetComponentsInChildren<Component>(true))if(component!=null)EditorUtility.SetDirty(component);
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        EditorSceneManager.SaveScene(menu.gameObject.scene);
        Debug.Log("Pixel workshop saved: seven catalog-priced selectors, native pixel panels, live benefit and purchase feedback. No new raster assets.");
    }
    private static void Ref(SerializedProperty root,string field,Object value)=>root.FindPropertyRelative(field).objectReferenceValue=value;
    private static void Ref(SerializedObject root,string field,Object value)=>root.FindProperty(field).objectReferenceValue=value;
    private static void Style(Transform target,CrusherPixelPanel.PanelStyle style,bool interactive)
    {
        var panel=target.GetComponent<CrusherPixelPanel>()??target.gameObject.AddComponent<CrusherPixelPanel>();
        panel.WorkshopTheme=true;panel.Style=style;panel.raycastTarget=interactive;panel.color=Color.white;
        var button=target.GetComponent<Button>();
        if(button!=null)
        {
            button.targetGraphic=panel;
            if(target.GetComponent<WorkshopPanelFeedback>()==null)target.gameObject.AddComponent<WorkshopPanelFeedback>();
        }
    }
    private static RectTransform Rect(string name,Transform parent)
    {
        var existing=parent.Find(name) as RectTransform;if(existing!=null)return existing;
        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.gameObject.layer=5;return r;
    }
    private static TMP_Text Text(string name,Transform parent,int size,Color tint)
    {
        var r=Rect(name,parent);var text=r.GetComponent<TMP_Text>()??r.gameObject.AddComponent<TextMeshProUGUI>();TextStyle(text,size,tint);return text;
    }
    private static void TextStyle(TMP_Text text,int size,Color tint)
    {
        text.font=font;text.fontSharedMaterial=font.material;text.color=tint;text.fontSize=text.fontSizeMax=size;
        text.fontSizeMin=Mathf.Max(5,size*.60f);text.enableAutoSizing=true;text.raycastTarget=false;
        text.overflowMode=TextOverflowModes.Truncate;text.alignment=TextAlignmentOptions.Center;
        if(text.name=="Upgrade Title"||text.name=="Upgrade Level"||text.name=="Description"||text.name=="Title")text.alignment=TextAlignmentOptions.MidlineLeft;
        if(text.name=="Wallet")text.alignment=TextAlignmentOptions.MidlineLeft;
    }
    private static void Coin(Transform parent,string name,float x,float y,float w,float h)
    {
        var r=Rect(name,parent);Place(r,x,y,w,h);
        var image=r.GetComponent<Image>()??r.gameObject.AddComponent<Image>();image.sprite=coin;image.preserveAspect=true;image.raycastTarget=false;
    }
    private static void Place(RectTransform r,float x,float y,float w,float h)=>MenuViewport.Pin(r,Vector2.one*.5f,Vector2.one*.5f,new Vector2(x,y),new Vector2(w,h));
    private static void Stretch(RectTransform r,float x,float y){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=new Vector2(x,y);r.offsetMax=new Vector2(-x,-y);}
}
