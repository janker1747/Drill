using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Adds slot controls without rebuilding or repositioning the authored hub.
public static class HubScanSelectionSetup
{
    private static TMP_FontAsset font;
    private static readonly Color Pale=new Color32(218,238,247,255),Gold=new Color32(255,193,54,255);
    private static T Get<T>(Object o,string key)where T:Object=>new SerializedObject(o).FindProperty(key).objectReferenceValue as T;
    private static void Ref(Object o,string key,Object value){var s=new SerializedObject(o);s.FindProperty(key).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    [MenuItem("Tools/Drill/Apply Hub Scan Selection")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/DrillGame.unity")throw new InvalidOperationException("Open DrillGame first.");
        var hubView=Object.FindFirstObjectByType<HubView>(FindObjectsInactive.Include);
        var economy=Object.FindFirstObjectByType<RockEconomy>();var shop=Object.FindFirstObjectByType<RockShopView>();
        font=DrillUiFont.Load();
        const string catalogPath="Assets/Prefabs/DrillGame/Scan Slot Progression.asset";
        var catalog=AssetDatabase.LoadAssetAtPath<ScanSlotCatalog>(catalogPath);
        if(catalog==null){catalog=ScriptableObject.CreateInstance<ScanSlotCatalog>();AssetDatabase.CreateAsset(catalog,catalogPath);}
        Ref(economy,"scanSlotCatalog",catalog);
        var canvas=hubView.GetComponentInParent<Canvas>().rootCanvas;
        var existing=canvas.transform.Find("Hub Rock Selection");if(existing!=null)Object.DestroyImmediate(existing.gameObject);
        var root=Rect("Hub Rock Selection",canvas.transform,Vector2.zero,Vector2.zero);Stretch(root);
        var dim=root.gameObject.AddComponent<Image>();dim.color=new Color32(1,7,15,235);dim.raycastTarget=true;
        root.gameObject.SetActive(false);var selector=root.gameObject.AddComponent<HubRockSelector>();
        Ref(selector,"economy",economy);Ref(selector,"player",Get<PlayerSystem>(hubView,"player"));
        Ref(selector,"hub",Get<HubController>(hubView,"hub"));Ref(selector,"hubView",hubView);Ref(selector,"shop",shop);
        Ref(selector,"workshop",Object.FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include));
        var design=Rect("Selection Window",root,Vector2.zero,new Vector2(360,440));Panel(design,HubPanelGraphic.PanelStyle.Panel);Ref(selector,"design",design);
        var header=Rect("Header",design,Vector2.zero,new Vector2(348,44));Panel(header,HubPanelGraphic.PanelStyle.Inset);Ref(selector,"header",header);
        var title=Text("Title",design,"ЯЧЕЙКА 1",20);title.alignment=TextAlignmentOptions.MidlineLeft;Ref(selector,"title",title);Ref(selector,"titleRect",title.rectTransform);
        var wallet=Text("Wallet",design,"МОНЕТЫ: 0",10);wallet.color=Gold;wallet.alignment=TextAlignmentOptions.MidlineRight;wallet.fontSizeMin=6;Ref(selector,"wallet",wallet);Ref(selector,"walletRect",wallet.rectTransform);
        var close=Button("Close",design,"X",HubPanelGraphic.PanelStyle.Primary);Ref(selector,"close",close);Ref(selector,"closeRect",close.transform);
        var hint=Text("Hint",design,"НАЖМИТЕ ПОРОДУ, ЧТОБЫ ВЫБРАТЬ",10);Ref(selector,"hint",hint);Ref(selector,"hintRect",hint.rectTransform);
        var owned=Rect("Owned Rocks",design,Vector2.zero,Vector2.zero);Stretch(owned);Ref(selector,"ownedBody",owned.gameObject);
        var viewport=Rect("Owned Viewport",owned,Vector2.zero,new Vector2(332,287));
        var face=viewport.gameObject.AddComponent<Image>();face.color=new Color32(3,14,28,120);viewport.gameObject.AddComponent<RectMask2D>();
        var content=Rect("Content",viewport,Vector2.zero,Vector2.zero);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);content.anchoredPosition=Vector2.zero;
        var grid=content.gameObject.AddComponent<GridLayoutGroup>();grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=3;grid.childAlignment=TextAnchor.UpperLeft;
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=28;
        Ref(selector,"viewport",viewport);Ref(selector,"content",content);Ref(selector,"grid",grid);
        var empty=Text("No Owned Rocks",viewport,"Пока нет изученных пород.\nОткройте их в георазведке.",12);Stretch(empty.rectTransform);empty.rectTransform.offsetMin=Vector2.one*12;empty.rectTransform.offsetMax=Vector2.one*-12;Ref(selector,"emptyMessage",empty);
        var template=Option(content);template.gameObject.SetActive(false);Ref(selector,"cardTemplate",template);
        var locked=Rect("Locked Slot",design,Vector2.zero,new Vector2(324,294));Ref(selector,"lockedBody",locked);
        var icon=Rect("Lock",locked,new Vector2(0,72),new Vector2(52,55));var graphic=icon.gameObject.AddComponent<HubScanSlotState>();graphic.raycastTarget=false;Ref(selector,"lockGraphic",graphic);
        var desc=Text("Lock Description",locked,"Откройте ячейку навсегда.",13);desc.rectTransform.sizeDelta=new Vector2(302,126);desc.rectTransform.anchoredPosition=new Vector2(0,-25);Ref(selector,"lockDescription",desc);
        var unlock=Button("Unlock Slot",design,"ОТКРЫТЬ ЗА 250",HubPanelGraphic.PanelStyle.Primary);Ref(selector,"unlock",unlock);Ref(selector,"unlockRect",unlock.transform);Ref(selector,"unlockLabel",unlock.GetComponentInChildren<TMP_Text>());
        var clear=Button("Clear Slot",design,"ОЧИСТИТЬ",HubPanelGraphic.PanelStyle.Inset);Ref(selector,"clear",clear);Ref(selector,"clearRect",clear.transform);
        var openShop=Button("Research",design,"ГЕОРАЗВЕДКА",HubPanelGraphic.PanelStyle.Panel);Ref(selector,"openShop",openShop);Ref(selector,"shopRect",openShop.transform);
        Ref(hubView,"scanSelection",selector);Ref(shop,"scanSelection",selector);
        Ref(Get<HubController>(hubView,"hub"),"scanSelection",selector);
        var slots=new SerializedObject(hubView).FindProperty("slots");
        for(int i=0;i<4;i++)(slots.GetArrayElementAtIndex(i).FindPropertyRelative("button").objectReferenceValue as Button).interactable=false;
        for(int i=4;i<slots.arraySize;i++)
        {
            var slot=(RectTransform)slots.GetArrayElementAtIndex(i).FindPropertyRelative("rect").objectReferenceValue;
            var old=slot.Find("Slot Lock");if(old!=null)Object.DestroyImmediate(old.gameObject);
            var lockRect=Rect("Slot Lock",slot,Vector2.zero,Vector2.zero);Stretch(lockRect);
            var lockState=lockRect.gameObject.AddComponent<HubScanSlotState>();lockState.raycastTarget=false;
            var price=Text("Slot Price",lockRect,"250 МОНЕТ",10);price.color=Gold;
            price.rectTransform.anchorMin=new Vector2(0,0);price.rectTransform.anchorMax=new Vector2(1,0);price.rectTransform.pivot=new Vector2(.5f,0);
            price.rectTransform.anchoredPosition=new Vector2(0,3);price.rectTransform.sizeDelta=new Vector2(-6,20);
            Ref(lockState,"priceLabel",price);
            lockState.Show(i>4,i==5,catalog.Price(i-4));
            var item=slots.GetArrayElementAtIndex(i);
            (item.FindPropertyRelative("icon").objectReferenceValue as Image).enabled=false;
            var emptySlot=item.FindPropertyRelative("empty").objectReferenceValue as TMP_Text;
            emptySlot.text="+";emptySlot.gameObject.SetActive(i==4);
        }
        selector.LayoutNow();
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Debug.Log("Hub scan selection configured: one free slot; paid slots 250/500/1000; research and loadout are separate.");
    }
    private static ScanRockOption Option(Transform parent)
    {
        var root=Rect("Option Template",parent,Vector2.zero,new Vector2(106,76));var panel=Panel(root,HubPanelGraphic.PanelStyle.Inset);
        var button=root.gameObject.AddComponent<Button>();button.targetGraphic=panel;panel.raycastTarget=true;
        var icon=Rect("Rock Icon",root,new Vector2(0,8),new Vector2(40,40));var image=icon.gameObject.AddComponent<Image>();image.preserveAspect=true;image.raycastTarget=false;
        var name=Text("Rock Name",root,"ПОРОДА",9);name.rectTransform.anchorMin=new Vector2(0,0);name.rectTransform.anchorMax=new Vector2(1,0);name.rectTransform.anchoredPosition=new Vector2(0,17);name.rectTransform.sizeDelta=new Vector2(-6,20);name.fontSizeMin=6;
        var status=Text("Status",root,"",7);status.color=Gold;status.rectTransform.anchorMin=new Vector2(0,0);status.rectTransform.anchorMax=new Vector2(1,0);status.rectTransform.anchoredPosition=new Vector2(0,6);status.rectTransform.sizeDelta=new Vector2(-6,10);
        var option=root.gameObject.AddComponent<ScanRockOption>();Ref(option,"button",button);Ref(option,"icon",image);Ref(option,"itemName",name);Ref(option,"status",status);Ref(option,"frame",panel);
        option.ConfigureDescription(Text("Effect Description",root,"Описание эффекта породы",11));return option;
    }
    public static void UpgradeOptionDescription()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var selector=Object.FindFirstObjectByType<HubRockSelector>(FindObjectsInactive.Include);
        var option=Get<ScanRockOption>(selector,"cardTemplate");
        font=DrillUiFont.Load();var existing=option.transform.Find("Effect Description");
        var label=existing!=null?existing.GetComponent<TMP_Text>():Text("Effect Description",option.transform,"Описание эффекта породы",11);
        option.ConfigureDescription(label);EditorUtility.SetDirty(option);
        selector.LayoutNow();EditorSceneManager.MarkSceneDirty(selector.gameObject.scene);EditorSceneManager.SaveScene(selector.gameObject.scene);
    }
    private static RectTransform Rect(string name,Transform parent,Vector2 pos,Vector2 size)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.gameObject.layer=5;r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=Vector2.one*.5f;r.anchoredPosition=pos;r.sizeDelta=size;return r;}
    private static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    private static HubPanelGraphic Panel(RectTransform r,HubPanelGraphic.PanelStyle style)
    {var p=r.gameObject.AddComponent<HubPanelGraphic>();p.Style=style;p.raycastTarget=false;return p;}
    private static TMP_Text Text(string name,Transform parent,string value,int size)
    {var r=Rect(name,parent,Vector2.zero,new Vector2(160,28));var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=value;t.color=Pale;t.fontSize=size;t.fontSizeMax=size;t.fontSizeMin=Mathf.Max(6,size-3);t.enableAutoSizing=true;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;return t;}
    private static Button Button(string name,Transform parent,string label,HubPanelGraphic.PanelStyle style)
    {var r=Rect(name,parent,Vector2.zero,new Vector2(150,36));var p=Panel(r,style);p.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=p;var t=Text("Label",r,label,12);Stretch(t.rectTransform);t.rectTransform.offsetMin=Vector2.one*4;t.rectTransform.offsetMax=Vector2.one*-4;return b;}
}
