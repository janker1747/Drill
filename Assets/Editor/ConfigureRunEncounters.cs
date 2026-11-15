using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

public static class ConfigureRunEncounters
{
    [MenuItem("Drill/Setup run encounters")]
    public static void Setup()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/DrillGame.unity"||scene.isDirty)throw new InvalidOperationException("Open the saved DrillGame scene first.");
        const string image="Assets/Art/Encounters/Cargo-Container-v1.png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(image);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;
        importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.maxTextureSize=256;
#pragma warning disable 618
        importer.spritesheet=new[]{new SpriteMetaData{name="Cargo Container",rect=new Rect(432,192,672,640),alignment=(int)SpriteAlignment.Center,pivot=new Vector2(.5f,.5f)}};
#pragma warning restore 618
        importer.SaveAndReimport();
        Sprite cargo=null;foreach(var item in AssetDatabase.LoadAllAssetsAtPath(image))if(item is Sprite sprite)cargo=sprite;
        if(cargo==null)throw new InvalidOperationException("Cargo sprite missing.");
        const string relayImage="Assets/Art/Encounters/Charge-Relay-v1.png";
        var relayImporter=(TextureImporter)AssetImporter.GetAtPath(relayImage);
        relayImporter.textureType=TextureImporterType.Sprite;relayImporter.spriteImportMode=SpriteImportMode.Multiple;
        relayImporter.filterMode=FilterMode.Point;relayImporter.mipmapEnabled=false;relayImporter.alphaIsTransparency=true;relayImporter.maxTextureSize=256;
#pragma warning disable 618
        relayImporter.spritesheet=new[]{new SpriteMetaData{name="Charge Relay",rect=new Rect(220,200,814,850),alignment=(int)SpriteAlignment.Center,pivot=new Vector2(.5f,.5f)}};
#pragma warning restore 618
        relayImporter.SaveAndReimport();
        Sprite relay=null;foreach(var item in AssetDatabase.LoadAllAssetsAtPath(relayImage))if(item is Sprite sprite)relay=sprite;
        if(relay==null)throw new InvalidOperationException("Charge relay sprite missing.");
        const string atlasPath="Assets/Art/Atlases/Encounter Sprites.spriteatlas";
        var atlas=AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
        if(atlas==null){atlas=new SpriteAtlas();atlas.SetIncludeInBuild(true);atlas.SetPackingSettings(new SpriteAtlasPackingSettings{enableRotation=false,enableTightPacking=false,padding=2});atlas.SetTextureSettings(new SpriteAtlasTextureSettings{filterMode=FilterMode.Point,sRGB=true});atlas.SetPlatformSettings(new TextureImporterPlatformSettings{maxTextureSize=512,format=TextureImporterFormat.Automatic,textureCompression=TextureImporterCompression.CompressedHQ,compressionQuality=100});AssetDatabase.CreateAsset(atlas,atlasPath);atlas.Add(new UnityEngine.Object[]{cargo,relay});}
        else {var packed=atlas.GetPackables();bool hasRelay=false;foreach(var item in packed)if(item==relay)hasRelay=true;if(!hasRelay)atlas.Add(new UnityEngine.Object[]{relay});var platform=atlas.GetPlatformSettings("DefaultTexturePlatform");platform.maxTextureSize=512;atlas.SetPlatformSettings(platform);EditorUtility.SetDirty(atlas);}
        var grid=UnityEngine.Object.FindFirstObjectByType<RockGridSpawner>(FindObjectsInactive.Include);
        var director=grid.GetComponent<RunEncounterDirector>();if(director==null)director=grid.gameObject.AddComponent<RunEncounterDirector>();
        var serialized=new SerializedObject(director);
        serialized.FindProperty("grid").objectReferenceValue=grid;
        serialized.FindProperty("player").objectReferenceValue=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>(FindObjectsInactive.Include);
        serialized.FindProperty("worldCamera").objectReferenceValue=Camera.main;
        serialized.FindProperty("economy").objectReferenceValue=UnityEngine.Object.FindFirstObjectByType<RockEconomy>(FindObjectsInactive.Include);
        serialized.FindProperty("cargoSprite").objectReferenceValue=cargo;
        serialized.FindProperty("relaySprite").objectReferenceValue=relay;
        serialized.FindProperty("markerSprite").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Economy/RockEffectRing.png");
        const string digSheet="Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/DigAssets_Sheet-export.png";
        foreach(var item in AssetDatabase.LoadAllAssetsAtPath(digSheet))
        {
            if(!(item is Sprite sprite))continue;
            if(sprite.name=="DigAssets_Sheet-export_70")serialized.FindProperty("forkCrystalSprite").objectReferenceValue=sprite;
            if(sprite.name=="DigAssets_Sheet-export_18")serialized.FindProperty("unstableDepositSprite").objectReferenceValue=sprite;
        }
        serialized.FindProperty("sparksEffect").objectReferenceValue=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Impacts/CFXR Sparks Impact.prefab");
        serialized.FindProperty("encounterFont").objectReferenceValue=AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/PixeloidSans-Bold SDF.asset");
        serialized.FindProperty("coinSprite").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Economy/Coin.png");
        var catalog=(RockCatalog)new SerializedObject(grid).FindProperty("catalog").objectReferenceValue;
        var experience=catalog.Get(1);var renderer=experience.Prefab.GetComponentInChildren<SpriteRenderer>();
        serialized.FindProperty("experienceSprite").objectReferenceValue=renderer.sprite;
        var cracks=serialized.FindProperty("crackSprites");cracks.arraySize=4;for(int i=0;i<4;i++)cracks.GetArrayElementAtIndex(i).objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Terrain/RockCrack"+(i+1)+".png");
        serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(director);
        ConfigureEncounterPrefabs.Setup();
        SpriteAtlasUtility.PackAtlases(new[]{atlas},EditorUserBuildSettings.activeBuildTarget);AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Debug.Log("Run encounter art and scene setup complete.");
    }
}
