using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

public static class ConfigureEnergyBattery
{
    public static string Setup()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/DrillGame.unity"||scene.isDirty)throw new InvalidOperationException("Open the saved game scene first.");
        const string path="Assets/Art/Powerups/Energy-Battery-v2.png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
        importer.spritePixelsPerUnit=16;importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.maxTextureSize=256;
        importer.SaveAndReimport();Sprite sprite=null;
        foreach(var item in AssetDatabase.LoadAllAssetsAtPath(path))if(item is Sprite s)sprite=s;
        if(sprite==null)throw new InvalidOperationException("Battery sprite not imported.");
        var atlas=AssetDatabase.LoadAssetAtPath<SpriteAtlas>("Assets/Art/Atlases/Encounter Sprites.spriteatlas");
        if(atlas==null)throw new InvalidOperationException("Encounter sprite atlas missing.");
        bool already=false;foreach(var item in atlas.GetPackables())
        {
            if(item==sprite)already=true;
            if(AssetDatabase.GetAssetPath(item)=="Assets/Art/Powerups/Energy-Battery-v1.png")atlas.Remove(new[]{item});
        }
        if(!already)atlas.Add(new UnityEngine.Object[]{sprite});EditorUtility.SetDirty(atlas);
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>(FindObjectsInactive.Include);
        var battery=player.GetComponent<EnergyBatteryPowerup>();if(battery==null)battery=player.gameObject.AddComponent<EnergyBatteryPowerup>();
        var so=new SerializedObject(battery);so.FindProperty("batterySprite").objectReferenceValue=sprite;
        // Preserve the sprite palette and hard pixel edges; the separate pickup aura supplies the glow.
        so.FindProperty("hologramMaterial").objectReferenceValue=null;
        so.FindProperty("plasmaMaterial").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Material>("Assets/2DShaderCollection/Material/Plasma.mat");
        var parts=so.FindProperty("playerParts");parts.arraySize=5;
        string[] names={"body","Face","Drill","RightWheel","LeftWheel"};
        for(int i=0;i<names.Length;i++)
        {
            SpriteRenderer found=null;foreach(var r in player.GetComponentsInChildren<SpriteRenderer>(true))if(r.name==names[i]){found=r;break;}
            if(found==null)throw new InvalidOperationException("Player sprite not found: "+names[i]);
            parts.GetArrayElementAtIndex(i).objectReferenceValue=found;
        }
        so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(battery);
        var tutorial=player.GetComponent<FirstRunTutorial>();
        if(tutorial!=null)
        {
            var tutorialData=new SerializedObject(tutorial);tutorialData.FindProperty("batteryIllustration").objectReferenceValue=sprite;
            tutorialData.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(tutorial);
        }
        SpriteAtlasUtility.PackAtlases(new[]{atlas},EditorUserBuildSettings.activeBuildTarget);AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        return "Pixel battery, pickup aura and plasma configured on player and tutorial.";
    }
}
