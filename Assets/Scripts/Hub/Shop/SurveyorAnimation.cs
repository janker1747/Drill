using UnityEngine;
using UnityEngine.U2D.Animation;

[DisallowMultipleComponent]
[RequireComponent(typeof(WorkstationArtLayer))]
public sealed class SurveyorAnimation : MonoBehaviour
{
    public static readonly Vector2 ReferenceSize = new Vector2(944,472);
    public static readonly string[] BoneNames = { "Seat", "Torso", "Head", "Ponytail", "Breathing", "Far arm", "Near arm" };
    public static readonly int[] Parents = { -1, 0, 1, 2, 1, 1, 1 };
    public static readonly Vector2[] BonePositions = {
        new Vector2(.31f,.16f), new Vector2(.26f,.34f), new Vector2(.235f,.53f),
        new Vector2(.14f,.80f), new Vector2(.295f,.36f), new Vector2(.343f,.47f), new Vector2(.20f,.44f)
    };

    [SerializeField] private Animator animator;
    [SerializeField] private SpriteSkin skin;
    [SerializeField] private Transform[] bones;
    [SerializeField] private WorkshopMechanicGraphic output;
    [SerializeField] private Rect atlasRegion;
    [SerializeField] private WorkstationSpritePart[] parts;

    private WorkstationArtLayer source;
    private Sprite sprite;
    private bool running;
    public SpriteSkin Skin => skin;

    private void Awake() => source = GetComponent<WorkstationArtLayer>();

    private void LateUpdate()
    {
        if (!source.enabled || source.Atlas == null || parts == null || parts.Length == 0)
        {
            StopRig();
            return;
        }

        if (sprite == null || sprite.texture != source.Atlas)
            BindSprite();
        if (!running)
        {
            skin.gameObject.SetActive(true);
            animator.Play("Idle", 0, 0);
            output.enabled = true;
            running = true;
        }

        source.canvasRenderer.SetAlpha(0);
        output.color = source.color;
        output.SetVerticesDirty();
    }

    private void BindSprite()
    {
        StopRig();
        if (sprite != null) Destroy(sprite);
        sprite = WorkstationSkinnedSprite.CreateLayers(source.Atlas, atlasRegion, ReferenceSize, "Shop surveyor",
            BoneNames, Parents, BonePositions, parts, Weight, 18, 14);
        skin.GetComponent<SpriteRenderer>().sprite = sprite;
        skin.SetRootBone(bones[0]);
        skin.SetBoneTransforms(bones);
        output.Bind(skin, sprite, ReferenceSize);
    }

    private BoneWeight Weight(int partIndex, Vector2 point)
    {
        // Keep the face and soles rigid. Blend only the attachment areas and
        // let the shoulder and hair roots follow their parent at the seams.
        switch (parts[partIndex].name)
        {
            case "Head":
                return new BoneWeight { boneIndex0=2, weight0=1 };
            case "Ponytail":
                return Mix(2,3,1-Blend(.075f,.155f,point.x));
            case "Far arm":
                return Mix(1,5,Blend(.47f,.61f,point.y));
            case "Near arm":
                return Mix(1,6,Blend(.39f,.66f,point.y));
            case "Torso":
                float torso = Blend(.14f,.30f,point.y);
                float breathing = Blend(.20f,.30f,point.y) * (1-Blend(.36f,.50f,point.y))
                    * Blend(.21f,.28f,point.x) * (1-Blend(.33f,.40f,point.x));
                return new BoneWeight {
                    boneIndex0=0,weight0=1-torso,boneIndex1=1,weight1=torso*(1-breathing),
                    boneIndex2=4,weight2=torso*breathing
                };
            default:
                return new BoneWeight { boneIndex0=0, weight0=1 };
        }
    }

    private static BoneWeight Mix(int baseBone,int movingBone,float amount) =>
        new BoneWeight { boneIndex0=baseBone,weight0=1-amount,boneIndex1=movingBone,weight1=amount };

    private static float Blend(float start, float end, float value) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start,end,value));

    internal void Inspect() => React("Inspect");
    internal void Confirm() => React("Confirm");

    private void React(string state)
    {
        if (running) animator.CrossFadeInFixedTime(state,.13f,0,0);
    }

    private void StopRig()
    {
        if (!running) return;
        running = false;
        output.enabled = false;
        skin.gameObject.SetActive(false);
        source.canvasRenderer.SetAlpha(1);
    }

    private void OnDisable() => StopRig();
    private void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
    }

    public void Configure(Animator controller, SpriteSkin spriteSkin, Transform[] rigBones,
        WorkshopMechanicGraphic graphic, Rect region, WorkstationSpritePart[] spriteParts)
    {
        animator=controller;
        skin=spriteSkin;
        bones=rigBones;
        output=graphic;
        atlasRegion=region;
        parts=spriteParts;
    }
}
