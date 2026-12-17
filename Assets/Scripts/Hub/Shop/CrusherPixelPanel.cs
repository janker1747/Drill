using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class CrusherPixelPanel : MaskableGraphic
{
    public enum PanelStyle { Frame, Inset, Button, Tray, Card, SelectedCard, Metal, Slot, ScanSlot, CarouselButton }
    [SerializeField] private PanelStyle style;
    [SerializeField] private bool consoleTheme;
    [SerializeField] private bool consoleOrange;
    [SerializeField] private bool workshopTheme;
    private bool hovered,focused,pressed;
    public PanelStyle Style { get => style; set { style = value; SetVerticesDirty(); } }
    public bool ConsoleTheme { get => consoleTheme; set { consoleTheme=value;SetVerticesDirty(); } }
    public bool WorkshopTheme { get => workshopTheme; set { workshopTheme=value;SetVerticesDirty(); } }
    public bool ConsoleOrange { get => consoleOrange; set { consoleOrange=value;SetVerticesDirty(); } }
    private static readonly Color32 Ink = new(24,20,37,255), Dark = new(38,43,68,255), Steel = new(90,105,136,255),
        Light = new(148,163,188,255), Orange = new(247,118,34,255), Shadow = new(184,86,26,255), Gold = new(254,174,52,255);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear(); Rect r = rectTransform.rect;
        if(workshopTheme){Workshop(vh,r);return;}
        if(consoleTheme){Console(vh,r);return;}
        if(style>=PanelStyle.Card)
        {
            bool selected=style==PanelStyle.SelectedCard;
            if(style==PanelStyle.Slot||style==PanelStyle.ScanSlot)
            {
                Box(vh,r,Steel);Box(vh,Inset(r,1),Ink);
                if(style==PanelStyle.ScanSlot)
                {
                    Box(vh,new Rect(r.xMin,r.yMax-1,5,1),Gold);Box(vh,new Rect(r.xMin,r.yMax-5,1,5),Gold);
                    Box(vh,new Rect(r.xMax-5,r.yMin,5,1),Gold);Box(vh,new Rect(r.xMax-1,r.yMin,1,5),Gold);
                }
                return;
            }
            Step(vh,r,3,Ink);Step(vh,Inset(r,1),2,selected?Orange:Steel);Step(vh,Inset(r,2),1,Dark);
            Box(vh,new Rect(r.xMin+4,r.yMax-2,r.width-8,1),selected?Gold:Light);
            if(style!=PanelStyle.Metal)
            {
                Box(vh,new Rect(r.xMin+3,r.yMax-5,1,1),Light);Box(vh,new Rect(r.xMax-4,r.yMin+3,1,1),Light);
            }
            return;
        }
        if (style == PanelStyle.Tray)
        {
            // Only the foreground lip. Coins arrive behind it.
            Step(vh,r,2,Ink); Step(vh,Inset(r,1),1,Steel);
            Box(vh,new Rect(r.xMin+3,r.yMin+2,r.width-6,r.height-4),Dark);
            for (float x=r.xMin+6;x<r.xMax-6;x+=12) Box(vh,new Rect(x,r.yMin+3,5,r.height-6),Gold);
            return;
        }
        Step(vh,r,4,Ink);
        Step(vh,Inset(r,1),3,style==PanelStyle.Inset?Steel:Shadow);
        Step(vh,Inset(r,2),2,style==PanelStyle.Inset?Light:Gold);
        Step(vh,Inset(r,3),1,style==PanelStyle.Inset?Ink:Orange);
        if (style==PanelStyle.Frame) Step(vh,Inset(r,5),1,Ink);
        if (style==PanelStyle.Button) Box(vh,new Rect(r.xMin+5,r.yMin+3,r.width-10,2),Shadow);
        if (style==PanelStyle.Frame)
        {
            for(int x=0;x<2;x++) for(int y=0;y<2;y++)
            {
                Vector2 p=new(x==0?r.xMin+7:r.xMax-10,y==0?r.yMin+7:r.yMax-10);
                Box(vh,new Rect(p,new Vector2(3,3)),Ink); Box(vh,new Rect(p+Vector2.one,Vector2.one),Light);
            }
        }
    }
    // Flat, grid-aligned geometry shares Unity's UI material. No texture assets.
    private void Workshop(VertexHelper vh,Rect r)
    {
        if(r.width<8||r.height<8)return;
        Color32 ink=WorkstationPalette.Ink,face=WorkstationPalette.Face,rim=WorkstationPalette.Rim,light=WorkstationPalette.Olive,
            orange=WorkstationPalette.Orange,amber=WorkstationPalette.Amber,brown=WorkstationPalette.Selected;
        if(style==PanelStyle.CarouselButton)
        {
            face.a=195;
            Step(vh,r,3,pressed?brown:face);
            Color32 border=hovered||focused?amber:rim;
            Box(vh,new Rect(r.xMin+3,r.yMax-1,r.width-6,1),border);
            Box(vh,new Rect(r.xMin+3,r.yMin,r.width-6,1),border);
            Box(vh,new Rect(r.xMin,r.yMin+3,1,r.height-6),border);
            Box(vh,new Rect(r.xMax-1,r.yMin+3,1,r.height-6),border);
            return;
        }
        bool selected=style==PanelStyle.SelectedCard,action=style==PanelStyle.Button;
        bool armor=style==PanelStyle.Frame||style==PanelStyle.Metal;
        bool interactive=raycastTarget&&GetComponent<Selectable>()!=null;
        bool enabled=interactive&&GetComponent<Selectable>().IsInteractable();
        Color32 edge=selected||action?orange:rim;
        Color fill=action?(enabled?orange:new Color32(126,99,61,255)):selected?brown:face;
        if(enabled&&pressed)fill=new Color(fill.r*.9f,fill.g*.9f,fill.b*.9f,fill.a);
        Step(vh,r,4,ink);Step(vh,Inset(r,1),3,edge);
        Step(vh,Inset(r,3),2,fill);
        Box(vh,new Rect(r.xMin+5,r.yMax-3,r.width-10,1),selected||action?amber:light);
        Box(vh,new Rect(r.xMin+5,r.yMin+2,r.width-10,1),action?new Color32(151,74,24,255):new Color32(38,33,42,255));
        if(armor)
        {
            for(int x=0;x<2;x++)for(int y=0;y<2;y++)
            {
                bool right=x!=0,top=y!=0;
                Box(vh,CornerRect(r,right,top,0,0,10,3),orange);
                Box(vh,CornerRect(r,right,top,0,0,3,10),orange);
                Box(vh,CornerRect(r,right,top,7,7,3,3),light);
                Box(vh,CornerRect(r,right,top,8,8,1,1),ink);
            }
        }
        else if(!action)
        {
            for(int x=0;x<2;x++)for(int y=0;y<2;y++)
                Box(vh,new Rect(x==0?r.xMin+5:r.xMax-7,y==0?r.yMin+5:r.yMax-7,2,2),selected?amber:light);
        }
        if(selected)
            for(int row=0;row<3;row++)Box(vh,new Rect(r.center.x-4+row,r.yMin-1-row,8-row*2,1),orange);
        if(enabled&&(hovered||focused))
        {
            for(int x=0;x<2;x++)for(int y=0;y<2;y++)
            {
                float px=x==0?r.xMin+3:r.xMax-10,py=y==0?r.yMin+3:r.yMax-4;
                Box(vh,new Rect(px,py,7,1),new Color32(255,246,212,255));
                Box(vh,new Rect(x==0?r.xMin+3:r.xMax-4,y==0?r.yMin+3:r.yMax-10,1,7),new Color32(255,246,212,255));
            }
        }
    }
    private static Rect CornerRect(Rect r,bool right,bool top,float x,float y,float width,float height)
        =>new Rect(right?r.xMax-2-x-width:r.xMin+2+x,top?r.yMax-2-y-height:r.yMin+2+y,width,height);
    public void SetWorkshopFeedback(bool hover,bool focus,bool down)
    {hovered=hover;focused=focus;pressed=down;if(workshopTheme)SetVerticesDirty();}
    protected override void OnDisable(){hovered=focused=pressed=false;base.OnDisable();}
    private void Console(VertexHelper vh,Rect r)
    {
        Color32 ink=new(3,11,22,255),navy=new(5,28,53,255),rim=new(20,102,164,255),cyan=new(62,221,244,255);
        bool selected=style==PanelStyle.SelectedCard,button=style==PanelStyle.Button;
        Color32 accent=consoleOrange?new Color32(255,174,30,255):cyan;
        Step(vh,r,4,ink);Step(vh,Inset(r,1),3,rim);
        Step(vh,Inset(r,2),2,selected||button?accent:new Color32(12,64,112,255));
        Step(vh,Inset(r,3),1,button?(consoleOrange?new Color32(235,128,8,255):new Color32(6,177,221,255)):navy);
        if(style==PanelStyle.Slot||style==PanelStyle.ScanSlot)return;
        float c=Mathf.Min(10,Mathf.Min(r.width,r.height)*.25f);
        for(int x=0;x<2;x++)for(int y=0;y<2;y++)
        {
            float px=x==0?r.xMin+1:r.xMax-c-1,py=y==0?r.yMin+1:r.yMax-4;
            Box(vh,new Rect(px,py,c,3),accent);
            Box(vh,new Rect(x==0?r.xMin+1:r.xMax-4,y==0?r.yMin+1:r.yMax-c-1,3,c),accent);
            Box(vh,new Rect(x==0?r.xMin+3:r.xMax-c-1,y==0?r.yMin+3:r.yMax-4,c-2,1),new Color32(202,252,255,255));
        }
    }
    private static Rect Inset(Rect r,float n)=>new(r.x+n,r.y+n,r.width-2*n,r.height-2*n);
    private void Step(VertexHelper vh,Rect r,float corner,Color32 c)
    {
        Box(vh,new Rect(r.xMin+corner,r.yMin,r.width-2*corner,r.height),c);
        Box(vh,new Rect(r.xMin,r.yMin+corner,corner,r.height-2*corner),c);
        Box(vh,new Rect(r.xMax-corner,r.yMin+corner,corner,r.height-2*corner),c);
    }
    private void Box(VertexHelper vh,Rect r,Color32 c)
    {
        int i=vh.currentVertCount; Color tint=(Color)c*color;
        vh.AddVert(new Vector3(r.xMin,r.yMin),tint,Vector2.zero);vh.AddVert(new Vector3(r.xMin,r.yMax),tint,Vector2.zero);
        vh.AddVert(new Vector3(r.xMax,r.yMax),tint,Vector2.zero);vh.AddVert(new Vector3(r.xMax,r.yMin),tint,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
    }
}
