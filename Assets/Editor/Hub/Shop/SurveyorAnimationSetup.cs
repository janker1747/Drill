using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.U2D.Animation;

public static class SurveyorAnimationSetup
{
    private const string Folder = "Assets/Art/Workstation/RockShop-Surveyor/Animation/";
    private const string RigPath = Folder + "Surveyor Rig.prefab";
    private const string ControllerPath = Folder + "Surveyor.controller";
    private const string Torso = "Seat/Torso";
    private const string Head = Torso + "/Head";
    private const string Ponytail = Head + "/Ponytail";
    private const string Breathing = Torso + "/Breathing";

    public static void Configure(WorkstationArtLayer source, Rect region, WorkstationSpritePart[] parts, RockShopView shop)
    {
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) ?? BuildController();
        var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath) ?? BuildRig(controller);
        if (rigPrefab.transform.Find(Torso + "/Near arm") == null)
            rigPrefab = UpgradeRig();
        foreach (var clip in controller.animationClips)
            AddPartCurves(clip);
        var rig = source.transform.Find("Rig") ?? source.transform.Find("Surveyor Rig");
        if (rig == null)
            rig = ((GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, source.transform)).transform;
        rig.name = "Rig";

        var bones = new Transform[SurveyorAnimation.BoneNames.Length];
        for (int i=0; i<bones.Length; i++)
        {
            int parent = SurveyorAnimation.Parents[i];
            bones[i] = (parent < 0 ? rig : bones[parent]).Find(SurveyorAnimation.BoneNames[i]);
        }

        var output = source.transform.Find("Skinned UI") as RectTransform;
        if (output == null)
        {
            output = new GameObject("Skinned UI", typeof(RectTransform), typeof(CanvasRenderer))
                .GetComponent<RectTransform>();
            output.SetParent(source.transform,false);
            output.gameObject.layer = source.gameObject.layer;
        }
        output.anchorMin = Vector2.zero;
        output.anchorMax = Vector2.one;
        output.offsetMin = output.offsetMax = Vector2.zero;
        if (output.GetComponent<CanvasRenderer>() == null)
            output.gameObject.AddComponent<CanvasRenderer>();
        var graphic = output.GetComponent<WorkshopMechanicGraphic>() ??
            output.gameObject.AddComponent<WorkshopMechanicGraphic>();
        graphic.raycastTarget = false;
        graphic.enabled = false;
        var animation = source.GetComponent<SurveyorAnimation>() ?? source.gameObject.AddComponent<SurveyorAnimation>();
        animation.Configure(rig.GetComponent<Animator>(), rig.GetComponent<SpriteSkin>(), bones, graphic, region, parts);
        var view = new SerializedObject(shop);
        view.FindProperty("surveyor").objectReferenceValue = animation;
        view.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(animation);
    }

    private static GameObject BuildRig(AnimatorController controller)
    {
        var root = new GameObject("Rig", typeof(SpriteRenderer), typeof(SpriteSkin), typeof(Animator));
        var skin = root.GetComponent<SpriteSkin>();
        AddBones(root.transform,skin);
        skin.alwaysUpdate = true;
        skin.forceCpuDeformation = true;
        root.GetComponent<SpriteRenderer>().forceRenderingOff = true;
        var animator = root.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        root.SetActive(false);
        try { return PrefabUtility.SaveAsPrefabAsset(root,RigPath); }
        finally { Object.DestroyImmediate(root); }
    }

    private static GameObject UpgradeRig()
    {
        var root = PrefabUtility.LoadPrefabContents(RigPath);
        try
        {
            AddBones(root.transform,root.GetComponent<SpriteSkin>());
            PrefabUtility.SaveAsPrefabAsset(root,RigPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
    }

    private static void AddBones(Transform rig, SpriteSkin skin)
    {
        var bones = new Transform[SurveyorAnimation.BoneNames.Length];
        for (int i=0; i<bones.Length; i++)
        {
            int parent = SurveyorAnimation.Parents[i];
            var parentTransform = parent < 0 ? rig : bones[parent];
            string name = SurveyorAnimation.BoneNames[i];
            var bone = parentTransform.Find(name);
            if (bone == null)
            {
                bone = new GameObject(name).transform;
                bone.SetParent(parentTransform,false);
                var position = SurveyorAnimation.BonePositions[i];
                if (parent >= 0) position -= SurveyorAnimation.BonePositions[parent];
                bone.localPosition = Vector2.Scale(position,SurveyorAnimation.ReferenceSize);
            }
            bones[i] = bone;
        }
        skin.SetRootBone(bones[0]);
        skin.SetBoneTransforms(bones);
    }

    private static void AddPartCurves(AnimationClip clip)
    {
        const string rotation = "localEulerAnglesRaw.z";
        const string farArm = Torso + "/Far arm", nearArm = Torso + "/Near arm";
        if (AnimationUtility.GetEditorCurve(clip,EditorCurveBinding.FloatCurve(nearArm,typeof(Transform),rotation)) != null)
            return;
        float duration = clip.length;
        float amount = clip.name == "Idle" ? 1f : .65f;
        SetCurve(clip,farArm,rotation,new AnimationCurve(
            new Keyframe(0,0),new Keyframe(duration*.37f,amount),new Keyframe(duration*.71f,-.35f*amount),new Keyframe(duration,0)));
        SetCurve(clip,nearArm,rotation,new AnimationCurve(
            new Keyframe(0,0),new Keyframe(duration*.43f,-.85f*amount),new Keyframe(duration*.80f,.45f*amount),new Keyframe(duration,0)));
        EditorUtility.SetDirty(clip);
    }

    private static AnimatorController BuildController()
    {
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var machine = controller.layers[0].stateMachine;
        var idle = machine.AddState("Idle");
        idle.motion = BuildClip("Idle", true, 4.5f,
            new Keyframe(.9f,.6f), new Keyframe(3.2f,-.5f));
        machine.defaultState = idle;
        var inspect = machine.AddState("Inspect");
        inspect.motion = BuildClip("Inspect", false, 1.65f,
            new Keyframe(.34f,3.8f), new Keyframe(1.05f,3.2f));
        var confirm = machine.AddState("Confirm");
        confirm.motion = BuildClip("Confirm", false, 1.12f,
            new Keyframe(.18f,1.4f), new Keyframe(.40f,-5f), new Keyframe(.70f,1.1f));
        foreach (var state in new[] {inspect,confirm})
        {
            var transition = state.AddTransition(idle);
            transition.hasExitTime = true;
            transition.exitTime = 1;
            transition.hasFixedDuration = true;
            transition.duration = .15f;
        }
        return controller;
    }

    private static AnimationClip BuildClip(string name, bool looping, float length, params Keyframe[] headKeys)
    {
        var clip = new AnimationClip { name=name, frameRate=30 };
        var headCurve = new AnimationCurve(headKeys);
        headCurve.AddKey(new Keyframe(0,0));
        headCurve.AddKey(new Keyframe(length,0));
        SetCurve(clip,Head,"localEulerAnglesRaw.z",headCurve);
        SetCurve(clip,Torso,"localEulerAnglesRaw.z",new AnimationCurve(
            new Keyframe(0,0), new Keyframe(length*.34f,looping?-.65f:-.4f),
            new Keyframe(length*.72f,looping?.45f:.2f), new Keyframe(length,0)));
        SetCurve(clip,Ponytail,"localEulerAnglesRaw.z",new AnimationCurve(
            new Keyframe(0,0), new Keyframe(length*.48f,looping?1.35f:.85f),
            new Keyframe(length*.83f,-.55f), new Keyframe(length,0)));
        float baseY = (SurveyorAnimation.BonePositions[4].y - SurveyorAnimation.BonePositions[1].y)
            * SurveyorAnimation.ReferenceSize.y;
        SetCurve(clip,Breathing,"m_LocalPosition.y",new AnimationCurve(
            new Keyframe(0,baseY), new Keyframe(length*.40f,baseY+(looping?3.2f:1.5f)), new Keyframe(length,baseY)));
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = looping;
        AnimationUtility.SetAnimationClipSettings(clip,settings);
        AssetDatabase.CreateAsset(clip,Folder+name+".anim");
        return clip;
    }

    private static void SetCurve(AnimationClip clip, string path, string property, AnimationCurve curve)
    {
        for (int i=0; i<curve.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.ClampedAuto);
        }
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,typeof(Transform),property),curve);
    }
}
