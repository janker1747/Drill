using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.U2D.Animation;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class WorkshopMechanicSetup
{
    public const string Folder="Assets/Art/Workstation/Workshop-v5/Animation/";
    public const string RigPath=Folder+"Mechanic Rig.prefab";
    public const string ControllerPath=Folder+"Mechanic.controller";

    [MenuItem("Tools/Drill/Workshop Mechanic/Build and Apply Animations")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode before applying the mechanic rig.");
        var scene=EditorSceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/DrillGame.unity")throw new InvalidOperationException("Open DrillGame first.");
        Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if(controller==null||Array.Exists(controller.layers[0].stateMachine.states,s=>s.state.name=="Tool work"))controller=BuildController();
        var menu=Object.FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);
        if(menu==null)throw new InvalidOperationException("Workshop menu missing.");
        RawImage actor=null;
        foreach(var image in menu.GetComponentsInChildren<RawImage>(true))if(image.name=="Mechanic")actor=image;
        if(actor==null)throw new InvalidOperationException("Illustrated workshop mechanic missing.");
        Undo.RegisterFullObjectHierarchyUndo(actor.gameObject,"Animate workshop mechanic");
        var existing=actor.transform.Find("Rig");if(existing!=null)Object.DestroyImmediate(existing.gameObject);
        var root=BuildRig(controller);PrefabUtility.SaveAsPrefabAsset(root,RigPath);Object.DestroyImmediate(root);
        root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPath),actor.transform);
        root.name="Rig";root.transform.localPosition=Vector3.zero;root.transform.localRotation=Quaternion.identity;root.transform.localScale=Vector3.one;
        var animator=root.GetComponent<Animator>();var skin=root.GetComponent<SpriteSkin>();
        var bones=new Transform[WorkshopMechanicAnimation.BoneNames.Length];
        foreach(var child in root.GetComponentsInChildren<Transform>(true))
        {int i=Array.IndexOf(WorkshopMechanicAnimation.BoneNames,child.name);if(i>=0)bones[i]=child;}
        var output=actor.transform.Find("Skinned UI") as RectTransform;
        if(output==null)
        {
            output=new GameObject("Skinned UI",typeof(RectTransform),typeof(CanvasRenderer),typeof(WorkshopMechanicGraphic)).GetComponent<RectTransform>();
            output.SetParent(actor.transform,false);
        }
        output.anchorMin=Vector2.zero;output.anchorMax=Vector2.one;output.offsetMin=output.offsetMax=Vector2.zero;output.gameObject.layer=actor.gameObject.layer;
        var graphic=output.GetComponent<WorkshopMechanicGraphic>();graphic.raycastTarget=false;
        var mechanic=actor.GetComponent<WorkshopMechanicAnimation>()??actor.gameObject.AddComponent<WorkshopMechanicAnimation>();
        var manifest=JsonUtility.FromJson<WorkshopIllustratedSetup.AtlasData>(File.ReadAllText(WorkshopIllustratedSetup.Folder+"Workshop-Atlas.json"));
        mechanic.Configure(animator,skin,bones,graphic,manifest.questionFace);
        var presentation=menu.GetComponent<WorkshopUpgradePresentation>();
        var data=new SerializedObject(presentation);data.FindProperty("mechanic").objectReferenceValue=mechanic;data.ApplyModifiedProperties();
        EditorUtility.SetDirty(mechanic);EditorUtility.SetDirty(presentation);
        EditorSceneManager.MarkSceneDirty(scene);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject=actor.gameObject;
        Debug.Log("Workshop mechanic: 2D Animation SpriteSkin, seven bones, Idle, Question and Upgrade reaction applied.");
    }

    private static GameObject BuildRig(RuntimeAnimatorController controller)
    {
        var root=new GameObject("Rig",typeof(SpriteRenderer),typeof(SpriteSkin),typeof(Animator));
        var bones=new Transform[WorkshopMechanicAnimation.BoneNames.Length];
        for(int i=0;i<bones.Length;i++)
        {
            var bone=new GameObject(WorkshopMechanicAnimation.BoneNames[i]).transform;
            int parent=WorkshopMechanicAnimation.Parents[i];bone.SetParent(parent<0?root.transform:bones[parent],false);
            var p=Vector2.Scale(WorkshopMechanicAnimation.BonePositions[i],WorkshopMechanicAnimation.ReferenceSize);
            var origin=parent<0?Vector2.zero:Vector2.Scale(WorkshopMechanicAnimation.BonePositions[parent],WorkshopMechanicAnimation.ReferenceSize);
            bone.localPosition=p-origin;bones[i]=bone;
        }
        var skin=root.GetComponent<SpriteSkin>();skin.SetRootBone(bones[0]);skin.SetBoneTransforms(bones);skin.alwaysUpdate=true;skin.forceCpuDeformation=true;
        root.GetComponent<SpriteRenderer>().forceRenderingOff=true;
        var animator=root.GetComponent<Animator>();animator.runtimeAnimatorController=controller;
        animator.updateMode=AnimatorUpdateMode.UnscaledTime;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        return root;
    }

    private static AnimatorController BuildController()
    {
        if(AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+"Idle.anim")==null&&AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+"Tool work.anim")!=null)
            AssetDatabase.MoveAsset(Folder+"Tool work.anim",Folder+"Idle.anim");
        var work=Clip("Idle",true,3.8f);var reaction=Clip("Upgrade reaction",false,1.25f);var question=Clip("Question",false,1.7f);
        const string chest="Pelvis/Chest",head=chest+"/Head",arm=chest+"/Working arm",forearm=arm+"/Forearm",hand=forearm+"/Hand and wrench";
        Curve(work,chest,"localEulerAnglesRaw.z",new[]{0f,1.3f,2.5f,3.8f},new[]{0f,.3f,-.25f,0f});
        Curve(work,head,"localEulerAnglesRaw.z",new[]{0f,1.6f,2.7f,3.8f},new[]{0f,.65f,-.45f,0f});
        float baseY=(WorkshopMechanicAnimation.BonePositions[6].y-WorkshopMechanicAnimation.BonePositions[1].y)*WorkshopMechanicAnimation.ReferenceSize.y;
        Curve(work,chest+"/Breathing","m_LocalPosition.y",new[]{0f,.8f,1.25f,1.5f,1.8f,2.6f,3.8f},new[]{baseY,baseY+.7f,baseY+2.1f,baseY+1.1f,baseY+1.4f,baseY-.6f,baseY});
        Curve(reaction,chest,"localEulerAnglesRaw.z",new[]{0f,.3f,.65f,1.25f},new[]{0f,.4f,-.25f,0f});
        Curve(reaction,head,"localEulerAnglesRaw.z",new[]{0f,.2f,.4f,.64f,.86f,1.25f},new[]{0f,2f,-4.5f,1.4f,-.5f,0f});
        Curve(question,chest,"localEulerAnglesRaw.z",new[]{0f,.35f,1.15f,1.7f},new[]{0f,-.35f,-.35f,0f});
        Curve(question,head,"localEulerAnglesRaw.z",new[]{0f,.35f,1.15f,1.7f},new[]{0f,3.5f,3.5f,0f});
        foreach(var clip in new[]{work,reaction,question})
        {
            float length=clip==work?3.8f:clip==reaction?1.25f:1.7f;
            foreach(var path in new[]{arm,forearm,hand})Curve(clip,path,"localEulerAnglesRaw.z",new[]{0f,length},new[]{0f,0f});
            if(clip!=work)Curve(clip,chest+"/Breathing","m_LocalPosition.y",new[]{0f,length},new[]{baseY,baseY});
        }
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if(controller==null)controller=AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var machine=controller.layers[0].stateMachine;
        foreach(var old in machine.states)machine.RemoveState(old.state);
        var idle=machine.AddState("Idle",new Vector3(250,30));idle.motion=work;
        var installed=machine.AddState("Upgrade reaction",new Vector3(250,150));installed.motion=reaction;
        var asking=machine.AddState("Question",new Vector3(500,150));asking.motion=question;
        machine.defaultState=idle;
        var transition=installed.AddTransition(idle);transition.hasExitTime=true;transition.exitTime=1;transition.hasFixedDuration=true;transition.duration=.18f;
        transition=asking.AddTransition(idle);transition.hasExitTime=true;transition.exitTime=1;transition.hasFixedDuration=true;transition.duration=.18f;
        EditorUtility.SetDirty(controller);return controller;
    }

    private static AnimationClip Clip(string name,bool loop,float length)
    {
        var path=Folder+name+".anim";var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if(clip==null){clip=new AnimationClip{name=name};AssetDatabase.CreateAsset(clip,path);}
        clip.ClearCurves();clip.name=name;clip.frameRate=30;
        var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=loop;settings.startTime=0;settings.stopTime=length;
        AnimationUtility.SetAnimationClipSettings(clip,settings);return clip;
    }

    private static void Curve(AnimationClip clip,string path,string property,float[] times,float[] values)
    {
        var curve=new AnimationCurve();for(int i=0;i<times.Length;i++)curve.AddKey(times[i],values[i]);
        for(int i=0;i<curve.length;i++)
        {AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.ClampedAuto);AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.ClampedAuto);}
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,typeof(Transform),property),curve);EditorUtility.SetDirty(clip);
    }
}
