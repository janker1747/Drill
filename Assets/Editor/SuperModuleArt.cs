using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Native pixel art: inset mechanical modules, clipped to the unmodified drill silhouette.</summary>
public static class SuperModuleArt
{
    const string Folder="Assets/Art/SuperUpgrades";
    static readonly Color32 Ink=new Color32(15,17,30,255), Dark=new Color32(35,40,59,255), Metal=new Color32(69,79,102,255), Light=new Color32(147,164,183,255), Orange=new Color32(239,112,7,255), Amber=new Color32(255,191,52,255), Cyan=new Color32(28,194,213,255), Ice=new Color32(167,239,242,255);
    public static void Generate()=>Generate(false);
    public static void Generate(bool overwrite) =>
        GenerateModules(new[]{"Module-Launch","Module-Double-1","Module-Double-2","Module-Freeze-1","Module-Freeze-2"}, overwrite);
    public static void GenerateRicochet() =>
        GenerateModules(new[]{"Module-Double-1","Module-Double-2"}, true);
    private static void GenerateModules(string[] names,bool overwrite)
    {
        Directory.CreateDirectory(Folder);
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>(FindObjectsInactive.Include);
        bool[] silhouette=null;
        foreach(string name in names)
        {
            string path=Folder+"/"+name+".png";
            if(File.Exists(path)&&!overwrite)continue;
            if(silhouette==null)
            {
                if(player==null)throw new InvalidOperationException("Open the scene with the authored player before drawing fitted modules.");
                silhouette=CaptureSilhouette(player);
            }
            var t=new Texture2D(48,48,TextureFormat.RGBA32,false);var p=new Color32[48*48];
            if(name=="Module-Launch")Launch(p);
            else if(name.StartsWith("Module-Double"))Ricochet(p,name.EndsWith("2"));
            else Freeze(p,name.EndsWith("2"));
            for(int i=0;i<p.Length;i++)if(!silhouette[i])p[i]=new Color32();
            t.SetPixels32(p);t.Apply();File.WriteAllBytes(path,t.EncodeToPNG());UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=16;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.alphaIsTransparency=true;importer.SaveAndReimport();
        }
    }
    static void Box(Color32[] p,int x,int y,int w,int h,Color32 c){for(int yy=y;yy<y+h;yy++)for(int xx=x;xx<x+w;xx++)if(xx>=0&&xx<48&&yy>=0&&yy<48)p[yy*48+xx]=c;}
    static void Housing(Color32[] p,int x,int y,int w,int h)
    {
        // Chamfered silhouette, an inset face and one-pixel metal bevels.
        Box(p,x+1,y,w-2,h,Ink);Box(p,x,y+1,w,h-2,Ink);
        Box(p,x+1,y+1,w-2,h-2,Dark);
        Box(p,x+2,y+h-2,w-4,1,Light);Box(p,x+1,y+2,1,h-4,Metal);
        Box(p,x+2,y+1,w-4,1,Metal);
    }
    static void Launch(Color32[] p)
    {
        // Two recessed engine pods sit on the orange rear shoulders, around the ice cassette.
        foreach(int x in new[]{9,30})
        {
            Housing(p,x,33,9,11);
            Box(p,x+2,40,5,2,Orange);Box(p,x+2,41,4,1,Amber);
            Box(p,x+2,36,5,4,Ink);Box(p,x+3,37,3,2,Metal);
            Box(p,x+3,38,3,1,Light);
            Box(p,x+2,34,5,2,Metal);Box(p,x+3,34,3,1,Ink);
            Box(p,x+1,39,1,1,Light);Box(p,x+7,39,1,1,Metal);
        }
    }
    static void Ricochet(Color32[] p,bool firing)
    {
        // Armored cartridge on the right side, with a forward-facing muzzle.
        Housing(p,34,15,11,15);
        Box(p,36,26,7,2,Orange);Box(p,37,27,5,1,Amber);
        Box(p,36,19,7,6,Ink);
        Box(p,38,20,4,4,firing?Amber:Orange);
        Box(p,39,21,2,3,firing?new Color32(255,244,178,255):Amber);
        Box(p,37,13,6,6,Ink);Box(p,38,14,4,4,Metal);
        Box(p,39,14,2,2,firing?Amber:Dark);
        Box(p,35,22,1,1,Light);Box(p,43,22,1,1,Light);
    }
    static void Freeze(Color32[] p,bool active)
    {
        // A low-profile coolant cassette. All illumination remains inside its metal case.
        Housing(p,19,36,10,9);
        Box(p,21,39,6,4,new Color32(16,88,111,255));
        Box(p,22,40,4,2,active?Cyan:new Color32(25,139,159,255));
        Box(p,23,39,1,4,active?new Color32(224,252,248,255):Ice);
        Box(p,22,40,4,1,Ice);
        Box(p,21,37,6,1,Ink);Box(p,22,37,1,1,Metal);Box(p,25,37,1,1,Metal);
        Box(p,20,42,1,1,Light);Box(p,27,42,1,1,Metal);
    }

    /// <summary>Checks full pixel footprints against core sprites, excluding passive equipment and effects.</summary>
    public static bool[] CaptureSilhouette(PlayerSystem player)
    {
        var sources=new List<SpriteRenderer>();
        var textures=new Dictionary<string,Texture2D>();
        foreach(var renderer in player.GetComponentsInChildren<SpriteRenderer>(true))
            if(renderer.sprite!=null&&(renderer.name=="body"||renderer.name=="Face"||renderer.name=="Drill"||renderer.name=="LeftWheel"||renderer.name=="RightWheel"))sources.Add(renderer);
        try
        {
            foreach(var renderer in sources)
            {
                string path=AssetDatabase.GetAssetPath(renderer.sprite);
                if(textures.ContainsKey(path))continue;
                var texture=new Texture2D(2,2);texture.LoadImage(File.ReadAllBytes(path));textures.Add(path,texture);
            }
            bool Covers(Vector2 point)
            {
                var world=player.transform.TransformPoint(point);
                foreach(var renderer in sources)
                {
                    var s=renderer.sprite;var local=renderer.transform.InverseTransformPoint(world);
                    float sx=s.pivot.x+(renderer.flipX?-local.x:local.x)*s.pixelsPerUnit;
                    float sy=s.pivot.y+(renderer.flipY?-local.y:local.y)*s.pixelsPerUnit;
                    if(sx<0||sy<0||sx>=s.rect.width||sy>=s.rect.height)continue;
                    if(textures[AssetDatabase.GetAssetPath(s)].GetPixel((int)s.rect.x+(int)sx,(int)s.rect.y+(int)sy).a>.5f)return true;
                }
                return false;
            }
            var mask=new bool[48*48];
            for(int y=0;y<48;y++)for(int x=0;x<48;x++)
            {
                var center=new Vector2((x+.5f-24)/16f,(y+.5f-24)/16f);
                const float corner=.49f/16f;
                mask[y*48+x]=Covers(center)&&Covers(center+new Vector2(-corner,-corner))&&Covers(center+new Vector2(-corner,corner))&&Covers(center+new Vector2(corner,-corner))&&Covers(center+new Vector2(corner,corner));
            }
            return mask;
        }
        finally{foreach(var texture in textures.Values)UnityEngine.Object.DestroyImmediate(texture);}
    }
}
