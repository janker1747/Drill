using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Migrate the existing authored windows, without rebuilding content or save data.
public static class ResponsiveMenuSetup
{
    const string Folder="Assets/Art/Workstation/RockShop-v3/";
    static T Get<T>(Object o,string name)where T:Object=>new SerializedObject(o).FindProperty(name).objectReferenceValue as T;
    static void FitText(TMP_Text t,float min,float max,bool wrap=true)
    {
        if(t==null)return;
        t.enableAutoSizing=true;t.fontSizeMin=min;t.fontSizeMax=max;
        t.textWrappingMode=wrap?TextWrappingModes.Normal:TextWrappingModes.NoWrap;
        t.overflowMode=TextOverflowModes.Ellipsis;t.raycastTarget=false;
        EditorUtility.SetDirty(t);
    }
    public static void RestoreAuthoredHubVisuals(HubView view)
    {
        var shade=Get<RectTransform>(view,"shade").GetComponent<Image>();
        shade.color=new Color(.2688679f,.5125787f,1,1);shade.raycastTarget=true;
        var bezel=shade.transform.Find("Monitor bezel").GetComponent<Image>();
        string atlas=AssetDatabase.GUIDToAssetPath("e80717b6a8e946d44b03272449cf1710");
        foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(atlas))
            if(asset is Sprite sprite&&sprite.name=="All_111"){bezel.sprite=sprite;break;}
        bezel.type=Image.Type.Simple;bezel.pixelsPerUnitMultiplier=4;
        bezel.color=Color.white;bezel.material=null;bezel.gameObject.SetActive(true);
        var black=shade.transform.Find("Monitor bezel (2)").GetComponent<Image>();
        black.color=Color.black;black.gameObject.SetActive(true);
        var holo=shade.transform.Find("Monitor bezel (1)").GetComponent<Image>();
        holo.color=new Color(0,.60397387f,1,1);
        holo.material=AssetDatabase.LoadAssetAtPath<Material>("Assets/2DShaderCollection/Material/Holographic.mat");
        holo.gameObject.SetActive(true);
        var surround=shade.transform.Find("Responsive console surround");
        if(surround!=null)surround.gameObject.SetActive(false);
        // Keep the responsive full-width backing introduced for tablets.
        var hub=view.GetComponent<HubSceneLayout>();
        var backing=Get<RectTransform>(hub,"gridCover").GetComponent<Image>();
        backing.color=shade.color;backing.raycastTarget=false;
    }
    public static string Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var shop=Object.FindFirstObjectByType<RockShopView>(FindObjectsInactive.Include);
        var layout=Get<ShopWindowLayout>(shop,"layout");
        var template=Get<ShopItemCard>(shop,"cardTemplate");
        var name=Get<TMP_Text>(template,"itemName");
        MenuViewport.Pin(name.rectTransform,Vector2.one*.5f,Vector2.one*.5f,new Vector2(0,-36),new Vector2(80,24));
        name.margin=new Vector4(3,1,3,1);FitText(name,5.5f,9);
        var icon=Get<Image>(template,"icon");
        MenuViewport.Pin(icon.rectTransform,Vector2.one*.5f,Vector2.one*.5f,new Vector2(0,12),new Vector2(54,54));
        var pedestal=template.transform.Find("Specimen pedestal") as RectTransform;
        if(pedestal!=null)MenuViewport.Pin(pedestal,Vector2.one*.5f,Vector2.one*.5f,new Vector2(0,-17),new Vector2(68,12));
        FitText(Get<TMP_Text>(shop,"hint"),8,10,false);
        foreach(var t in shop.GetComponentsInChildren<TMP_Text>(true))
        {
            t.overflowMode=TextOverflowModes.Ellipsis;
            EditorUtility.SetDirty(t);
        }
        var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/CabinBackground.shader");
        const string matPath=Folder+"CabinBackground.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if(material==null){material=new Material(shader);AssetDatabase.CreateAsset(material,matPath);}
        else material.shader=shader;
        Get<RawImage>(layout,"cabinBackground").material=material;
        var workshop=Object.FindFirstObjectByType<MetaUpgradeWindowLayout>(FindObjectsInactive.Include);
        Get<RawImage>(workshop,"room").material=material;
        foreach(var t in workshop.GetComponentsInChildren<TMP_Text>(true))t.overflowMode=TextOverflowModes.Ellipsis;
        var stage=Get<RectTransform>(layout,"workstationStage");
        var art=stage.Find("Workstation Art") as RectTransform;
        // Remove the old overscan/offset that clipped furniture against the stage.
        art.anchorMin=Vector2.zero;art.anchorMax=Vector2.one;
        art.pivot=Vector2.one*.5f;art.offsetMin=art.offsetMax=Vector2.zero;
        art.localScale=Vector3.one*.9f;art.anchoredPosition=new Vector2(0,2);
        var oldDesk=art.Find("Desk");
        string path=Folder+"Desk-Complete-v4.png";
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType=TextureImporterType.Default;imp.alphaSource=TextureImporterAlphaSource.FromInput;imp.alphaIsTransparency=true;
        imp.maxTextureSize=1024;imp.mipmapEnabled=false;imp.isReadable=false;imp.npotScale=TextureImporterNPOTScale.None;
        imp.filterMode=FilterMode.Bilinear;imp.wrapMode=TextureWrapMode.Clamp;imp.textureCompression=TextureImporterCompression.Compressed;imp.compressionQuality=100;imp.SaveAndReimport();
        var desk=art.Find("Complete Desk") as RectTransform;
        if(desk==null)
        {
            desk=new GameObject("Complete Desk",typeof(RectTransform),typeof(RawImage)).GetComponent<RectTransform>();
            desk.SetParent(art,false);
        }
        // Same working surface and registration as the old table; full ends/feet.
        desk.anchorMin=new Vector2(348f/941,0);desk.anchorMax=new Vector2(.995f,(1672f-1320)/612);
        desk.offsetMin=desk.offsetMax=Vector2.zero;desk.localScale=Vector3.one;
        var raw=desk.GetComponent<RawImage>();raw.texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);raw.raycastTarget=false;
        // Trim only transparent padding in native UI UVs; keep generated RGBA intact.
        raw.uvRect=new Rect(63f/1659,93f/948,1538f/1659,689f/948);
        if(oldDesk!=null){desk.SetSiblingIndex(oldDesk.GetSiblingIndex()+1);oldDesk.gameObject.SetActive(false);}
        var view=Object.FindFirstObjectByType<HubView>(FindObjectsInactive.Include);
        RestoreAuthoredHubVisuals(view);
        var cam=Object.FindFirstObjectByType<CameraFollow>();var so=new SerializedObject(cam);
        so.FindProperty("smoothTime").floatValue=.14f;
        so.FindProperty("deadZoneSize").vector2Value=new Vector2(.3f,.12f);
        so.FindProperty("hardLimitSize").vector2Value=new Vector2(.7f,.42f);
        so.FindProperty("snapToScreenPixels").boolValue=true;
        so.ApplyModifiedPropertiesWithoutUndo();
        layout.Invalidate();workshop.Invalidate();view.LayoutWithin(MenuViewport.SafeRect((RectTransform)view.transform));
        EditorUtility.SetDirty(material);EditorUtility.SetDirty(layout);EditorUtility.SetDirty(workshop);
        PrefabUtility.SaveAsPrefabAsset(stage.gameObject,Folder+"RockShop-Stage.prefab");
        EditorSceneManager.MarkSceneDirty(shop.gameObject.scene);EditorSceneManager.SaveScene(shop.gameObject.scene);AssetDatabase.SaveAssets();
        return "Responsive shop/workshop, complete desk, full-width hub and camera dead zone saved.";
    }
}
