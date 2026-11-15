using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>Pixel-art radio mine and its short travelling signal, matching the authored mine set.</summary>
public static class ConfigureBeaconMine
{
    public const string MinePath="Assets/Art/SuperUpgrades/Mine-Beacon.png";
    public const string SignalPath="Assets/Art/SuperUpgrades/Beacon-Signal.png";
    private static readonly Color32 Ink=new(15,17,30,255),Steel=new(69,79,102,255),Light=new(147,164,183,255),Purple=new(151,61,222,255),Bright=new(224,166,255,255);
    [MenuItem("Drill/Setup beacon mine signal")]
    public static void Setup()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        if(!File.Exists(MinePath))
        {
            var pixels=new Color32[32*32];
            void Box(int x,int y,int w,int h,Color32 color){for(int row=y;row<y+h;row++)for(int col=x;col<x+w;col++)pixels[row*32+col]=color;}
            // Low octagonal base, central radio lens and two short aerials.
            Box(7,5,18,12,Ink);Box(5,7,22,8,Ink);Box(8,7,16,9,Steel);Box(7,8,18,5,Steel);
            Box(9,14,14,1,Light);Box(9,6,14,2,Steel);
            Box(11,8,10,6,Ink);Box(13,9,6,4,Purple);Box(14,11,4,1,Bright);
            Box(8,10,2,2,Light);Box(22,10,2,2,Light);
            Box(14,16,4,11,Ink);Box(15,17,2,9,Steel);Box(15,23,2,3,Purple);Box(15,25,2,1,Bright);
            Box(6,17,3,7,Ink);Box(7,18,1,5,Purple);Box(23,17,3,7,Ink);Box(24,18,1,5,Purple);
            Box(9,23,3,3,Ink);Box(10,24,1,1,Bright);Box(20,23,3,3,Ink);Box(21,24,1,1,Bright);
            Save(MinePath,32,pixels,32);
        }
        if(!File.Exists(SignalPath))
        {
            var pixels=new Color32[64];
            for(int y=0;y<8;y++)for(int x=0;x<8;x++)if(Mathf.Abs(x-3.5f)+Mathf.Abs(y-3.5f)<=3)
                pixels[y*8+x]=new Color32(255,255,255,255);
            Save(SignalPath,8,pixels,8);
        }
        var mine=AssetDatabase.LoadAssetAtPath<Sprite>(MinePath);var signal=AssetDatabase.LoadAssetAtPath<Sprite>(SignalPath);
        var component=UnityEngine.Object.FindFirstObjectByType<RockMines>(FindObjectsInactive.Include);
        if(component==null)throw new InvalidOperationException("Open the game scene first.");
        var data=new SerializedObject(component);data.FindProperty("beaconSprite").objectReferenceValue=mine;data.FindProperty("signalSprite").objectReferenceValue=signal;
        data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(component);
        var tutorial=UnityEngine.Object.FindFirstObjectByType<FirstRunTutorial>(FindObjectsInactive.Include);
        if(tutorial!=null){var t=new SerializedObject(tutorial);t.FindProperty("beaconIllustration").objectReferenceValue=mine;t.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(tutorial);}
        var atlas=AssetDatabase.LoadAssetAtPath<SpriteAtlas>("Assets/Art/Atlases/Gameplay Sprites.spriteatlas");
        if(atlas!=null)
        {
            var packables=atlas.GetPackables();
            foreach(var sprite in new[]{mine,signal})if(Array.IndexOf(packables,sprite)<0)atlas.Add(new UnityEngine.Object[]{sprite});
            EditorUtility.SetDirty(atlas);SpriteAtlasUtility.PackAtlases(new[]{atlas},EditorUserBuildSettings.activeBuildTarget);
        }
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(component.gameObject.scene);EditorSceneManager.SaveScene(component.gameObject.scene);
    }
    private static void Save(string path,int side,Color32[] pixels,int ppu)
    {
        var texture=new Texture2D(side,side,TextureFormat.RGBA32,false);texture.SetPixels32(pixels);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
        importer.spritePixelsPerUnit=ppu;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
    }
}
