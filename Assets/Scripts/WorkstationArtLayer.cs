using UnityEngine;
using UnityEngine.UI;

// A separately movable region of the approved illustration. All cutouts share one
// texture; their UVs and meshes are baked in the Editor, not generated during a run.
[AddComponentMenu("Drill/UI/Workstation Art Layer")]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WorkstationArtLayer : MaskableGraphic
{
    [SerializeField] private Texture2D atlas;
    [SerializeField] private Vector2[] positions, coordinates;
    [SerializeField] private int[] triangles;
    public override Texture mainTexture => atlas != null ? atlas : Texture2D.whiteTexture;
    public int VertexCount => positions?.Length ?? 0;

    public void Configure(Texture2D texture, Vector2[] vertices, Vector2[] uv, int[] indices)
    {
        atlas=texture;positions=vertices;coordinates=uv;triangles=indices;
        raycastTarget=false;SetAllDirty();
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        if(positions==null||coordinates==null||triangles==null)return;
        Rect rect=rectTransform.rect;
        for(int i=0;i<positions.Length;i++)
            helper.AddVert(new Vector3(rect.xMin+positions[i].x*rect.width,
                rect.yMin+positions[i].y*rect.height),color,coordinates[i]);
        for(int i=0;i<triangles.Length;i+=3)
            helper.AddTriangle(triangles[i],triangles[i+1],triangles[i+2]);
    }
}
