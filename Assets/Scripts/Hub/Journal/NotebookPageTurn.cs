using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class NotebookPageTurn : MaskableGraphic
{
    private RenderTexture snapshot;
    private float progress;
    private readonly float[] rowY=new float[17],rowZ=new float[17];
    public override Texture mainTexture=>snapshot!=null?snapshot:Texture2D.whiteTexture;

    public void Capture(RectTransform page)
    {
        var size=page.rect.size;
        int width=Mathf.Clamp(Mathf.RoundToInt(size.x*2),512,1536);
        int height=Mathf.Clamp(Mathf.RoundToInt(width*size.y/size.x),256,2048);
        if(snapshot==null || snapshot.width!=width || snapshot.height!=height)
        {
            Release();
            snapshot=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
            snapshot.name="Notebook page";snapshot.filterMode=FilterMode.Bilinear;
        }
        // Capture only the sheet. The live replay and the rest of the hub keep their own cameras.
        var root=new GameObject("Page capture",typeof(RectTransform),typeof(Canvas));
        root.layer=31;
        var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
        var rootRect=(RectTransform)root.transform;rootRect.sizeDelta=size;
        root.transform.position=new Vector3(50000,50000,0);
        var clone=Instantiate(page,root.transform,false);
        clone.anchorMin=clone.anchorMax=clone.pivot=Vector2.one*.5f;
        clone.anchoredPosition=Vector2.zero;clone.localScale=Vector3.one;
        foreach(var child in root.GetComponentsInChildren<Transform>(true))child.gameObject.layer=31;
        foreach(var text in clone.GetComponentsInChildren<TMP_Text>(true))text.ForceMeshUpdate();
        var cameraObject=new GameObject("Page capture camera",typeof(Camera));
        var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;
        camera.orthographic=true;camera.orthographicSize=size.y*.5f;camera.aspect=size.x/size.y;
        camera.transform.position=root.transform.position+Vector3.back*10;
        camera.cullingMask=1<<31;camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=Color.clear;camera.nearClipPlane=.1f;camera.farClipPlane=20;
        camera.targetTexture=snapshot;canvas.worldCamera=camera;
        try {Canvas.ForceUpdateCanvases();camera.Render();}
        finally
        {
            camera.targetTexture=null;root.SetActive(false);
            Destroy(root);Destroy(cameraObject);
        }
        SetMaterialDirty();
    }

    public void Pose(float amount)
    {
        progress=Mathf.Clamp01(amount);SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        const int rows=64,columns=16;
        var size=rectTransform.rect.size;
        float eased=progress*progress*(3-2*progress);
        float turn=eased*Mathf.PI;
        float bend=Mathf.Sin(eased*Mathf.PI);
        float distance=Mathf.Max(900,size.y*2.4f);
        System.Array.Clear(rowY,0,rowY.Length);System.Array.Clear(rowZ,0,rowZ.Length);
        for(int row=0;row<=rows;row++)
        {
            float v=(float)row/rows;
            for(int column=0;column<=columns;column++)
            {
                float u=(float)column/columns;
                // Integrating tangents preserves the sheet's length as the free edge curls first.
                float angle=turn+bend*(v-.5f)*2.5f+bend*(u-.5f)*.18f;
                if(row>0){rowY[column]-=Mathf.Cos(angle)*size.y/rows;rowZ[column]+=Mathf.Sin(angle)*size.y/rows;}
                float perspective=distance/(distance+rowZ[column]);
                float x=(u-.5f)*size.x*perspective;
                bool back=Mathf.Cos(angle)<0;
                float light=back?.84f+.12f*Mathf.Abs(Mathf.Cos(angle)):1-.22f*Mathf.Sin(angle);
                Color tint=back?new Color(.94f,.88f,.73f):Color.white;
                tint*=light;tint.a=1;
                var uv=back?new Vector2(.985f,.97f):new Vector2(u,1-v);
                mesh.AddVert(new Vector3(x,rowY[column]*perspective,0),tint,uv);
            }
        }
        for(int row=0;row<rows;row++)for(int column=0;column<columns;column++)
        {
            int i=row*(columns+1)+column;
            mesh.AddTriangle(i,i+1,i+columns+2);mesh.AddTriangle(i,i+columns+2,i+columns+1);
        }
    }

    private void Release()
    {
        if(snapshot==null)return;
        snapshot.Release();Destroy(snapshot);snapshot=null;
    }
    protected override void OnDestroy(){Release();base.OnDestroy();}
}
