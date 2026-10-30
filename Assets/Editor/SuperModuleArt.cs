using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Pixel-sized physical attachments on a transparent 48x48 cell-sized canvas.</summary>
public static class SuperModuleArt
{
    const string Folder="Assets/Art/SuperUpgrades";
    static readonly Color32 Ink=new Color32(10,15,27,255), Dark=new Color32(27,36,52,255), Metal=new Color32(72,87,105,255), Light=new Color32(167,188,205,255), Orange=new Color32(255,138,14,255), Amber=new Color32(255,197,56,255), Cyan=new Color32(25,205,233,255), Ice=new Color32(164,244,255,255);
    public static void Generate()=>Generate(false);
    public static void Generate(bool overwrite)
    {
        Directory.CreateDirectory(Folder);
        foreach(string name in new[]{"Module-Launch","Module-Double-1","Module-Double-2","Module-Freeze-1","Module-Freeze-2"})
        {
            string path=Folder+"/"+name+".png";
            if(File.Exists(path)&&!overwrite)continue;
            var t=new Texture2D(48,48,TextureFormat.RGBA32,false);var p=new Color32[48*48];
            if(name=="Module-Launch")Launch(p);
            else if(name.StartsWith("Module-Double"))Double(p,name.EndsWith("2"));
            else Freeze(p,name.EndsWith("2"));
            t.SetPixels32(p);t.Apply();File.WriteAllBytes(path,t.EncodeToPNG());Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=16;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.alphaIsTransparency=true;importer.SaveAndReimport();
        }
    }
    static void Box(Color32[] p,int x,int y,int w,int h,Color32 c){for(int yy=y;yy<y+h;yy++)for(int xx=x;xx<x+w;xx++)if(xx>=0&&xx<48&&yy>=0&&yy<48)p[yy*48+xx]=c;}
    static void Launch(Color32[] p)
    {
        // Two inset thrusters flank the frost dispenser.
        foreach(int x in new[]{12,30})
        {
            Box(p,x,38,6,9,Ink);Box(p,x+1,39,4,7,Dark);Box(p,x+1,40,4,4,Orange);
            Box(p,x+2,41,2,2,Amber);Box(p,x+1,44,4,2,Metal);Box(p,x+2,45,2,1,Light);
            Box(p,x+1,38,4,1,Metal);
        }
    }
    static void Double(Color32[] p,bool extended)
    {
        foreach(int x in new[]{2,41})
        {
            Box(p,x,14,5,20,Ink);Box(p,x+1,15,3,18,Dark);
            Box(p,x+1,15,3,5,Metal);Box(p,x+1,29,3,4,Metal);
            Box(p,x+2,20,1,9,Light);Box(p,x+1,extended?24:21,3,3,Cyan);
            Box(p,x+1,31,3,1,Light);
        }
    }
    static void Freeze(Color32[] p,bool active)
    {
        Box(p,20,39,8,8,Ink);Box(p,21,40,6,6,Dark);Box(p,22,44,4,2,Metal);
        Box(p,22,41,4,3,active?Cyan:new Color32(16,101,140,255));
        Box(p,23,41,1,4,Ice);Box(p,22,42,4,1,Ice);
        Box(p,21,39,6,1,Metal);if(active){Box(p,19,44,1,2,Ice);Box(p,28,44,1,2,Ice);}
    }
}
