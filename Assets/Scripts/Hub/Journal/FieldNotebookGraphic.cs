using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// The notebook is drawn in canvas units so its binding, rules and paper edges stay crisp
// at both page sizes without stretching a background texture.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class FieldNotebookGraphic : MaskableGraphic, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public enum Part { Cover, Leaf, Binding, Sample, Note, Tab, Close, Fold, Journal, Unread }
    public Part part;
    public int arrowDirection;
    private bool pressed;
    private float paperBottom=60;
    internal void SetPaperBottom(float value)
    {
        if(paperBottom==value)return;
        paperBottom=value;
        SetVerticesDirty();
    }
    public void OnPointerDown(PointerEventData e){pressed=true;SetVerticesDirty();}
    public void OnPointerUp(PointerEventData e){pressed=false;SetVerticesDirty();}
    public void OnPointerExit(PointerEventData e){pressed=false;SetVerticesDirty();}
    protected override void OnDisable(){pressed=false;base.OnDisable();}
    private static readonly Color32 Edge=new(22,32,37,255),
        Seam=new(83,117,111,255), Stock=new(239,225,187,255), Rule=new(216,207,178,255),
        Brass=new(206,153,77,255), Metal=new(166,187,178,255);
    // Match the workshop housing while keeping the paper and its tabs in their own materials.
    private static readonly Color32 CoverInk=WorkstationPalette.Ink, CoverFace=WorkstationPalette.Face,
        CoverRim=WorkstationPalette.Rim, CoverLight=WorkstationPalette.Olive, CoverAccent=WorkstationPalette.Orange;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var r=rectTransform.rect;
        float l=r.xMin,b=r.yMin,w=r.width,h=r.height,t=r.yMax;
        if(w<1||h<1)return;
        float depression=pressed?2:0;
        void Bar(float x,float y,float width,float height,Color32 ink)
        {
            int i=mesh.currentVertCount;Color32 c=(Color)ink*color;
            mesh.AddVert(new Vector2(x,y),c,Vector2.zero);
            mesh.AddVert(new Vector2(x,y+height),c,Vector2.zero);
            mesh.AddVert(new Vector2(x+width,y+height),c,Vector2.zero);
            mesh.AddVert(new Vector2(x+width,y),c,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
        }
        switch(part)
        {
            case Part.Cover:
                Bar(l+4,b-3,w,h, new Color32(29,26,32,180));
                Bar(l,b,w,h,CoverInk);Bar(l+3,b+3,w-6,h-6,CoverFace);
                for(float x=l+10;x<r.xMax-10;x+=12){Bar(x,t-9,6,1,CoverRim);Bar(x,b+6,6,1,CoverRim);}
                Bar(l+5,t-4,w-10,1,CoverLight);
                for(int i=0;i<2;i++)
                {
                    float x=i==0?l+3:r.xMax-13;
                    Bar(x,t-5,10,3,CoverAccent);
                    Bar(i==0?l+3:r.xMax-6,t-13,3,10,CoverAccent);
                }
                Bar(l+9,b+paperBottom-9,w-18,h-paperBottom-35,new Color32(115,102,76,255));
                for(int i=0;i<3;i++)Bar(l+12,b+paperBottom-8+3*i,w-24,2,Stock);
                break;
            case Part.Leaf:
                Bar(l,b,w,h,Stock);
                for(float y=t-52;y>b+9;y-=22)Bar(l+6,y,w-12,1,Rule);
                Bar(l+10,b+3,1,h-6,new Color32(199,143,115,255));
                Bar(l,t-2,w,2,new Color32(255,245,215,255));
                Bar(l,b,w,2,new Color32(183,157,115,255));break;
            case Part.Binding:
                int rings=Mathf.Clamp(Mathf.RoundToInt(w/57),5,15);
                for(int i=0;i<rings;i++)
                {
                    float x=Mathf.Round(l+(i+.5f)*w/rings);
                    Bar(x-6,b,13,7,new Color32(156,130,94,255));Bar(x-4,b+2,9,5,Edge);
                    Bar(x-5,b+4,5,21,Edge);Bar(x-3,b+24,10,5,Edge);Bar(x+4,b+15,5,11,Edge);
                    Bar(x-3,b+5,3,18,Metal);Bar(x-1,b+23,6,3,new Color32(224,226,195,255));
                    Bar(x+5,b+16,2,8,Seam);
                }
                break;
            case Part.Sample:
                Bar(l,b,w,h,new Color32(163,145,113,255));Bar(l+2,b+3,w-4,h-5,Edge);
                Bar(l+6,b+7,w-12,h-13,new Color32(34,58,64,255));
                var grid=new Color32(43,72,75,255);
                for(float x=l+18;x<r.xMax-8;x+=22)Bar(x,b+8,1,h-16,grid);
                for(float y=b+18;y<t-8;y+=22)Bar(l+8,y,w-16,1,grid);
                Bar(l+10,t-5,26,7,Brass);Bar(r.xMax-36,b-1,26,7,Brass);break;
            case Part.Note:
                Bar(l,b,w,h,new Color32(195,165,103,255));
                Bar(l+1,b+2,w-2,h-3,new Color32(242,213,145,255));Bar(l,b+2,4,h-4,Brass);break;
            case Part.Tab:
                Bar(l+2,b-2,w-4,h-2,Edge);
                Bar(l+3,b+2-depression,w-6,h-3,new Color32(165,117,58,255));
                Bar(l,b+7-depression,w,h-11,Brass);
                Bar(l+2,b+8-depression,w-4,h-13,new Color32(244,220,165,255));
                Bar(l+4,t-6-depression,w-8,2,new Color32(255,240,199,255));
                float arrowX=arrowDirection>0?r.xMax-17:l+17;
                float arrowY=r.center.y-depression;
                Bar(arrowX-1,arrowY-6,3,12,Edge);
                for(int i=0;i<4;i++)
                    Bar(arrowX-7+i*2,arrowY+arrowDirection*(i*2-1),15-i*4,2,Edge);
                Bar(l+8,b+8-depression,w-16,1,new Color32(194,159,102,255));
                break;
            case Part.Close:
                Bar(l+6,b+3, w-9,h-9,Edge);
                Bar(l+4,b+6-depression,w-9,h-9,Seam);
                Bar(l+5,b+8-depression,w-11,h-12,Metal);
                Bar(l+7,t-5-depression,w-14,2,new Color32(216,226,209,255));
                for(int i=-3;i<=3;i++){Bar(i*2-1,i*2-1-depression,3,3,Edge);Bar(i*2-1,-i*2-1-depression,3,3,Edge);}
                break;
            case Part.Journal:
                Bar(l+2,b-2,w-2,h,CoverInk);Bar(l,b+2-depression,w,h-3,CoverFace);
                Bar(l+4,b+5-depression,w-8,h-10,CoverRim);
                Bar(l+6,b+6-depression,w-12,h-12,WorkstationPalette.Well);
                Bar(l+12,b+10-depression,18,h-20,Stock);
                Bar(l+12,b+10-depression,3,h-20,Brass);
                for(int i=0;i<3;i++)Bar(l+10,b+14+i*5-depression,6,2,Edge);
                break;
            case Part.Unread:
                Bar(l+2,b,w-4,h,Edge);
                Bar(l,b+2,w,h-4,Edge);
                Bar(l+2,b+2,w-4,h-4,new Color32(157,43,50,255));
                Bar(l+4,t-4,w-8,2,new Color32(226,104,97,255));
                break;
            case Part.Fold:
                // A stepped, slightly bowed underside catches the light as the free edge lifts.
                for(int i=0;i<12;i++)
                {
                    float x=l+Mathf.Round(w*i/12),width=Mathf.Round(w*(i+1)/12)-Mathf.Round(w*i/12);
                    float bow=Mathf.Round((1-Mathf.Abs((i-5.5f)/5.5f))*h*.22f);
                    Bar(x,b-bow,width,h*.28f,new Color32(77,66,47,92));
                    Bar(x,b+h*.28f-bow,width,h*.50f,new Color32(197,172,132,255));
                    Bar(x,b+h*.78f-bow,width,h*.22f+bow,new Color32(255,241,202,255));
                }
                break;
        }
    }
}
