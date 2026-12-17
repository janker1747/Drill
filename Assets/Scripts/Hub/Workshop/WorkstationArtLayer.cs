using UnityEngine;
using UnityEngine.UI;

// A separately movable region of the approved illustration. All cutouts share one
// texture; their UVs and meshes are baked in the Editor, not generated during a run.
[AddComponentMenu("Drill/UI/Workstation Art Layer")]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WorkstationArtLayer : MaskableGraphic
{
    [SerializeField] private Texture2D atlas;
    [SerializeField] private Vector2[] positions, coordinates;
    [SerializeField] private int[] triangles;
    [SerializeField] private Color32[] vertexTints;
    public override Texture mainTexture => atlas != null ? atlas : Texture2D.whiteTexture;
    public int VertexCount => positions?.Length ?? 0;
    public Texture2D Atlas=>atlas;
    private Rect lastPlacement,lastRegion,lastBounds;
    private bool placed, lastBlendEdges;

    public void SetAtlas(Texture2D texture)
    {
        atlas=texture;SetAllDirty();
    }

    public void Configure(Texture2D texture, Vector2[] vertices, Vector2[] uv, int[] indices)
    {
        atlas=texture;positions=vertices;coordinates=uv;triangles=indices;vertexTints=null;
        raycastTarget=false;SetAllDirty();
    }

    // Draw only the authored image at its original aspect. A short alpha edge
    // blends into the separate room surround; there are no stretched edge strips.
    public void SetRoomPlacement(Rect placement,Rect region,bool blendEdges=true)
    {
        Rect bounds=rectTransform.rect;
        if(bounds.width<1||bounds.height<1||placement.width<1||placement.height<1)return;
        if(placed&&placement==lastPlacement&&region==lastRegion&&bounds==lastBounds&&blendEdges==lastBlendEdges)return;
        placed=true;lastPlacement=placement;lastRegion=region;lastBounds=bounds;lastBlendEdges=blendEdges;
        float left=Mathf.Max(bounds.xMin,placement.xMin),right=Mathf.Min(bounds.xMax,placement.xMax);
        float bottom=Mathf.Max(bounds.yMin,placement.yMin),top=Mathf.Min(bounds.yMax,placement.yMax);
        if(right<=left||top<=bottom){positions=coordinates=System.Array.Empty<Vector2>();triangles=System.Array.Empty<int>();vertexTints=System.Array.Empty<Color32>();SetVerticesDirty();return;}
        if(!blendEdges)
        {
            var min=new Vector2((left-bounds.xMin)/bounds.width,(bottom-bounds.yMin)/bounds.height);
            var max=new Vector2((right-bounds.xMin)/bounds.width,(top-bounds.yMin)/bounds.height);
            // Sample texel centers at the atlas boundaries so bilinear filtering
            // cannot pull transparent gutter pixels into the opaque room.
            positions=new[]{min,new Vector2(min.x,max.y),max,new Vector2(max.x,min.y)};
            coordinates=new Vector2[4];
            for(int i=0;i<4;i++)
            {
                var point=bounds.min+Vector2.Scale(bounds.size,positions[i]);
                coordinates[i]=region.min+Vector2.Scale(region.size,new Vector2((point.x-placement.xMin)/placement.width,(point.y-placement.yMin)/placement.height));
            }
            triangles=new[]{0,1,2,0,2,3};vertexTints=null;
            raycastTarget=false;SetVerticesDirty();return;
        }
        float fade=placement.width*.14f;
        float fadeLeft=placement.xMin>bounds.xMin+.5f?fade:0,fadeRight=placement.xMax<bounds.xMax-.5f?fade:0;
        float[] x={left,Mathf.Clamp(placement.xMin+fadeLeft,left,right),Mathf.Clamp(placement.xMax-fadeRight,left,right),right};
        float[] y={bottom,Mathf.Clamp(placement.yMax-fade,bottom,top),top};
        positions=new Vector2[12];coordinates=new Vector2[12];triangles=new int[36];vertexTints=new Color32[12];
        for(int row=0;row<3;row++)for(int column=0;column<4;column++)
        {
            int i=row*4+column;
            positions[i]=new Vector2((x[column]-bounds.xMin)/bounds.width,(y[row]-bounds.yMin)/bounds.height);
            coordinates[i]=new Vector2(region.x+Mathf.Clamp01((x[column]-placement.x)/placement.width)*region.width,
                region.y+Mathf.Clamp01((y[row]-placement.y)/placement.height)*region.height);
            float alpha=(fadeLeft>0?Mathf.Clamp01((x[column]-placement.xMin)/fadeLeft):1)
                *(fadeRight>0?Mathf.Clamp01((placement.xMax-x[column])/fadeRight):1)*Mathf.Clamp01((placement.yMax-y[row])/fade);
            vertexTints[i]=new Color32(255,255,255,(byte)Mathf.RoundToInt(alpha*255));
        }
        int at=0;
        for(int row=0;row<2;row++)for(int column=0;column<3;column++)
        {
            int i=row*4+column;triangles[at++]=i;triangles[at++]=i+4;triangles[at++]=i+5;
            triangles[at++]=i;triangles[at++]=i+5;triangles[at++]=i+1;
        }
        raycastTarget=false;SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        if(positions==null||coordinates==null||triangles==null)return;
        Rect rect=rectTransform.rect;
        for(int i=0;i<positions.Length;i++)
            helper.AddVert(new Vector3(rect.xMin+positions[i].x*rect.width,
                rect.yMin+positions[i].y*rect.height),vertexTints!=null&&i<vertexTints.Length?(Color)vertexTints[i]*color:color,coordinates[i]);
        for(int i=0;i<triangles.Length;i+=3)
            helper.AddTriangle(triangles[i],triangles[i+1],triangles[i+2]);
    }
}
