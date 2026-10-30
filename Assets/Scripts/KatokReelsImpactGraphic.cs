using UnityEngine;
using UnityEngine.UI;

/// <summary>Small reusable pixel accents: no particles, materials or per-spin objects.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class KatokReelsImpactGraphic : MaskableGraphic
{
    float arrival,result;
    Vector3 stops;
    Color resultTint;
    int rank;
    public void SetState(float entrance,Vector3 reels,float outcome,Color tint,int strength)
    {
        if(arrival==entrance&&stops==reels&&result==outcome&&resultTint==tint&&rank==strength)return;
        arrival=entrance;stops=reels;result=outcome;resultTint=tint;rank=strength;SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();Rect r=rectTransform.rect;
        Color cyan=new Color32(76,239,255,255);
        float flash=Mathf.Max(arrival,result);
        if(flash>0)
        {
            Color c=result>arrival?resultTint:cyan;c.a=flash*.85f;
            Quad(vh,r.xMin+2,r.yMin+4,2,r.height-8,c);Quad(vh,r.xMax-4,r.yMin+4,2,r.height-8,c);
            Quad(vh,r.xMin+4,r.yMin+2,r.width-8,2,c);Quad(vh,r.xMin+4,r.yMax-4,r.width-8,2,c);
            // Short streaks trail the arriving frame; chips burst from its corners.
            float progress=1-flash;
            for(int side=-1;side<=1;side+=2)
            for(int row=0;row<3;row++)
            {
                float y=r.yMin+24+row*92;
                float distance=4+progress*(rank==2?20:12);
                float x=side<0?r.xMin-distance:r.xMax+distance;
                Quad(vh,x,y+side*progress*9,Mathf.Max(1,Mathf.Round(7*flash)),2,c);
            }
        }
        for(int i=0;i<3;i++)
        {
            float pulse=stops[i];if(pulse<=0)continue;
            Color c=Color.Lerp(cyan,Color.white,pulse);c.a=pulse;
            float y=70-i*58;
            Quad(vh,r.xMin+8,y-25,52,2,c);
            Quad(vh,r.xMin+6,y-22,2,Mathf.Round(15*pulse),c);
        }
    }
    static void Quad(VertexHelper vh,float x,float y,float w,float h,Color c)
    {
        int n=vh.currentVertCount;
        vh.AddVert(new Vector3(x,y),c,Vector2.zero);vh.AddVert(new Vector3(x,y+h),c,Vector2.zero);
        vh.AddVert(new Vector3(x+w,y+h),c,Vector2.zero);vh.AddVert(new Vector3(x+w,y),c,Vector2.zero);
        vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
    }
}
