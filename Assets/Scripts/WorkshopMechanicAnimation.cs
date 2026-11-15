using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;
using UnityEngine.U2D.Animation;
using UnityEngine.UI;

// Keeps the existing deferred UI texture binding; SpriteSkin supplies the
// deformation and WorkshopMechanicGraphic displays it inside the Canvas.
[DisallowMultipleComponent]
[RequireComponent(typeof(RawImage))]
public sealed class WorkshopMechanicAnimation : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteSkin skin;
    [SerializeField] private Transform[] bones;
    [SerializeField] private WorkshopMechanicGraphic graphic;
    [SerializeField] private Rect questionFaceRegion;
    private RawImage source;
    private MetaProgressionMenu menu;
    private Sprite sprite;
    private Texture boundTexture;
    private Rect boundRegion;
    private bool running;
    private float questionUntil;
    public SpriteSkin Skin => skin;
    public Animator Animator => animator;
    public int ReactionRevision { get; private set; }
    public static readonly Vector2 ReferenceSize = new Vector2(768,1459);
    public static readonly string[] BoneNames = {"Pelvis","Chest","Head","Working arm","Forearm","Hand and wrench","Breathing"};
    public static readonly int[] Parents = {-1,0,1,1,3,4,1};
    public static readonly Vector2[] BonePositions = {
        new Vector2(.49f,.515f), new Vector2(.455f,.57f), new Vector2(.40f,.715f),
        new Vector2(.535f,.69f), new Vector2(.59f,.578f), new Vector2(.805f,.59f),new Vector2(.445f,.605f)
    };

    private void Awake()
    {
        source=GetComponent<RawImage>();menu=GetComponentInParent<MetaProgressionMenu>();
        if(animator!=null){animator.updateMode=AnimatorUpdateMode.UnscaledTime;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.enabled=false;}
        if(skin!=null)skin.gameObject.SetActive(false);
        if(graphic!=null)graphic.enabled=false;
    }

    private void LateUpdate()
    {
        bool show=source!=null&&source.enabled&&source.texture!=null&&(menu==null||menu.IsOpen);
        if(!show){SetRunning(false);return;}
        if(boundTexture!=source.texture||boundRegion!=source.uvRect)BuildSprite();
        if(sprite==null)return;
        SetRunning(true);
        source.canvasRenderer.SetAlpha(0);
        graphic.color=source.color;
        graphic.Expression=Mathf.Clamp01((questionUntil-Time.unscaledTime)/.25f);
        graphic.SetVerticesDirty();
    }

    private void SetRunning(bool value)
    {
        if(running==value)return;
        running=value;
        if(skin!=null)skin.gameObject.SetActive(value);
        if(graphic!=null)graphic.enabled=value;
        if(animator!=null)
        {
            animator.enabled=value;
            if(value){animator.Rebind();animator.Play("Idle",0,0);animator.Update(0);}
        }
        if(!value&&source!=null)source.canvasRenderer.SetAlpha(1);
    }

    public void Installed()
    {
        if(!running||animator==null)return;
        questionUntil=0;animator.CrossFadeInFixedTime("Upgrade reaction",.12f,0,0);
        ReactionRevision++;
    }

    public void Question()
    {
        if(!running||animator==null)return;
        questionUntil=Time.unscaledTime+1.7f;
        animator.CrossFadeInFixedTime("Question",.16f,0,0);
    }

    private void BuildSprite()
    {
        SetRunning(false);
        if(sprite!=null)Destroy(sprite);
        var texture=source.texture as Texture2D;
        if(texture==null||skin==null||bones==null||bones.Length!=BoneNames.Length)return;
        var uv=source.uvRect;
        var region=new Rect(Mathf.Round(uv.x*texture.width),Mathf.Round(uv.y*texture.height),
            Mathf.Round(uv.width*texture.width),Mathf.Round(uv.height*texture.height));
        sprite=Sprite.Create(texture,region,Vector2.zero,region.height/ReferenceSize.y,0,SpriteMeshType.FullRect);
        sprite.name="Workshop mechanic (deferred skinned sprite)";
        sprite.hideFlags=HideFlags.DontSave;
        const int columns=32,rows=60;
        int count=(columns+1)*(rows+1);
        var positions=new NativeArray<Vector3>(count,Allocator.Temp);
        var texcoords=new NativeArray<Vector2>(count,Allocator.Temp);
        var weights=new NativeArray<BoneWeight>(count,Allocator.Temp);
        var indices=new NativeArray<ushort>(columns*rows*6,Allocator.Temp);
        var bindPoses=new NativeArray<Matrix4x4>(bones.Length,Allocator.Temp);
        try
        {
        var spriteBones=new SpriteBone[bones.Length];
        for(int i=0;i<bones.Length;i++)
        {
            Vector2 p=Vector2.Scale(BonePositions[i],ReferenceSize);
            Vector2 local=Parents[i]<0?p:p-Vector2.Scale(BonePositions[Parents[i]],ReferenceSize);
            spriteBones[i]=new SpriteBone{name=BoneNames[i],parentId=Parents[i],position=local,rotation=Quaternion.identity,length=80};
            bindPoses[i]=Matrix4x4.Translate(-(Vector3)p);
        }
        for(int y=0;y<=rows;y++)for(int x=0;x<=columns;x++)
        {
            int i=y*(columns+1)+x;var p=new Vector2((float)x/columns,(float)y/rows);
            positions[i]=Vector2.Scale(p,ReferenceSize);
            texcoords[i]=new Vector2(uv.x+p.x*uv.width,uv.y+p.y*uv.height);
            weights[i]=Weight(p);
        }
        int index=0;
        for(int y=0;y<rows;y++)for(int x=0;x<columns;x++)
        {
            int a=y*(columns+1)+x,b=a+columns+1;
            indices[index++]=(ushort)a;indices[index++]=(ushort)b;indices[index++]=(ushort)(a+1);
            indices[index++]=(ushort)(a+1);indices[index++]=(ushort)b;indices[index++]=(ushort)(b+1);
        }
        sprite.SetVertexCount(count);
        sprite.SetVertexAttribute(VertexAttribute.Position,positions);
        sprite.SetVertexAttribute(VertexAttribute.TexCoord0,texcoords);
        sprite.SetVertexAttribute(VertexAttribute.BlendWeight,weights);
        sprite.SetIndices(indices);sprite.SetBones(spriteBones);sprite.SetBindPoses(bindPoses);
        }
        finally
        {positions.Dispose();texcoords.Dispose();weights.Dispose();indices.Dispose();bindPoses.Dispose();}
        var renderer=skin.GetComponent<SpriteRenderer>();
        renderer.sprite=sprite;renderer.forceRenderingOff=true;
        skin.SetRootBone(bones[0]);skin.SetBoneTransforms(bones);
        skin.alwaysUpdate=true;skin.forceCpuDeformation=true;
        graphic.Bind(skin,sprite,questionFaceRegion);
        boundTexture=texture;boundRegion=uv;
    }

    // Gentle deformations of a single illustration: feet stay planted and the
    // rigid wrench follows the hand, with blends only at neck/shoulder/elbow.
    private static BoneWeight Weight(Vector2 p)
    {
        float chest=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.505f,.60f,p.y));
        if(p.x>.55f&&p.y>.48f&&p.y<.705f)
        {
            float arm=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.64f,p.x));
            float hand=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,.81f,p.x));
            return new BoneWeight{boneIndex0=1,weight0=1-arm,boneIndex1=4,weight1=arm*(1-hand),boneIndex2=5,weight2=arm*hand};
        }
        float head=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.695f,.735f,p.y));
        float dx=(p.x-.445f)/.18f,dy=(p.y-.605f)/.055f;
        float breathing=Mathf.SmoothStep(0,1,Mathf.Clamp01(1-dx*dx-dy*dy))*.75f;
        if(breathing>0)return new BoneWeight{boneIndex0=1,weight0=1-breathing,boneIndex1=6,weight1=breathing};
        return new BoneWeight{boneIndex0=0,weight0=1-chest,boneIndex1=1,weight1=chest*(1-head),boneIndex2=2,weight2=chest*head};
    }

    private void OnDisable()=>SetRunning(false);
    private void OnDestroy(){if(sprite!=null)Destroy(sprite);}

    public void Configure(Animator controller,SpriteSkin spriteSkin,Transform[] rigBones,WorkshopMechanicGraphic output,Rect faceRegion)
    {animator=controller;skin=spriteSkin;bones=rigBones;graphic=output;questionFaceRegion=faceRegion;}
}
