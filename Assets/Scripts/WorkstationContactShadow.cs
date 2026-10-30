using UnityEngine;
using UnityEngine.UI;

// Stationary, texture-free contact shadow on the clean tabletop.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WorkstationContactShadow : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();Rect r=rectTransform.rect;const int sides=32;
        mesh.AddVert(r.center,color,Vector2.zero);
        for(int ring=0;ring<2;ring++)
        {
            float radius=ring==0?.55f:1;Color tint=color;tint.a*=ring==0?.55f:0;
            for(int i=0;i<sides;i++)
            {
                float angle=i*Mathf.PI*2/sides;
                mesh.AddVert(r.center+new Vector2(Mathf.Cos(angle)*r.width*.5f,Mathf.Sin(angle)*r.height*.5f)*radius,tint,Vector2.zero);
            }
        }
        for(int i=0;i<sides;i++)
        {
            int next=(i+1)%sides;
            mesh.AddTriangle(0,1+i,1+next);
            mesh.AddTriangle(1+i,1+sides+i,1+sides+next);
            mesh.AddTriangle(1+i,1+sides+next,1+next);
        }
    }
}
