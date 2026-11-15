using UnityEngine;
using UnityEngine.U2D.Animation;
using UnityEngine.UI;

// UI adapter for the actual 2D Animation SpriteSkin mesh. Shares the workshop
// atlas and standard UI material; does not need a camera or a render texture.
public sealed class WorkshopMechanicGraphic : MaskableGraphic
{
    private SpriteSkin skin;
    private Sprite sprite;
    private Vector2[] uv;
    private ushort[] triangles;
    private Vector2[] rest;
    private Vector3[] deformed;
    private Rect faceRegion;
    public float Expression { get; set; }
    public override Texture mainTexture=>sprite!=null?sprite.texture:Texture2D.whiteTexture;

    public void Bind(SpriteSkin value,Sprite image,Rect questionRegion)
    {skin=value;sprite=image;uv=image.uv;triangles=image.triangles;rest=image.vertices;deformed=new Vector3[rest.Length];faceRegion=questionRegion;raycastTarget=false;SetAllDirty();}

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();if(sprite==null||skin==null)return;
        Rect r=rectTransform.rect;Vector2 size=WorkshopMechanicAnimation.ReferenceSize;
        if(skin.HasCurrentDeformedVertices())
        {
            int i=0;
            foreach(Vector3 p in skin.GetDeformedVertexPositionData())
            {deformed[i]=new Vector3(r.xMin+p.x/size.x*r.width,r.yMin+p.y/size.y*r.height);mesh.AddVert(deformed[i],color,uv[i]);i++;}
        }
        else for(int i=0;i<rest.Length;i++)
        {deformed[i]=new Vector3(r.xMin+rest[i].x/size.x*r.width,r.yMin+rest[i].y/size.y*r.height);mesh.AddVert(deformed[i],color,uv[i]);}
        for(int i=0;i<triangles.Length;i+=3)mesh.AddTriangle(triangles[i],triangles[i+1],triangles[i+2]);
        if(Expression<=0||faceRegion.width<=0)return;
        // A small expression patch rides on the exact same deformed vertices.
        // The soft boundary stays inside the face, preserving hair and jaw art.
        int offset=mesh.currentVertCount;
        for(int i=0;i<rest.Length;i++)
        {
            float x=rest[i].x+145f,y=1522f-rest[i].y;
            var p=new Vector2((x-304)/320f,1-(y-232)/240f);
            float edge=Mathf.Min((x-337)/14f,(607-x)/14f,(y-247)/12f,(453-y)/12f);
            // At the lower corners, leave the original cheek/jaw outline intact.
            float left=337+Mathf.Max(0,y-383)*.45f,right=607-Mathf.Max(0,y-370)*.55f;
            edge=Mathf.Min(edge,(x-left)/14f,(right-x)/14f);
            Color tint=color;tint.a*=Expression*Mathf.SmoothStep(0,1,Mathf.Clamp01(edge));
            mesh.AddVert(deformed[i],tint,new Vector2(faceRegion.x+Mathf.Clamp01(p.x)*faceRegion.width,faceRegion.y+Mathf.Clamp01(p.y)*faceRegion.height));
        }
        for(int i=0;i<triangles.Length;i+=3)mesh.AddTriangle(offset+triangles[i],offset+triangles[i+1],offset+triangles[i+2]);
    }
}
