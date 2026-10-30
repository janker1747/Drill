using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

/// <summary>Updates the existing scene-owned settings controls, keeping the other menus intact.</summary>
public static class SettingsAudioControlsSetup
{
    private const string Pack="Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/Pixel UI pack 3/";
    [MenuItem("Tools/Drill/Update Settings Audio Controls")]
    public static void Build()
    {
        var menu=Object.FindFirstObjectByType<PauseSettingsMenu>(FindObjectsInactive.Include);
        if(menu==null)throw new InvalidOperationException("Settings not found");
        var page=menu.transform.Find("Overlay/Monitor/Settings page");
        if(page==null)throw new InvalidOperationException("Settings page not found");
        if(page.Find("Music step controls")!=null)throw new InvalidOperationException("Settings already updated");
        var empty=Sprite("06.png","06_10");var full=Sprite("06.png","06_6");var buttonSprite=Sprite("00.png","00_31");
        var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/PixeloidSans-Bold SDF.asset");
        if(empty==null||full==null||buttonSprite==null||font==null)throw new InvalidOperationException("Missing UI pack assets");
        Place(page.Find("Title"),0,150,360,48);
        Place(page.Find("Music label"),-96,98,180,32);Place(page.Find("Music value"),145,98,80,32);
        Place(page.Find("Effects label"),-96,14,180,32);Place(page.Find("Effects value"),145,14,80,32);
        Place(page.Find("Touch controls toggle"),0,-88,340,42);
        Place(page.Find("Back"),0,-151,340,46);
        page.Find("Music slider").gameObject.SetActive(false);page.Find("Effects slider").gameObject.SetActive(false);
        var data=new SerializedObject(menu);
        CreateRow(page,"Music step controls",60,empty,full,buttonSprite,font,out var mMinus,out var mPlus,out var mMeter);
        CreateRow(page,"Effects step controls",-24,empty,full,buttonSprite,font,out var eMinus,out var ePlus,out var eMeter);
        Ref(data,"musicMinus",mMinus);Ref(data,"musicPlus",mPlus);Ref(data,"effectsMinus",eMinus);Ref(data,"effectsPlus",ePlus);Ref(data,"musicMeter",mMeter);Ref(data,"effectsMeter",eMeter);data.ApplyModifiedPropertiesWithoutUndo();
        var audio=Object.FindFirstObjectByType<GameAudio>(FindObjectsInactive.Include);
        if(audio!=null){var a=new SerializedObject(audio);a.FindProperty("effectsVolume").floatValue=.36f;a.FindProperty("musicVolume").floatValue=.045f;a.FindProperty("menuMusicVolume").floatValue=.05f;a.ApplyModifiedPropertiesWithoutUndo();}
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);EditorSceneManager.SaveScene(menu.gameObject.scene);
    }
    private static void CreateRow(Transform page,string name,float y,Sprite empty,Sprite full,Sprite buttonSprite,TMP_FontAsset font,out Button minus,out Button plus,out Image meter)
    {
        var row=Rect(name,page,Vector2.zero,new Vector2(340,42));row.anchoredPosition=new Vector2(0,y);
        minus=StepButton("Minus",row,-148,"-",buttonSprite,font);
        plus=StepButton("Plus",row,148,"+",buttonSprite,font);
        var bg=Rect("Meter background 06",row,Vector2.zero,new Vector2(220,40));
        var image=bg.gameObject.AddComponent<Image>();image.sprite=empty;image.preserveAspect=true;image.raycastTarget=false;
        var fill=Rect("Meter fill 06",bg,Vector2.zero,new Vector2(220,40));
        meter=fill.gameObject.AddComponent<Image>();meter.sprite=full;meter.type=Image.Type.Filled;meter.fillMethod=Image.FillMethod.Horizontal;meter.fillOrigin=0;meter.preserveAspect=true;meter.raycastTarget=false;
    }
    private static Button StepButton(string name,Transform parent,float x,string symbol,Sprite sprite,TMP_FontAsset font)
    {
        var r=Rect(name,parent,new Vector2(x,0),new Vector2(42,42));var image=r.gameObject.AddComponent<Image>();image.sprite=sprite;image.preserveAspect=true;
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;
        var label=Rect("Label",r,Vector2.zero,new Vector2(38,38));var t=label.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=symbol;t.fontSize=30;t.alignment=TextAlignmentOptions.Center;t.color=new Color32(227,250,255,255);t.raycastTarget=false;
        return b;
    }
    private static Sprite Sprite(string file,string name)
    {foreach(var a in AssetDatabase.LoadAllAssetsAtPath(Pack+file))if(a is Sprite s&&s.name==name)return s;return null;}
    private static RectTransform Rect(string name,Transform parent,Vector2 pos,Vector2 size)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.gameObject.layer=5;r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.anchoredPosition=pos;r.sizeDelta=size;return r;}
    private static void Place(Transform t,float x,float y,float w,float h){if(t==null)return;var r=(RectTransform)t;r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);}
    private static void Ref(SerializedObject data,string key,Object value)=>data.FindProperty(key).objectReferenceValue=value;
}
