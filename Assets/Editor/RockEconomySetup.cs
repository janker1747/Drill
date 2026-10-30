using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class RockEconomySetup
{
    private const string Folder="Assets/Prefabs/DrillGame/";
    private const string Sheet="Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/DigAssets_Sheet-export.png";
    private static readonly Color Ink=new Color32(24,20,37,255), Panel=new Color32(38,43,68,255), Steel=new Color32(90,105,136,255), Light=new Color32(234,230,218,255), Gold=new Color32(254,174,52,255), Orange=new Color32(247,118,34,255);
    private static TMP_FontAsset font;
    private static Dictionary<int,Sprite> sprites;
    private static void Set(Object o,string name,Object value) {var s=new SerializedObject(o);s.FindProperty(name).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void Int(Object o,string name,int value) {var s=new SerializedObject(o);s.FindProperty(name).intValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void Bool(Object o,string name,bool value) {var s=new SerializedObject(o);s.FindProperty(name).boolValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void Str(Object o,string name,string value) {var s=new SerializedObject(o);s.FindProperty(name).stringValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void SpriteArray(Object o,string name,IEnumerable<Sprite> values)
    {var s=new SerializedObject(o);var p=s.FindProperty(name);var a=values.ToArray();p.arraySize=a.Length;for(int i=0;i<a.Length;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=a[i];s.ApplyModifiedPropertiesWithoutUndo();}

    [MenuItem("Tools/Drill/Set Up Rock Economy")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode before configuring economy.");
        if(EditorSceneManager.GetActiveScene().path!="Assets/Scenes/DrillGame.unity")EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        sprites=AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToDictionary(s=>int.Parse(s.name.Substring(s.name.LastIndexOf('_')+1)));
        System.IO.Directory.CreateDirectory("Assets/UI/Economy");
        AssetDatabase.ImportAsset("Assets/Art/Economy/Coin.png",ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath("Assets/Art/Economy/Coin.png");
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
        importer.maxTextureSize=32;importer.spritePixelsPerUnit=32;importer.mipmapEnabled=false;
        importer.filterMode=FilterMode.Point;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        Sprite coin=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Economy/Coin.png");
        font=DrillUiFont.Load();
        var definitions=new List<RockTypeDefinition>();
        // Existing families keep their prefabs, HP, weights, cracks and rotation settings.
        definitions.Add(Configure("Default Rock Type",1,"Серый камень",129,132,1,0,true));
        definitions.Add(Configure("XP Rock Type",2,"Золотой камень",98,101,3,25,false));
        definitions.Add(Configure("Red Rock Type",3,"Красный камень",36,39,5,60,false));
        foreach(string name in new[]{"Dash Down Type","Dash Left Type","Dash Right Type"})
        {var t=AssetDatabase.LoadAssetAtPath<RockTypeDefinition>(Folder+name+".asset");Int(t,"coinValue",0);definitions.Add(t);}
        string[] names={"Розовый","Синий","Коричневый","Зелёный","Бирюзовый","Тёмный с розовыми прожилками","Тёмный с зелёными прожилками","Тёмный с жёлтыми прожилками","Тёмный с серебряными прожилками","Тёмно-фиолетовый","Тёмный с лавовыми прожилками","Песочный","Тёмный с голубыми прожилками","Оранжево-фиолетовый","Светло-серый"};
        int[] bases={6,67,160,12,42,73,104,135,166,18,48,79,110,141,172};
        for(int i=0;i<names.Length;i++)definitions.Add(Configure("Future Rock "+(i+7),i+7,names[i],bases[i],bases[i]+3,0,0,false));
        var catalog=AssetDatabase.LoadAssetAtPath<RockCatalog>(Folder+"Rock Catalog.asset");
        if(catalog==null){catalog=ScriptableObject.CreateInstance<RockCatalog>();AssetDatabase.CreateAsset(catalog,Folder+"Rock Catalog.asset");}
        var cs=new SerializedObject(catalog);var cp=cs.FindProperty("types");cp.arraySize=definitions.Count;
        for(int i=0;i<definitions.Count;i++)cp.GetArrayElementAtIndex(i).objectReferenceValue=definitions[i];cs.ApplyModifiedPropertiesWithoutUndo();
        var grid=Object.FindFirstObjectByType<RockGridSpawner>();var player=Object.FindFirstObjectByType<PlayerSystem>();var ui=Object.FindFirstObjectByType<UIPlayer>();
        var economy=grid.GetComponent<RockEconomy>();if(economy==null)economy=grid.gameObject.AddComponent<RockEconomy>();
        Set(economy,"catalog",catalog);Set(economy,"player",player);Set(economy,"spawner",grid);Set(grid,"catalog",catalog);Set(grid,"economy",economy);
        CreateUI(ui,player,economy,definitions,coin);
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);EditorSceneManager.SaveScene(ui.gameObject.scene);
        System.IO.File.WriteAllText("EconomySetup-complete.txt","Economy catalog, shop and crusher saved.");
        RockEffectsSetup.Run();
    }
    private static RockTypeDefinition Configure(string asset,int id,string label,int rock,int pieces,int value,int price,bool unlocked)
    {
        string path=Folder+asset+".asset";var type=AssetDatabase.LoadAssetAtPath<RockTypeDefinition>(path);bool fresh=type==null;
        if(fresh){type=ScriptableObject.CreateInstance<RockTypeDefinition>();AssetDatabase.CreateAsset(type,path);Int(type,"typeId",id);var s=new SerializedObject(type);s.FindProperty("spawnWeight").floatValue=0;s.ApplyModifiedPropertiesWithoutUndo();}
        if(new SerializedObject(type).FindProperty("effectsSetupVersion").intValue>=1)return type;
        Str(type,"displayName",label);Int(type,"coinValue",value);Int(type,"unlockPrice",price);Bool(type,"unlockedByDefault",unlocked);Bool(type,"enabledByDefault",id<=3);Bool(type,"purchasable",id<=3);
        SpriteArray(type,"rockSprites",Enumerable.Range(rock,3).Select(i=>sprites[i]));
        SpriteArray(type,"crusherFragments",Enumerable.Range(pieces,3).Select(i=>sprites[i]));
        if(fresh)SpriteArray(type,"destructionFragments",Enumerable.Range(pieces,3).Select(i=>sprites[i]));
        return type;
    }
    private static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max,Vector2 position,Vector2 size)
    {
        var go=new GameObject(name,typeof(RectTransform));var r=go.GetComponent<RectTransform>();r.SetParent(parent,false);
        r.anchorMin=min;r.anchorMax=max;r.anchoredPosition=position;r.sizeDelta=size;return r;
    }
    private static Image Image(string name,Transform parent,Color color,Vector2 position,Vector2 size,Sprite sprite=null)
    {
        var r=Rect(name,parent,new(.5f,.5f),new(.5f,.5f),position,size);var i=r.gameObject.AddComponent<Image>();i.color=color;i.sprite=sprite;i.raycastTarget=false;i.preserveAspect=sprite!=null;return i;
    }
    private static TMP_Text Text(string name,Transform parent,string content,int size,Color color,Vector2 anchor,Vector2 offset,Vector2 dimensions)
    {
        var r=Rect(name,parent,anchor,anchor,offset,dimensions);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=content;t.fontSize=size;t.color=color;t.raycastTarget=false;t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.Normal;return t;
    }
    private static Button Button(string name,Transform parent,string label,Vector2 anchor,Vector2 offset,Vector2 size)
    {
        var r=Rect(name,parent,anchor,anchor,offset,size);var image=r.gameObject.AddComponent<Image>();image.color=Orange;
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;Text("Label",r,label,30,Ink,new(.5f,.5f),Vector2.zero,size-Vector2.one*8f);return b;
    }
    private static void CreateUI(UIPlayer ui,PlayerSystem player,RockEconomy economy,List<RockTypeDefinition> types,Sprite coin)
    {
        Transform oldControls=ui.transform.Find("Rock Economy Controls");
        if(oldControls!=null)Object.DestroyImmediate(oldControls.gameObject);
        CrusherWindowSetup.Build(ui,economy,types,coin);
        CreateShop(ui,player,economy,types.Where(t=>t.Kind==RockTypeDefinition.BlockKind.Rock).ToArray(),coin);
    }
    private static void CreateShop(UIPlayer ui,PlayerSystem player,RockEconomy economy,RockTypeDefinition[] stones,Sprite coin)
    {
        ShopWindowSetup.Build(ui,player,economy,coin);
    }
}
