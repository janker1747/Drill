using UnityEngine;
using UnityEngine.UI;

/// <summary>Pixel chevron with a dark outline; no visible button plate.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MobileArrowGraphic : MaskableGraphic
{
    private bool pressed;
    public bool Pressed{get=>pressed;set{if(pressed==value)return;pressed=value;SetVerticesDirty();}}
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        // A down-facing 15x15 chevron, rotated by the RectTransform for the sides.
        bool[,] pixels=new bool[15,15];
        for(int y=3;y<=11;y++)for(int x=1;x<14;x++)
        {int d=Mathf.Abs(x-7);pixels[x,y]=y>=11-d&&y<=13-d;}
        float cell=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)/15f;
        Vector2 origin=rectTransform.rect.center-new Vector2(cell*7.5f,cell*7.5f);
        for(int y=0;y<15;y++)for(int x=0;x<15;x++)
        {
            bool solid=pixels[x,y],outline=false;
            if(!solid)for(int ox=-1;ox<=1;ox++)for(int oy=-1;oy<=1;oy++)
            {int px=x+ox,py=y+oy;if(px>=0&&px<15&&py>=0&&py<15&&pixels[px,py])outline=true;}
            if(!solid&&!outline)continue;
            Color tint=outline?new Color32(3,16,34,235):
                ((y<=6&&Mathf.Abs(x-7)>=5)?new Color32(255,159,24,245):
                (pressed?new Color32(250,208,82,255):new Color32(35,225,239,235)));
            Quad(mesh,new Rect(origin.x+x*cell,origin.y+(14-y)*cell,cell,cell),tint*color);
        }
    }
    private static void Quad(VertexHelper mesh,Rect r,Color c)
    {int n=mesh.currentVertCount;mesh.AddVert(new Vector2(r.xMin,r.yMin),c,Vector2.zero);mesh.AddVert(new Vector2(r.xMin,r.yMax),c,Vector2.zero);mesh.AddVert(new Vector2(r.xMax,r.yMax),c,Vector2.zero);mesh.AddVert(new Vector2(r.xMax,r.yMin),c,Vector2.zero);mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);}
}
