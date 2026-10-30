using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Rebuilds only the death window. Catalog, purchases, shop and terrain stay intact.
public static class CrusherWindowSetup
{
    private static readonly Color Ink=new Color32(24,20,37,255), Light=new Color32(192,203,220,255), Gold=new Color32(254,174,52,255);
    private static TMP_FontAsset font;
    private static void Set(Object target,string name,Object value)
    {var s=new SerializedObject(target);s.FindProperty(name).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}

    [MenuItem("Tools/Drill/Rebuild Crusher Window")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode before rebuilding the window.");
        if(EditorSceneManager.GetActiveScene().path!="Assets/Scenes/DrillGame.unity")EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        var ui=Object.FindFirstObjectByType<UIPlayer>();var economy=Object.FindFirstObjectByType<RockEconomy>();
        var catalog=new SerializedObject(economy).FindProperty("catalog").objectReferenceValue as RockCatalog;
        var types=Enumerable.Range(0,catalog.Count).Select(catalog.Get).ToArray();
        Build(ui,economy,types,AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Economy/Coin.png"));
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);EditorSceneManager.SaveScene(ui.gameObject.scene);
        System.IO.File.WriteAllText("CrusherWindowSetup-complete.txt","Pixel crusher window saved. One Continue button; existing economy preserved.");
    }

    public static void Build(UIPlayer ui,RockEconomy economy,IEnumerable<RockTypeDefinition> types,Sprite coin)
    {
        PrepareArt();
        var old=new SerializedObject(ui).FindProperty("gameOverRoot").objectReferenceValue as GameObject;
        if(old!=null)Object.DestroyImmediate(old);
        var death=Rect("Game Over",ui.transform,Vector2.zero,Vector2.zero);
        death.anchorMin=Vector2.zero;death.anchorMax=Vector2.one;
        var shade=death.gameObject.AddComponent<Image>();shade.color=new Color32(16,14,26,255);shade.raycastTarget=true;
        var design=Rect("Crusher Card",death,Vector2.zero,new(240,400));
        Panel(design,CrusherPixelPanel.PanelStyle.Frame);
        var title=Text("Title",design,"ИТОГИ ЗАБЕГА",16,Gold,new(0,173),new(216,24));
        var depthRow=Rect("Depth Row",design,new(0,146),new(182,20));Panel(depthRow,CrusherPixelPanel.PanelStyle.Inset);
        Text("Depth Caption",depthRow,"ГЛУБИНА",9,Light,new(-24,0),new(100,15));
        var depth=Text("Final Depth",depthRow,"0 м",9,Light,new(54,0),new(62,15));

        var stage=Rect("Crusher Stage",design,new(0,15),new(210,212));
        var fx=Rect("Pooled Effects",stage,Vector2.zero,new(210,212));fx.gameObject.AddComponent<Canvas>();
        Image("Tray Back",fx,Ink,new(57,-89),new(78,12));
        var rocks=new Image[32];var coins=new Image[24];
        for(int i=0;i<rocks.Length;i++){rocks[i]=Image("Rock Piece "+i,fx,Color.white,Vector2.zero,new(17,17));rocks[i].gameObject.SetActive(false);}
        // All particles render behind the machine. Its opaque lid and outlet hide spawning.
        for(int i=0;i<coins.Length;i++){coins[i]=Image("Coin "+i,fx,Color.white,Vector2.zero,new(26,26),coin);coins[i].gameObject.SetActive(false);}
        var machine=Rect("Machine",fx,new(0,-20),new(212,159));
        // Generated artwork has translucent shading inside the mouth. Back it with solid metal
        // so coins cannot show through before leaving the hood, even at full brightness.
        Image("Opaque Outlet Interior",machine,Ink,new(57,-34),new(30,30));
        var bodyRect=Rect("Machine Sprite",machine,Vector2.zero,new(212,159));
        var body=bodyRect.gameObject.AddComponent<CrusherMachineGraphic>();body.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Economy/Crusher.png");body.preserveAspect=true;body.raycastTarget=false;
        var outlet=Rect("Hidden Coin Outlet",machine,new(57,-34),Vector2.zero);
        var lamp=Image("Activity Light",machine,new Color32(99,199,77,255),new(11,12),new(6,2));
        var target=Rect("Coin Collection Target",fx,new(57,-93),Vector2.zero);
        var tray=Rect("Tray Front",fx,new(57,-94),new(82,10));Panel(tray,CrusherPixelPanel.PanelStyle.Tray);

        var reward=Rect("Reward",design,new(0,-123),new(210,66));Panel(reward,CrusherPixelPanel.PanelStyle.Inset);
        Image("Reward Coin",reward,Color.white,new(-65,8),new(54,54),coin);
        var earned=Text("Earned Coins",reward,"+ 0",22,Gold,new(13,8),new(136,28));earned.enableAutoSizing=true;earned.fontSizeMin=8;earned.fontSizeMax=22;
        var wallet=Text("Wallet",reward,"ВСЕГО 0",9,Light,new(0,-18),new(190,16));wallet.enableAutoSizing=true;wallet.fontSizeMin=5;wallet.fontSizeMax=9;
        var buttonRect=Rect("Continue",design,new(0,-175),new(210,29));
        var buttonGraphic=Panel(buttonRect,CrusherPixelPanel.PanelStyle.Button);buttonGraphic.raycastTarget=true;
        var button=buttonRect.gameObject.AddComponent<Button>();button.targetGraphic=buttonGraphic;
        var colors=button.colors;colors.highlightedColor=new Color(1,1,.85f);colors.pressedColor=new Color(.8f,.8f,.8f);colors.fadeDuration=0;button.colors=colors;
        Text("Label",buttonRect,"ПРОДОЛЖИТЬ",13,Ink,Vector2.zero,new(180,22));

        var crusher=death.gameObject.AddComponent<RockCrusherView>();
        Set(crusher,"economy",economy);Set(crusher,"coinSprite",coin);Set(crusher,"machine",machine);Set(crusher,"outlet",outlet);
        Set(crusher,"collectionTarget",target);Set(crusher,"activityLight",lamp);Set(crusher,"earnedLabel",earned);Set(crusher,"walletLabel",wallet);
        var serialized=new SerializedObject(crusher);
        foreach(var pair in new[]{("rockSlots",rocks),("coinSlots",coins)})
        {var array=serialized.FindProperty(pair.Item1);array.arraySize=pair.Item2.Length;for(int i=0;i<array.arraySize;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=pair.Item2[i];}
        var stones=types.Where(t=>t.Kind==RockTypeDefinition.BlockKind.Rock).ToArray();var sets=serialized.FindProperty("fragmentSets");sets.arraySize=stones.Length;
        for(int i=0;i<stones.Length;i++)
        {var item=sets.GetArrayElementAtIndex(i);item.FindPropertyRelative("typeId").intValue=stones[i].TypeId;var pieces=item.FindPropertyRelative("pieces");pieces.arraySize=stones[i].CrusherFragments.Length;for(int j=0;j<pieces.arraySize;j++)pieces.GetArrayElementAtIndex(j).objectReferenceValue=stones[i].CrusherFragments[j];}
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var layout=death.gameObject.AddComponent<CrusherWindowLayout>();
        Set(layout,"design",design);Set(layout,"title",title.rectTransform);Set(layout,"depth",depthRow);Set(layout,"stage",stage);Set(layout,"reward",reward);Set(layout,"continueButton",buttonRect);layout.Refresh();
        Set(ui,"crusherView",crusher);Set(ui,"gameOverRoot",death.gameObject);Set(ui,"finalDepthText",depth);Set(ui,"finalBlocksText",null);Set(ui,"finalLevelText",null);Set(ui,"restartButton",button);
        death.gameObject.SetActive(false);
    }

    private static void PrepareArt()
    {
        const string image="Assets/Art/Economy/Crusher.png";
        AssetDatabase.ImportAsset(image,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(image);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
        importer.maxTextureSize=256;importer.spritePixelsPerUnit=128;importer.mipmapEnabled=false;importer.filterMode=FilterMode.Point;importer.alphaIsTransparency=true;
        importer.npotScale=TextureImporterNPOTScale.None;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        font=DrillUiFont.Load();
    }
    private static RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=new(.5f,.5f);r.anchoredPosition=position;r.sizeDelta=size;return r;}
    private static CrusherPixelPanel Panel(RectTransform r,CrusherPixelPanel.PanelStyle style)
    {var panel=r.gameObject.AddComponent<CrusherPixelPanel>();panel.Style=style;panel.raycastTarget=false;return panel;}
    private static Image Image(string name,Transform parent,Color color,Vector2 position,Vector2 size,Sprite sprite=null)
    {var r=Rect(name,parent,position,size);var image=r.gameObject.AddComponent<Image>();image.color=color;image.sprite=sprite;image.preserveAspect=sprite!=null;image.raycastTarget=false;return image;}
    private static TMP_Text Text(string name,Transform parent,string content,int size,Color color,Vector2 position,Vector2 dimensions)
    {
        var text=Rect(name,parent,position,dimensions).gameObject.AddComponent<TextMeshProUGUI>();text.font=font;text.text=content;text.fontSize=size;text.color=color;
        text.alignment=TextAlignmentOptions.Center;text.textWrappingMode=TextWrappingModes.NoWrap;text.raycastTarget=false;return text;
    }
}
