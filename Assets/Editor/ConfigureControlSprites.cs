using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>Repeatable slicing with fixed frame bounds; automatic slicing merges separated cursor parts.</summary>
public static class ConfigureControlSprites
{
    public const string Source="Assets/Scenes/DigAssets_VerySmallSquares/Controllers and Keyboard/";
    public const string LibraryPath="Assets/Art/Atlases/Control Sprites.asset";
    public const string AtlasPath="Assets/Art/Atlases/Control Sprites.spriteatlas";

    [MenuItem("Drill/Setup control sprites")]
    public static void Setup()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode before binding sprites.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/DrillGame.unity")throw new InvalidOperationException("Open DrillGame first.");
        var cursors=new List<SpriteRect>();
        var raw=new Texture2D(2,2);
        raw.LoadImage(File.ReadAllBytes(Source+"cursors.png"));
        var colors=new[]{"White","Dark","Red","Green","Cyan"};
        for(int row=0;row<27;row++)for(int column=0;column<6;column++)
        {
            var rect=new Rect(column*16,432-(row+1)*16,16,16);
            string name="Cursor_R"+row.ToString("D2")+"_C"+column;
            if(row==1&&(column==2||column==3))
            {rect.y=398;rect.height=18;name=column==2?"Hand_Released":"Hand_Pressed";}
            else if(row>=2&&row<=6)
            {
                rect.height=14;
                name=(column<4?"Crosshair_":"Brackets_")+colors[row-2]+"_"+(column<4?column:column-4);
            }
            if(!HasPixels(raw,rect))continue;
            cursors.Add(new SpriteRect{name=name,rect=rect,alignment=SpriteAlignment.Center,pivot=Vector2.one*.5f});
        }
        UnityEngine.Object.DestroyImmediate(raw);
        Slice("cursors.png",cursors);

        // Keep the remaining keyboard slices and IDs; only standardize arrow frame bounds.
        var keyboard=Provider("kb_dark_symbols.png");
        var keys=keyboard.GetSpriteRects().ToList();
        var directions=new[]{"Up","Left","Down","Right"};
        for(int i=0;i<4;i++)for(int frame=0;frame<2;frame++)
        {
            int x=80+frame*32,y=208-i*16;
            var old=keys.FirstOrDefault(s=>s.rect.x>=x&&s.rect.x<x+16&&s.rect.y>=y&&s.rect.y<y+16);
            if(old==null)throw new InvalidOperationException("Arrow frame missing: "+directions[i]);
            old.name="Key_"+directions[i]+(frame==0?"_Released":"_Pressed");
            old.rect=new Rect(x,y,16,16);old.pivot=Vector2.one*.5f;old.alignment=SpriteAlignment.Center;
        }
        Slice("kb_dark_symbols.png",keys);
        var sprites=AssetDatabase.LoadAllAssetsAtPath(Source+"cursors.png").OfType<Sprite>()
            .Concat(AssetDatabase.LoadAllAssetsAtPath(Source+"kb_dark_symbols.png").OfType<Sprite>()).ToDictionary(s=>s.name);
        var library=AssetDatabase.LoadAssetAtPath<ControlSpriteLibrary>(LibraryPath);
        if(library==null){library=ScriptableObject.CreateInstance<ControlSpriteLibrary>();AssetDatabase.CreateAsset(library,LibraryPath);}
        var data=new SerializedObject(library);
        foreach(var direction in directions)Bind(data,direction.ToLowerInvariant(),sprites,"Key_"+direction+"_Released","Key_"+direction+"_Pressed");
        Bind(data,"swipeHand",sprites,"Hand_Released","Hand_Pressed");
        Bind(data,"crosshair",sprites,Enumerable.Range(0,4).Select(i=>"Crosshair_White_"+i).ToArray());
        Bind(data,"brackets",sprites,"Brackets_White_0","Brackets_White_1");
        data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(library);
        var atlas=AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
        if(atlas==null){atlas=new SpriteAtlas();AssetDatabase.CreateAsset(atlas,AtlasPath);}
        atlas.SetIncludeInBuild(true);
        atlas.SetPackingSettings(new SpriteAtlasPackingSettings{enableRotation=false,enableTightPacking=false,padding=2});
        atlas.SetTextureSettings(new SpriteAtlasTextureSettings{filterMode=FilterMode.Point,sRGB=true,generateMipMaps=false});
        atlas.SetPlatformSettings(new TextureImporterPlatformSettings{name="DefaultTexturePlatform",maxTextureSize=256,format=TextureImporterFormat.RGBA32,textureCompression=TextureImporterCompression.Uncompressed});
        atlas.Remove(atlas.GetPackables());
        atlas.Add(new UnityEngine.Object[]{library}.SelectMany(SerializedSprites).Distinct().Cast<UnityEngine.Object>().ToArray());
        EditorUtility.SetDirty(atlas);
        var view=UnityEngine.Object.FindFirstObjectByType<FirstRunTutorialView>(FindObjectsInactive.Include);
        var katok=UnityEngine.Object.FindFirstObjectByType<KatokRunBonuses>(FindObjectsInactive.Include);
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>(FindObjectsInactive.Include);
        if(view==null||katok==null||player==null)throw new InvalidOperationException("Tutorial, Katok or player missing.");
        Set(view,"controlSprites",library);Set(katok,"controlSprites",library);
        var hint=player.GetComponent<FirstRockInputHint>();if(hint==null)hint=player.gameObject.AddComponent<FirstRockInputHint>();
        Set(hint,"view",view);
        AssetDatabase.SaveAssets();
        SpriteAtlasUtility.PackAtlases(new[]{atlas},EditorUserBuildSettings.activeBuildTarget);
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save control sprite bindings.");
        Debug.Log("Control sprites configured: 8 key frames, 2 hand frames, 4 crosshair frames, 2 bracket frames.");
    }
    private static bool HasPixels(Texture2D texture,Rect rect)
    {
        for(int y=(int)rect.yMin;y<(int)rect.yMax;y++)for(int x=(int)rect.xMin;x<(int)rect.xMax;x++)
            if(texture.GetPixel(x,y).a>0)return true;
        return false;
    }
    private static ISpriteEditorDataProvider Provider(string file)
    {
        var factory=new SpriteDataProviderFactories();factory.Init();
        var provider=factory.GetSpriteEditorDataProviderFromObject(AssetImporter.GetAtPath(Source+file));
        provider.InitSpriteEditorDataProvider();return provider;
    }
    private static void Slice(string file,List<SpriteRect> frames)
    {
        var importer=(TextureImporter)AssetImporter.GetAtPath(Source+file);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit=16;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
        importer.wrapMode=TextureWrapMode.Clamp;importer.alphaIsTransparency=true;
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        var provider=Provider(file);var old=provider.GetSpriteRects().ToDictionary(s=>s.name);
        foreach(var frame in frames)
            if(old.TryGetValue(frame.name,out var previous))frame.spriteID=previous.spriteID;
        provider.SetSpriteRects(frames.ToArray());
        var names=provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        names.SetNameFileIdPairs(frames.Select(s=>new SpriteNameFileIdPair(s.name,s.spriteID)));
        provider.Apply();importer.SaveAndReimport();
    }
    private static void Bind(SerializedObject data,string field,Dictionary<string,Sprite> sprites,params string[] names)
    {
        var array=data.FindProperty(field);array.arraySize=names.Length;
        for(int i=0;i<names.Length;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=sprites[names[i]];
    }
    private static IEnumerable<Sprite> SerializedSprites(UnityEngine.Object obj)
    {
        var property=new SerializedObject(obj).GetIterator();
        while(property.Next(true))if(property.propertyType==SerializedPropertyType.ObjectReference&&property.objectReferenceValue is Sprite sprite)yield return sprite;
    }
    private static void Set(UnityEngine.Object obj,string field,UnityEngine.Object value)
    {
        var data=new SerializedObject(obj);data.FindProperty(field).objectReferenceValue=value;
        data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(obj);
    }
}
