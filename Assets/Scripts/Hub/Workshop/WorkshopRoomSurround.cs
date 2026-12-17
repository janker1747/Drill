using UnityEngine;
using UnityEngine.UI;

// Tiles clean patches from the same room illustration at the original texel
// scale. Mirrored edges join continuously, including the floor on wide screens.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WorkshopRoomSurround : MaskableGraphic
{
    [SerializeField] private Rect placement;
    [SerializeField] private Rect atlasRegion;
    [SerializeField] private WorkstationArtLayer room;
    [SerializeField] private Vector2 sourceSize = new Vector2(992,1586);
    [SerializeField] private Rect wallPatch = new Rect(0,646,620,940);
    [SerializeField] private Rect floorPatch = new Rect(0,0,992,128);
    [SerializeField] private float floorLine = 188;
    private Texture2D atlas;
    private Texture2D Atlas=>atlas!=null?atlas:room!=null?room.Atlas:null;
    public override Texture mainTexture=>Atlas!=null?Atlas:Texture2D.whiteTexture;
    public void Configure(Rect region,WorkstationArtLayer source){atlasRegion=region;room=source;raycastTarget=false;SetAllDirty();}
    public void SetAtlas(Texture2D value){atlas=value;SetAllDirty();}
    public void SetPlacement(Rect value)
    {if(placement==value)return;placement=value;raycastTarget=false;SetVerticesDirty();}

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();if(Atlas==null||placement.width<1)return;
        Rect bounds=rectTransform.rect;
        float scale=placement.width/sourceSize.x;
        float floorY=Mathf.Clamp(placement.y+floorLine*scale,bounds.yMin,bounds.yMax);
        Tile(mesh,new Rect(bounds.xMin,floorY,bounds.width,bounds.yMax-floorY),
            wallPatch,scale,new Vector2(placement.x,placement.y+wallPatch.y*scale));
        var floor=new Rect(bounds.xMin,bounds.yMin,bounds.width,floorY-bounds.yMin);
        Floor(mesh,floor,scale);
    }
    private void Floor(VertexHelper mesh,Rect bounds,float scale)
    {
        if(bounds.height<=0)return;
        float step=floorPatch.width*scale;
        int left=Mathf.FloorToInt((bounds.xMin-placement.x)/step),right=Mathf.CeilToInt((bounds.xMax-placement.x)/step);
        var source=floorPatch;
        for(int x=left;x<right;x++)
        {
            float start=placement.x+x*step,x0=Mathf.Max(start,bounds.xMin),x1=Mathf.Min(start+step,bounds.xMax);
            float u0=(x0-start)/step,u1=(x1-start)/step;
            if((x&1)!=0){u0=1-u0;u1=1-u1;}
            int i=mesh.currentVertCount;
            mesh.AddVert(new Vector3(x0,bounds.yMin),color,UV(source,u0,0));
            mesh.AddVert(new Vector3(x0,bounds.yMax),color,UV(source,u0,1));
            mesh.AddVert(new Vector3(x1,bounds.yMax),color,UV(source,u1,1));
            mesh.AddVert(new Vector3(x1,bounds.yMin),color,UV(source,u1,0));
            mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
        }
    }

    private void Tile(VertexHelper mesh,Rect bounds,Rect source,float scale,Vector2 origin)
    {
        if(bounds.width<=0||bounds.height<=0)return;
        Vector2 step=source.size*scale;
        int left=Mathf.FloorToInt((bounds.xMin-origin.x)/step.x),right=Mathf.CeilToInt((bounds.xMax-origin.x)/step.x);
        int bottom=Mathf.FloorToInt((bounds.yMin-origin.y)/step.y),top=Mathf.CeilToInt((bounds.yMax-origin.y)/step.y);
        for(int y=bottom;y<top;y++)for(int x=left;x<right;x++)
        {
            Vector2 start=origin+new Vector2(x*step.x,y*step.y);
            float x0=Mathf.Max(start.x,bounds.xMin),x1=Mathf.Min(start.x+step.x,bounds.xMax);
            float y0=Mathf.Max(start.y,bounds.yMin),y1=Mathf.Min(start.y+step.y,bounds.yMax);
            if(x1<=x0||y1<=y0)continue;
            float u0=(x0-start.x)/step.x,u1=(x1-start.x)/step.x,v0=(y0-start.y)/step.y,v1=(y1-start.y)/step.y;
            if((x&1)!=0){u0=1-u0;u1=1-u1;}if((y&1)!=0){v0=1-v0;v1=1-v1;}
            int i=mesh.currentVertCount;
            mesh.AddVert(new Vector3(x0,y0),color,UV(source,u0,v0));
            mesh.AddVert(new Vector3(x0,y1),color,UV(source,u0,v1));
            mesh.AddVert(new Vector3(x1,y1),color,UV(source,u1,v1));
            mesh.AddVert(new Vector3(x1,y0),color,UV(source,u1,v0));
            mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
        }
    }
    private Vector2 UV(Rect source,float u,float v)=>new Vector2(
        atlasRegion.x+(source.x+source.width*u)/sourceSize.x*atlasRegion.width,
        atlasRegion.y+(source.y+source.height*v)/sourceSize.y*atlasRegion.height);
}
