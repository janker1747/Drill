using System.Collections.Generic;
using UnityEngine;

/// <summary>A single mounted mast gains one physical tine per collected jammer.</summary>
public sealed class StackedAntennaVisual:MonoBehaviour
{
    [SerializeField] private MeshFilter mast;
    [SerializeField] private LineRenderer[] waves;
    private RunItemController items;
    private Mesh ownedMesh;
    private int displayed=-1,lastFrame=-1;
    private float signalStart;
    public int DisplayedTines=>displayed;
    private void OnEnable()
    {
        items=GetComponentInParent<RunItemController>();
        if(items!=null)items.Changed+=Refresh;
        Refresh();
    }
    private void OnDisable(){if(items!=null)items.Changed-=Refresh;if(waves!=null)foreach(var wave in waves)if(wave!=null)wave.enabled=false;}
    private void OnDestroy()=>ReleaseMesh();
    private void ReleaseMesh(){if(ownedMesh==null)return;if(Application.isPlaying)Destroy(ownedMesh);else DestroyImmediate(ownedMesh);ownedMesh=null;}
    private void Refresh()=>SetStacks(items!=null?(items.Inventory.Find(PassiveModuleCatalog.AntennaNumber)?.Rank??0):1);
    public void SetStacks(int stacks)
    {
        stacks=Mathf.Max(0,stacks);if(stacks==displayed)return;displayed=stacks;
        ReleaseMesh();
        ownedMesh=BuildMesh(stacks);ownedMesh.hideFlags=HideFlags.DontSave;mast.sharedMesh=ownedMesh;
        signalStart=Time.time;RenderWaves(0);
    }
    private void LateUpdate()
    {
        int frame=Mathf.FloorToInt(Time.time*16);if(frame==lastFrame)return;lastFrame=frame;
        RenderWaves(Time.time-signalStart);
    }
    public void RenderWaves(float seconds)
    {
        if(waves==null)return;
        for(int i=0;i<waves.Length;i++)
        {
            var wave=waves[i];if(wave==null)continue;wave.enabled=displayed>0;
            float age=Mathf.Repeat(seconds/1.2f+i/(float)waves.Length,1),radius=.09f+age*.38f;
            var tint=new Color(.38f,.85f,1,(1-age)*.48f);wave.startColor=wave.endColor=tint;
            wave.positionCount=17;
            for(int p=0;p<17;p++)
            {
                float a=p*Mathf.PI*2/16;
                var point=new Vector3(Mathf.Cos(a)*radius,.87f+Mathf.Sin(a)*radius);
                point.x=Mathf.Round(point.x*32)/32;point.y=Mathf.Round(point.y*32)/32;wave.SetPosition(p,point);
            }
        }
    }
    public static Mesh BuildMesh(int tines)
    {
        var vertices=new List<Vector3>();var colors=new List<Color32>();var triangles=new List<int>();
        Color32 ink=new(13,16,28,255),darkSteel=new(40,48,67,255),steel=new(77,89,114,255),light=new(155,173,194,255),orange=new(255,151,24,255),cyan=new(107,228,248,255);
        void Box(float x,float y,float width,float height,Color32 color)
        {
            int start=vertices.Count;vertices.Add(new(x,y));vertices.Add(new(x,y+height));vertices.Add(new(x+width,y+height));vertices.Add(new(x+width,y));
            for(int i=0;i<4;i++)colors.Add(color);triangles.AddRange(new[]{start,start+1,start+2,start+2,start+3,start});
        }
        void Wire(Vector2 a,Vector2 b,float width,Color32 color)
        {
            int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)*32));
            for(int p=0;p<=steps;p++){var at=Vector2.Lerp(a,b,p/(float)steps);at.x=Mathf.Round(at.x*32)/32;at.y=Mathf.Round(at.y*32)/32;Box(at.x-width*.5f,at.y-width*.5f,width,width,color);}
        }
        if(tines>0)
        {
            // Stepped contact shadow falls inward/down onto the player's armor.
            Box(-.24f,-.125f,.38f,.09f,new Color32(8,11,20,65));
            Box(-.18f,-.105f,.30f,.07f,new Color32(8,11,20,110));
            Box(-.13f,-.09f,.24f,.05f,new Color32(8,11,20,170));
            Box(-.14f,-.09f,.28f,.17f,ink);Box(-.105f,-.06f,.21f,.11f,darkSteel);
            Box(-.10f,-.035f,.20f,.08f,steel);Box(-.09f,.025f,.16f,.018f,light);
            Box(-.04f,-.04f,.08f,.07f,orange);
            // Uneven solder beads join the foot to the body instead of floating above it.
            for(int bead=0;bead<6;bead++)
            {
                float x=-.11f+bead*.04f,y=-.085f+(bead%2)*.008f;
                Box(x-.01f,y-.012f,.04f,.032f,ink);Box(x,y,.025f,.018f,bead%2==0?steel:light);
            }
            Box(-.145f,-.04f,.03f,.055f,darkSteel);Box(-.145f,.005f,.025f,.025f,light);
            Box(-.047f,.04f,.094f,.83f,ink);Box(-.031f,.06f,.062f,.78f,darkSteel);
            Box(-.016f,.06f,.032f,.78f,steel);Box(-.016f,.08f,.016f,.74f,light);
            for(int i=0;i<tines;i++)
            {
                float side=i%2==0?-1:1,y=.24f+(tines==1?.23f:i*.5f/(tines-1));var end=new Vector2(side*(.17f+(i%3)*.025f),y+.07f);
                Wire(new Vector2(0,y),end,.078f,ink);Wire(new Vector2(0,y),end,.046875f,steel);
                Wire(new Vector2(-.008f,y+.008f),end+new Vector2(-.008f,.008f),.015625f,light);
                Box(end.x-.025f,end.y-.025f,.05f,.05f,cyan);
            }
            Box(-.055f,.83f,.11f,.11f,ink);Box(-.025f,.86f,.05f,.05f,cyan);
        }
        var mesh=new Mesh{name="Jammer antenna, "+tines+" tines"};
        if(vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
    }
}
