using UnityEngine;
using UnityEngine.UI;

/// <summary>One untextured mesh for loose rock chips and the riveted depth pennant.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MineEdgeGraphic : MaskableGraphic
{
    private KatokProximityIndicator.Threat threat;
    private bool showFlag, passed;
    private Vector2 origin;
    private float scale;
    private int frame;

    internal void Draw(KatokProximityIndicator.Threat nextThreat,bool flag,bool newRecord,Vector2 position,float size)
    {
        int nextFrame=Mathf.FloorToInt(Time.time*20f);
        if(frame==nextFrame&&threat==nextThreat&&showFlag==flag&&passed==newRecord&&
           scale==size&&(!flag||position==origin))return;
        threat=nextThreat;showFlag=flag;passed=newRecord;origin=position;scale=size;frame=nextFrame;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if(threat!=KatokProximityIndicator.Threat.Distant)
            DrawDust(vh,threat==KatokProximityIndicator.Threat.Critical);
        if(!showFlag)return;

        // A short piece of rail bolted to a flagpole. Unfurl the saffron cloth at the record.
        Color32 ink=WorkstationPalette.Ink,brass=WorkstationPalette.Amber;
        Color32 cloth=passed?new Color32(100,233,174,255):WorkstationPalette.Orange;
        Color32 shade=passed?new Color32(49,151,117,255):new Color32(172,77,32,255);
        int flutter=(frame/4)%3-1;
        Part(vh,4,-18,128,36,ink);
        Part(vh,8,14,124,2,WorkstationPalette.Rim);
        Part(vh,8,-16,124,2,shade);
        Part(vh,36,-13,2,26,WorkstationPalette.Rim);
        Part(vh,8,-19,4,36,WorkstationPalette.Olive);
        Part(vh,8,-19,2,36,WorkstationPalette.Cream);
        Part(vh,6,16,8,4,ink);
        Part(vh,8,16,4,3,brass);
        Part(vh,12,-2,8,14,cloth);
        Part(vh,20,-4+flutter,6,14,cloth);
        Part(vh,26,-2+flutter,6,14,cloth);
        Part(vh,12,10,8,2,passed?WorkstationPalette.Cream:brass);
        Part(vh,20,-4+flutter,6,3,shade);
        Part(vh,26,-2+flutter,6,2,shade);
        Part(vh,16,-14,8,2,WorkstationPalette.Rim);
    }

    private void Part(VertexHelper vh,float x,float y,float w,float h,Color32 tint) =>
        Quad(vh,origin.x+x*scale,origin.y+y*scale,w*scale,h*scale,tint);

    private void DrawDust(VertexHelper vh,bool urgent)
    {
        Rect r=rectTransform.rect;
        float unit=Mathf.Clamp(Mathf.Min(r.width,r.height)*.0032f,1f,4f);
        int count=urgent?16:8;
        for(int i=0;i<count;i++)
        {
            // Stagger a fixed set of chips on the outside 12% of the viewport.
            float t=Mathf.Repeat(frame*(urgent?.058f:.039f)+i*.38197f,1f);
            float side=(i&1)==0?1:-1;
            float drift=Mathf.Repeat(i*.237f,1f)+.12f*Mathf.Sin(i+5f*t);
            float x=side*r.width*(.48f-drift*.085f);
            float y=r.height*(.44f-(i%3)*.035f-.54f*t*t);
            float w=unit*(1+i%3);
            byte alpha=(byte)((urgent?205:140)*Mathf.Sin(t*Mathf.PI));
            Color32 tint=(i&2)==0?new Color32(207,163,111,alpha):new Color32(244,204,147,alpha);
            Quad(vh,x,y,w,unit*2f,tint);
            if(i%3==2)Quad(vh,x+unit,y-unit,unit*2f,unit,new Color32(125,94,77,alpha));
        }
    }

    private static void Quad(VertexHelper vh,float x,float y,float w,float h,Color32 tint)
    {
        int first=vh.currentVertCount;
        float x0=Mathf.Round(x),y0=Mathf.Round(y),x1=Mathf.Round(x+w),y1=Mathf.Round(y+h);
        vh.AddVert(new Vector3(x0,y0),tint,Vector2.zero);
        vh.AddVert(new Vector3(x0,y1),tint,Vector2.zero);
        vh.AddVert(new Vector3(x1,y1),tint,Vector2.zero);
        vh.AddVert(new Vector3(x1,y0),tint,Vector2.zero);
        vh.AddTriangle(first,first+1,first+2);
        vh.AddTriangle(first,first+2,first+3);
    }
}
