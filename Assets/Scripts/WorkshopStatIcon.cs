using UnityEngine;
using UnityEngine.UI;

// Small code-native pixel icons; no new icon textures or material instances.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WorkshopStatIcon : MaskableGraphic
{
    [SerializeField] private PlayerUpgradeStat stat;
    private bool selected;
    public bool Selected{get=>selected;set{if(selected==value)return;selected=value;SetVerticesDirty();}}
    public void Configure(PlayerUpgradeStat value){stat=value;raycastTarget=false;SetVerticesDirty();}
    private static readonly Color32 Edge=new(36,32,41,255),Silver=new(186,181,195,255),White=new(238,228,206,255),Steel=new(112,105,122,255),Cyan=new(169,193,176,255),Orange=new(224,126,38,255),Red=new(226,104,80,255);
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();Rect r=rectTransform.rect;float cell=Mathf.Min(r.width/32,r.height/32);
        Vector2 origin=r.center-Vector2.one*cell*16;
        for(int y=0;y<32;y++)
        {
            int start=0;Color32 previous=Pixel(0,y);
            for(int x=1;x<=32;x++)
            {
                Color32 next=x<32?Pixel(x,y):new Color32(0,0,0,0);
                if(x<32&&next.Equals(previous))continue;
                if(previous.a>0)Quad(mesh,new Rect(origin.x+start*cell,origin.y+(31-y)*cell,(x-start)*cell,cell),previous);
                start=x;previous=next;
            }
        }
    }
    private Color32 Pixel(int x,int y)
    {
        var empty=new Color32(0,0,0,0);
        if(stat==PlayerUpgradeStat.BonusSlots||stat==PlayerUpgradeStat.AttachmentSlots)
        {
            bool slot=x>=4&&x<28&&y>=6&&y<26&&(x-4)%9<6&&(y-6)%11<8;
            if(!slot)return empty;
            return selected?Edge:stat==PlayerUpgradeStat.BonusSlots?Cyan:Orange;
        }
        if(stat==PlayerUpgradeStat.Moves)
        {
            for(int i=0;i<3;i++)
            {
                int center=6+i*9,tip=12-Mathf.Abs(y-16),dx=x-center;
                if(y>=5&&y<=27&&dx>=tip-4&&dx<tip)return selected?Edge:Cyan;
            }
            return empty;
        }
        if(stat==PlayerUpgradeStat.Recovery)
        {
            int d=(x-16)*(x-16)+(y-17)*(y-17);
            if(y<4&&x>=12&&x<=19)return Steel;
            if(y>=4&&y<7&&x>=14&&x<=17)return Silver;
            if(d>151)return empty;if(d>117)return Edge;if(d>89)return Cyan;
            if((x>=15&&x<=17&&y>=9&&y<=18)||(x>=16&&x<=23&&y>=16&&y<=18))return Edge;
            return (x+y)%6==0?Silver:White;
        }
        if(stat==PlayerUpgradeStat.Health)
        {
            bool top=y>=6&&y<=15&&((x-10)*(x-10)+(y-12)*(y-12)<56||(x-22)*(x-22)+(y-12)*(y-12)<56);
            bool bottom=y>=12&&y<=28&&Mathf.Abs(x-16)<(29-y);
            if(!top&&!bottom)return empty;
            if(x<9&&y<13)return White;
            return y>23?new Color32(147,24,49,255):Red;
        }
        if(stat==PlayerUpgradeStat.Speed)
        {
            float d=(x-16)*(x-16)/210f+(y-17)*(y-17)/77f;if(d>1)return empty;
            if(d>.64f)return (x+y)%5<2?Silver:Steel;if(d>.38f)return Edge;
            int wheel=(x-23)*(x-23)+(y-17)*(y-17);if(wheel<16)return Edge;if(wheel<29)return Orange;
            return Steel;
        }
        int along=x+(31-y);int across=x-(31-y);
        int radius=Mathf.Clamp((57-along)/4,2,10);
        if(along<6||along>51||Mathf.Abs(across)>radius)return empty;
        if(Mathf.Abs(across)>radius-2)return Edge;
        return along%9<3?Steel:across<0?Silver:White;
    }
    private void Quad(VertexHelper m,Rect r,Color32 tint)
    {
        int i=m.currentVertCount;Color c=(Color)tint*color;
        m.AddVert(new Vector3(r.xMin,r.yMin),c,Vector2.zero);m.AddVert(new Vector3(r.xMin,r.yMax),c,Vector2.zero);
        m.AddVert(new Vector3(r.xMax,r.yMax),c,Vector2.zero);m.AddVert(new Vector3(r.xMax,r.yMin),c,Vector2.zero);
        m.AddTriangle(i,i+1,i+2);m.AddTriangle(i,i+2,i+3);
    }
}
