using UnityEngine;
using UnityEngine.UI;

/// <summary>One UI mesh for a dimmed surround and four illuminated corner brackets.</summary>
public sealed class TutorialSpotlight : MaskableGraphic
{
    private Rect opening;
    private bool inMine;
    private bool bracketsOnly;
    private float pulse;

    internal void Focus(Vector2 a, Vector2 b, bool world, bool clearSurround = false)
    {
        bracketsOnly = clearSurround;
        pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 3.6f);
        float padding = 6 + 2 * pulse;
        var low = Vector2.Min(a,b) - Vector2.one * padding;
        var high = Vector2.Max(a,b) + Vector2.one * padding;
        opening = Rect.MinMaxRect(low.x,low.y,high.x,high.y);
        inMine = world;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var area = rectTransform.rect;
        float left = Mathf.Clamp(opening.xMin,area.xMin,area.xMax);
        float right = Mathf.Clamp(opening.xMax,area.xMin,area.xMax);
        float bottom = Mathf.Clamp(opening.yMin,area.yMin,area.yMax);
        float top = Mathf.Clamp(opening.yMax,area.yMin,area.yMax);
        if (right <= left || top <= bottom) return;
        var shade = new Color32(5,9,20,bracketsOnly ? (byte)0 : inMine ? (byte)85 : (byte)169);
        Quad(mesh,area.xMin,area.yMin,left,area.yMax,shade);
        Quad(mesh,right,area.yMin,area.xMax,area.yMax,shade);
        Quad(mesh,left,area.yMin,right,bottom,shade);
        Quad(mesh,left,top,right,area.yMax,shade);

        float length = Mathf.Min(36, Mathf.Min(right-left,top-bottom)*.32f);
        var light = Color32.Lerp(new Color32(255,170,52,255),new Color32(255,227,153,255),pulse);
        for (int i=0; i<4; i++)
        {
            float x = (i&1)==0 ? left : right, dx = (i&1)==0 ? 1 : -1;
            float y = i<2 ? bottom : top, dy = i<2 ? 1 : -1;
            var glow = new Color32(255,148,34,75);
            Quad(mesh,x-3*dx,y-3*dy,x+(length+3)*dx,y+8*dy,glow);
            Quad(mesh,x-3*dx,y+8*dy,x+8*dx,y+(length+3)*dy,glow);
            Quad(mesh,x,y,x+length*dx,y+5*dy,light);
            Quad(mesh,x,y+5*dy,x+5*dx,y+length*dy,light);
        }
    }

    private static void Quad(VertexHelper mesh,float x1,float y1,float x2,float y2,Color32 tint)
    {
        float l=Mathf.Min(x1,x2), r=Mathf.Max(x1,x2), b=Mathf.Min(y1,y2), t=Mathf.Max(y1,y2);
        int start=mesh.currentVertCount;
        mesh.AddVert(new Vector3(l,b),tint,Vector2.zero);
        mesh.AddVert(new Vector3(l,t),tint,Vector2.up);
        mesh.AddVert(new Vector3(r,t),tint,Vector2.one);
        mesh.AddVert(new Vector3(r,b),tint,Vector2.right);
        mesh.AddTriangle(start,start+1,start+2);
        mesh.AddTriangle(start,start+2,start+3);
    }
}
