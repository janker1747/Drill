using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>Native pixel UI: drill armor, fastening screws and two distinct card materials.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RunItemPanelGraphic:MaskableGraphic,IPointerDownHandler,IPointerUpHandler,IPointerExitHandler,ISelectHandler,IDeselectHandler
{
    public enum Surface { Hull, Item, Attachment, PrimaryAction, SecondaryAction }
    [SerializeField] private Surface surface;
    private float seconds;
    private int lastFrame=-1;
    private bool pressed;
    private bool selected;
    public Surface Style {get=>surface;set{surface=value;SetVerticesDirty();}}
    public void Animate(float time){seconds=time;SetVerticesDirty();}
    private void Update()
    {
        if(surface!=Surface.Hull||!Application.isPlaying)return;
        int frame=Mathf.FloorToInt(Time.unscaledTime*24);
        if(frame==lastFrame)return;lastFrame=frame;Animate(Time.unscaledTime);
    }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();var r=rectTransform.rect;if(r.width<2||r.height<2)return;
        if(surface==Surface.Hull)Hull(mesh,r);
        else if(surface==Surface.PrimaryAction||surface==Surface.SecondaryAction)Action(mesh,r,surface==Surface.PrimaryAction);
        else Card(mesh,r,surface==Surface.Attachment);
        if(selected&&surface!=Surface.Hull)Focus(mesh,r);
    }
    private void Focus(VertexHelper m,Rect r)
    {
        var tint=new Color32(255,244,208,255);
        for(int x=0;x<2;x++)for(int y=0;y<2;y++)
        {
            float px=x==0?r.xMin+5:r.xMax-15,py=y==0?r.yMin+5:r.yMax-7;
            Quad(m,new Rect(px,py,10,2),tint);
            px=x==0?r.xMin+5:r.xMax-7;py=y==0?r.yMin+5:r.yMax-15;
            Quad(m,new Rect(px,py,2,10),tint);
        }
    }
    private void Hull(VertexHelper m,Rect r)
    {
        Bevel(m,r,8,Ink);Bevel(m,Inset(r,2),7,OrangeShadow);Bevel(m,Inset(r,4),6,Orange);
        Quad(m,new Rect(r.xMin+9,r.yMax-6,r.width-18,2),Amber);
        Quad(m,new Rect(r.xMin+6,r.yMin+8,3,r.height-16),Amber);
        Quad(m,new Rect(r.xMax-9,r.yMin+8,3,r.height-16),OrangeShadow);
        Quad(m,new Rect(r.xMin+9,r.yMin+4,r.width-18,3),OrangeShadow);
        var inner=Inset(r,19);Bevel(m,inner,5,Ink);Bevel(m,Inset(inner,2),4,SteelShadow);
        var face=Inset(inner,5);Bevel(m,face,3,Steel);
        // Quiet armor seams remain visible in the gaps between the cards.
        for(float x=face.xMin+64;x<face.xMax-20;x+=64)
        {Quad(m,new Rect(x,face.yMin,1,face.height),SteelShadow);Quad(m,new Rect(x+1,face.yMin,1,face.height),new Color32(82,92,118,255));}
        for(float y=face.yMin+76;y<face.yMax-20;y+=76)Quad(m,new Rect(face.xMin,y,face.width,2),SteelShadow);
        var header=new Rect(r.xMin+29,r.yMax-78,r.width-58,64);
        Bevel(m,header,4,Ink);Bevel(m,Inset(header,2),3,SteelShadow);
        Quad(m,new Rect(header.xMin+7,header.yMax-3,header.width-14,1),SteelLight);
        // Small orange vents at the foot of the housing, clear of the action buttons.
        for(int i=0;i<5;i++)Quad(m,new Rect(r.center.x-17+i*7,r.yMin+7,4,3),Ink);
        for(int corner=0;corner<4;corner++)
        {
            bool right=(corner&1)!=0,top=(corner&2)!=0;
            var p=new Vector2(right?r.xMax-14:r.xMin+14,top?r.yMax-14:r.yMin+14);
            Sparks(m,r,p,right?-1:1,top?-1:1,corner);
            Screw(m,p,corner);
        }
    }
    private void Card(VertexHelper m,Rect r,bool attachment)
    {
        Color rim=attachment?new Color32(180,113,43,255):new Color32(62,139,172,255);
        Color face=attachment?new Color32(48,34,28,255):new Color32(14,36,51,255);
        Color highlight=attachment?Amber:new Color32(132,220,237,255);
        Bevel(m,r,4,Ink);Bevel(m,Inset(r,1),3,rim);Bevel(m,Inset(r,3),2,face);
        Quad(m,new Rect(r.xMin+7,r.yMax-4,r.width-14,1),highlight);
        Quad(m,new Rect(r.xMin+4,r.yMin+7,2,r.height-14),rim);
        // An icon sits in a recessed mounting socket; the center stays uncluttered.
        var socket=new Rect(r.xMin+9,r.yMax-46,38,36);
        Bevel(m,socket,3,Ink);Bevel(m,Inset(socket,2),2,attachment?new Color32(78,49,28,255):new Color32(25,55,72,255));
        for(int side=0;side<2;side++)
        {
            float x=side==0?r.xMin+8:r.xMax-10;
            Quad(m,new Rect(x,r.yMin+7,2,2),SteelLight);
        }
    }
    private void Action(VertexHelper m,Rect r,bool primary)
    {
        Bevel(m,r,4,Ink);Bevel(m,Inset(r,2),3,primary?OrangeShadow:SteelShadow);
        var face=Inset(r,4);if(pressed)face.yMax-=1;
        Bevel(m,face,2,primary?Orange:Steel);
        Quad(m,new Rect(face.xMin+4,face.yMax-2,face.width-8,1),primary?Amber:SteelLight);
        Quad(m,new Rect(face.xMin+4,face.yMin+1,face.width-8,1),primary?OrangeShadow:SteelShadow);
        for(int i=0;i<2;i++)
        {
            float x=i==0?r.xMin+6:r.xMax-9;
            Quad(m,new Rect(x,r.center.y-2,3,4),Ink);Quad(m,new Rect(x,r.center.y,3,1),SteelLight);
        }
    }
    private void Screw(VertexHelper m,Vector2 p,int corner)
    {
        Bevel(m,new Rect(p.x-12,p.y-12,24,24),6,Ink);
        Bevel(m,new Rect(p.x-10,p.y-10,20,20),5,SteelShadow);
        float angle=(Mathf.Floor(seconds*8)+corner*2)*45*Mathf.Deg2Rad;
        float cos=Mathf.Cos(angle),sin=Mathf.Sin(angle);
        for(int y=-4;y<=4;y++)for(int x=-4;x<=4;x++)
        {
            if(Mathf.Abs(x)+Mathf.Abs(y)>6)continue;
            Color tint=x+y>0?SteelLight:Steel;
            if(x==-4||y==-4||Mathf.Abs(x)+Mathf.Abs(y)==6)tint=SteelShadow;
            if(Mathf.Abs(-x*sin+y*cos)<.7f&&Mathf.Abs(x*cos+y*sin)<3.4f)tint=Ink;
            Quad(m,new Rect(p.x+x*2-1,p.y+y*2-1,2,2),tint);
        }
    }
    private void Sparks(VertexHelper m,Rect bounds,Vector2 p,float sx,float sy,int corner)
    {
        float age=Mathf.Repeat(seconds+corner*.16f,.72f);if(age>.5f)return;
        for(int i=0;i<10;i++)
        {
            float a=.04f+i*.165f;float travel=11+age*(30+i*4);
            var at=p+new Vector2(sx*Mathf.Cos(a),sy*Mathf.Sin(a))*travel;
            at.x=Mathf.Floor(at.x);at.y=Mathf.Floor(at.y);
            float size=i%2==0?3:2;
            if(at.x<bounds.xMin+2||at.y<bounds.yMin+2||at.x+size>bounds.xMax-2||at.y+size>bounds.yMax-2)continue;
            var tint=i%2==0?new Color(1,.94f,.62f,1-age/.62f):new Color(1,.55f,.08f,1-age/.62f);
            Quad(m,new Rect(at.x,at.y,size,size),tint);
            var trail=at-new Vector2(sx*Mathf.Cos(a),sy*Mathf.Sin(a))*3;
            Quad(m,new Rect(Mathf.Floor(trail.x),Mathf.Floor(trail.y),2,2),new Color(1,.55f,.08f,tint.a*.65f));
            trail=at-new Vector2(sx*Mathf.Cos(a),sy*Mathf.Sin(a))*6;
            Quad(m,new Rect(Mathf.Floor(trail.x),Mathf.Floor(trail.y),1,1),new Color(1,.34f,.04f,tint.a*.4f));
        }
    }
    private void Quad(VertexHelper m,Rect r,Color tint)
    {
        if(r.width<=0||r.height<=0)return;int start=m.currentVertCount;Color32 c=tint*color;
        m.AddVert(new Vector2(r.xMin,r.yMin),c,Vector2.zero);m.AddVert(new Vector2(r.xMin,r.yMax),c,Vector2.zero);
        m.AddVert(new Vector2(r.xMax,r.yMax),c,Vector2.zero);m.AddVert(new Vector2(r.xMax,r.yMin),c,Vector2.zero);
        m.AddTriangle(start,start+1,start+2);m.AddTriangle(start+2,start+3,start);
    }
    private void Bevel(VertexHelper m,Rect r,float cut,Color tint)
    {
        Quad(m,new Rect(r.xMin+cut,r.yMin,r.width-cut*2,r.height),tint);
        Quad(m,new Rect(r.xMin,r.yMin+cut,cut,r.height-cut*2),tint);
        Quad(m,new Rect(r.xMax-cut,r.yMin+cut,cut,r.height-cut*2),tint);
        Quad(m,new Rect(r.xMin+cut*.5f,r.yMin+cut*.5f,cut*.5f,cut*.5f),tint);
        Quad(m,new Rect(r.xMax-cut,r.yMin+cut*.5f,cut*.5f,cut*.5f),tint);
        Quad(m,new Rect(r.xMin+cut*.5f,r.yMax-cut,cut*.5f,cut*.5f),tint);
        Quad(m,new Rect(r.xMax-cut,r.yMax-cut,cut*.5f,cut*.5f),tint);
    }
    private static Rect Inset(Rect r,float n)=>new(r.x+n,r.y+n,r.width-n*2,r.height-n*2);
    public void OnPointerDown(PointerEventData eventData)
    {var button=GetComponent<Button>();if(eventData.button==PointerEventData.InputButton.Left&&button!=null&&button.IsInteractable()){pressed=true;SetVerticesDirty();}}
    public void OnPointerUp(PointerEventData eventData)=>Release();
    public void OnPointerExit(PointerEventData eventData)=>Release();
    private void Release(){if(!pressed)return;pressed=false;SetVerticesDirty();}
    public void OnSelect(BaseEventData eventData){selected=true;SetVerticesDirty();}
    public void OnDeselect(BaseEventData eventData){selected=false;SetVerticesDirty();}
    protected override void OnDisable(){pressed=selected=false;base.OnDisable();}
    private static readonly Color Ink=new Color32(13,16,28,255),Steel=new Color32(66,77,103,255),SteelShadow=new Color32(35,42,62,255),SteelLight=new Color32(145,163,184,255),Orange=new Color32(255,145,20,255),OrangeShadow=new Color32(166,68,9,255),Amber=new Color32(255,192,59,255);
}
