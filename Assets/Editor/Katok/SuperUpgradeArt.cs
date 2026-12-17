using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Authored 32-pixel transparent equipment sprites, imported as point-filtered sprites.</summary>
public static class SuperUpgradeArt
{
    public const string Folder="Assets/Art/SuperUpgrades";
    public static string SpritePath(string name)
    {
        string folder = name.StartsWith("Mine-") ? "Assets/Art/Hazards/Mines"
            : name.StartsWith("Fire-") ? "Assets/Art/Hazards/Effects" : Folder;
        return folder + "/" + name + ".png";
    }

    private static readonly Color32 Dark=new Color32(10,15,27,255),Edge=new Color32(24,31,47,255),Steel=new Color32(66,82,103,255),Light=new Color32(143,167,185,255),White=new Color32(223,242,244,255);
    public static void Generate()
        => GenerateSprites(new[]{"Mine-Area","Mine-Speed","Mine-Fire","Mine-Freeze","Icon-Launch","Icon-Double","Icon-Freeze","Fire-1","Fire-2"},false);
    public static void GenerateRicochet()
        => GenerateSprites(new[]{"Icon-Double"},true);
    private static void GenerateSprites(string[] names,bool overwrite)
    {
        foreach(string name in names)
        {
            string path = SpritePath(name);
            if (File.Exists(path) && !overwrite) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var t=new Texture2D(32,32,TextureFormat.RGBA32,false);var px=new Color32[1024];
            if(name.StartsWith("Mine"))DrawMine(px,name);
            else if(name.StartsWith("Icon"))DrawIcon(px,name);
            else DrawFire(px,name.EndsWith("2"));
            t.SetPixels32(px);t.Apply();File.WriteAllBytes(path,t.EncodeToPNG());Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.alphaIsTransparency=true;importer.SaveAndReimport();
        }
    }
    private static void Pixel(Color32[] p,int x,int y,Color32 c){if(x>=0&&x<32&&y>=0&&y<32)p[y*32+x]=c;}
    private static void Box(Color32[] p,int x,int y,int w,int h,Color32 c){for(int yy=y;yy<y+h;yy++)for(int xx=x;xx<x+w;xx++)Pixel(p,xx,yy,c);}
    private static void DrawMine(Color32[] p,string name)
    {
        Color32 accent=name=="Mine-Area"?new Color32(255,180,42,255):name=="Mine-Speed"?new Color32(109,231,63,255):name=="Mine-Fire"?new Color32(245,77,36,255):new Color32(54,216,248,255);
        Color32 glow=name=="Mine-Fire"?new Color32(255,199,80,255):White;
        for(int y=3;y<29;y++)for(int x=2;x<30;x++)
        {
            int dx=x-16,dy=y-16;int d=dx*dx*7+dy*dy*9;
            if(d<1350)Pixel(p,x,y,Dark);
            if(d<1070)Pixel(p,x,y,y>16?Light:Steel);
            if(d<790)Pixel(p,x,y,Edge);
            if(d<560)Pixel(p,x,y,accent);
            if(d<300)Pixel(p,x,y,name=="Mine-Fire"?new Color32(151,41,28,255):Steel);
        }
        Box(p,5,23,6,2,White);Box(p,22,8,4,2,Dark);Box(p,5,10,3,3,Dark);Box(p,24,20,3,3,Dark);
        Box(p,7,11,2,2,Light);Box(p,24,21,2,2,Light);
        if(name=="Mine-Area") {Box(p,15,11,3,10,glow);Box(p,11,15,11,3,glow);}
        else if(name=="Mine-Speed") {for(int y=11;y<21;y++){int x=12+Mathf.Abs(y-16)/2;Box(p,x,y,3,1,glow);Box(p,x+5,y,3,1,glow);}}
        else if(name=="Mine-Fire") {for(int y=11;y<22;y++){int half=Mathf.Max(1,(21-y)/3);Box(p,16-half,y,half*2+1,1,glow);}}
        else {Box(p,15,10,2,12,White);Box(p,10,15,12,2,White);for(int i=0;i<7;i++){Pixel(p,12+i,12+i,White);Pixel(p,18-i,12+i,White);}}
    }
    private static void DrawIcon(Color32[] p,string name)
    {
        Color32 accent=name=="Icon-Launch"?new Color32(255,166,31,255):name=="Icon-Double"?new Color32(63,221,245,255):new Color32(109,223,255,255);
        Box(p,2,2,28,28,Dark);Box(p,4,4,24,24,Steel);Box(p,5,5,22,22,Edge);Box(p,6,24,20,2,Light);Box(p,6,6,20,2,new Color32(21,46,65,255));
        if(name=="Icon-Launch")
        {for(int y=10;y<24;y++){int half=Mathf.Clamp((24-y)/3,1,5);Box(p,16-half,y,half*2,1,y<13?accent:White);}Box(p,14,8,4,4,accent);}
        else if(name=="Icon-Double")
        {
            var orange=new Color32(247,137,24,255);
            var gold=new Color32(255,210,91,255);
            Box(p,11,12,8,12,Dark);Box(p,12,13,6,10,orange);
            Box(p,14,14,3,8,gold);Box(p,13,11,4,2,orange);Box(p,14,9,2,2,gold);
            Box(p,20,14,2,2,Light);Box(p,22,12,2,2,Light);Box(p,24,14,2,2,Light);
        }
        else
        {Box(p,15,9,2,15,accent);Box(p,9,15,15,2,accent);for(int i=0;i<11;i++){Box(p,10+i,10+i,2,1,White);Box(p,20-i,10+i,2,1,White);}}
    }
    private static void DrawFire(Color32[] p,bool second)
    {
        for(int y=3;y<29;y++)for(int x=3;x<29;x++)
        {
            float yy=(y-3)/26f;int center=15+(second?1:-1)*(y>14?2:0);float width=(1-yy)*10+(y<10?2:0);
            if(Mathf.Abs(x-center)>width||((x+y+(second?2:0))%13==0&&y>18))continue;
            Color32 c=y<9?new Color32(255,225,88,255):y<17?new Color32(255,154,29,255):new Color32(224,72,27,255);
            if(Mathf.Abs(x-center)>width-2)c=new Color32(114,38,23,255);Pixel(p,x,y,c);
        }
    }
}
