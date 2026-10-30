using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One-time authoring of editable Canvas objects in the existing scene.</summary>
public static class MobileArrowsSetup
{
    [MenuItem("Tools/Drill/Add Mobile Arrows")]
    public static void Build()
    {
        var menu=Object.FindFirstObjectByType<PauseSettingsMenu>(FindObjectsInactive.Include);
        if(menu==null)throw new System.InvalidOperationException("Pause settings UI not found");
        if(menu.GetComponent<MobileArrowControls>()!=null)throw new System.InvalidOperationException("Mobile controls already exist");
        var root=menu.transform;
        var controls=root.gameObject.AddComponent<MobileArrowControls>();
        var arrows=Rect("Mobile arrows",root);Stretch(arrows);arrows.SetAsFirstSibling();
        var left=Arrow("Left arrow",arrows,controls,Vector2Int.left,-90);
        var right=Arrow("Right arrow",arrows,controls,Vector2Int.right,90);
        var down=Arrow("Down arrow",arrows,controls,Vector2Int.down,0);
        var mobile=new SerializedObject(controls);
        Set(mobile,"arrows",arrows.gameObject);Set(mobile,"left",left);Set(mobile,"right",right);Set(mobile,"down",down);mobile.ApplyModifiedPropertiesWithoutUndo();

        var settings=root.Find("Overlay/Monitor/Settings page");
        if(settings==null)throw new System.InvalidOperationException("Settings page not found");
        var back=(RectTransform)settings.Find("Back");back.anchoredPosition=new Vector2(0,-170);back.sizeDelta=new Vector2(360,48);
        var row=Rect("Touch controls toggle",settings);row.anchoredPosition=new Vector2(0,-101);row.sizeDelta=new Vector2(360,48);
        var hit=row.gameObject.AddComponent<Image>();hit.color=new Color(1,1,1,.001f);
        var toggle=row.gameObject.AddComponent<Toggle>();toggle.targetGraphic=hit;
        var label=Rect("Label",row);label.anchorMin=new Vector2(0,0);label.anchorMax=new Vector2(.77f,1);label.offsetMin=label.offsetMax=Vector2.zero;
        var text=label.gameObject.AddComponent<TextMeshProUGUI>();text.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/PixeloidSans-Bold SDF.asset");text.text="СТРЕЛКИ НА ЭКРАНЕ";text.color=new Color32(218,241,255,255);text.fontSize=21;text.fontSizeMin=13;text.fontSizeMax=21;text.enableAutoSizing=true;text.alignment=TextAlignmentOptions.MidlineLeft;text.raycastTarget=false;
        var box=Rect("Switch frame",row);box.anchorMin=box.anchorMax=new Vector2(1,.5f);box.anchoredPosition=new Vector2(-23,0);box.sizeDelta=new Vector2(42,36);
        var frame=box.gameObject.AddComponent<CrusherPixelPanel>();frame.ConsoleTheme=true;frame.Style=CrusherPixelPanel.PanelStyle.Card;frame.raycastTarget=false;
        var check=Rect("Enabled",box);check.anchorMin=Vector2.zero;check.anchorMax=Vector2.one;check.offsetMin=new Vector2(7,7);check.offsetMax=new Vector2(-7,-7);
        var mark=check.gameObject.AddComponent<Image>();mark.color=new Color32(37,220,237,255);mark.raycastTarget=false;toggle.graphic=mark;
        var menuData=new SerializedObject(menu);Set(menuData,"touchControlsRow",row.gameObject);Set(menuData,"touchControlsToggle",toggle);Set(menuData,"mobileControls",controls);menuData.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);EditorSceneManager.SaveScene(menu.gameObject.scene);
    }
    private static RectTransform Arrow(string name,Transform parent,MobileArrowControls owner,Vector2Int direction,float angle)
    {
        var r=Rect(name,parent);r.sizeDelta=Vector2.one*160;
        var hit=r.gameObject.AddComponent<Image>();hit.color=new Color(1,1,1,.001f);hit.raycastTarget=true;
        var visual=Rect("Arrow graphic",r);visual.anchorMin=new Vector2(.12f,.12f);visual.anchorMax=new Vector2(.88f,.88f);visual.offsetMin=visual.offsetMax=Vector2.zero;visual.localRotation=Quaternion.Euler(0,0,angle);
        var graphic=visual.gameObject.AddComponent<MobileArrowGraphic>();graphic.raycastTarget=false;
        var button=r.gameObject.AddComponent<MobileArrowButton>();var data=new SerializedObject(button);Set(data,"controls",owner);Set(data,"arrow",graphic);data.FindProperty("direction").vector2IntValue=direction;data.ApplyModifiedPropertiesWithoutUndo();
        return r;
    }
    private static RectTransform Rect(string name,Transform parent)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.gameObject.layer=5;r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);return r;}
    private static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    private static void Set(SerializedObject data,string field,Object value)=>data.FindProperty(field).objectReferenceValue=value;
}
