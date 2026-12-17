using UnityEngine;

/// <summary>Shared pixel symbols distinguish the two non-directional pilot panels.</summary>
public sealed class PilotPanelMarker : MonoBehaviour
{
    private static Sprite chargeSprite,blastSprite;
    private SpriteRenderer marker;
    private static Sprite Build(bool blast)
    {
        const int side=16;var texture=new Texture2D(side,side,TextureFormat.RGBA32,false);
        texture.filterMode=FilterMode.Point;texture.wrapMode=TextureWrapMode.Clamp;
        var pixels=new Color32[side*side];var background=new Color32(5,22,36,235);
        var ink=blast?new Color32(255,142,54,255):new Color32(88,240,255,255);
        for(int y=0;y<side;y++)for(int x=0;x<side;x++)
        {
            bool inside=x>=2&&x<=13&&y>=2&&y<=13;
            bool symbol=blast ? ((x>=7&&x<=8&&y>=3&&y<=12)||(y>=7&&y<=8&&x>=3&&x<=12)||((x==y||x+y==15)&&x>=4&&x<=11))
                : ((y>=8&&y<=12&&x>=7&&x<=9)||(y>=6&&y<=9&&x>=5&&x<=10)||(y>=3&&y<=6&&x>=6&&x<=8));
            pixels[y*side+x]=symbol?ink:inside?background:new Color32(0,0,0,0);
        }
        texture.SetPixels32(pixels);texture.Apply();return Sprite.Create(texture,new Rect(0,0,side,side),new Vector2(.5f,.5f),16);
    }
    public void Show(SpriteRenderer surface,PilotDefinition.PanelKind kind)
    {
        if(marker==null)
        {
            var child=new GameObject("Panel symbol");child.transform.SetParent(surface.transform,false);child.transform.localPosition=new Vector3(0,0,-.01f);
            child.transform.localScale=Vector3.one*.65f;marker=child.AddComponent<SpriteRenderer>();
        }
        marker.sortingLayerID=surface.sortingLayerID;marker.sortingOrder=surface.sortingOrder+1;
        marker.enabled=kind!=PilotDefinition.PanelKind.Dash;
        if(kind==PilotDefinition.PanelKind.Charge){if(chargeSprite==null)chargeSprite=Build(false);marker.sprite=chargeSprite;}
        else if(kind==PilotDefinition.PanelKind.Explosion){if(blastSprite==null)blastSprite=Build(true);marker.sprite=blastSprite;}
    }
}
