using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class ControlSpritesVerification
{
    private const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    private static T Get<T>(object obj,string name)=>(T)obj.GetType().GetField(name,Fields).GetValue(obj);
    private static void Set(object obj,string name,object value)=>obj.GetType().GetField(name,Fields).SetValue(obj,value);
    private static void Call(object obj,string name,params object[] args)=>obj.GetType().GetMethod(name,Fields).Invoke(obj,args);

    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Run in Play Mode.");
        var log=new List<string>();
        Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidOperationException(name);log.Add("PASS "+name);};
        var library=AssetDatabase.LoadAssetAtPath<ControlSpriteLibrary>(ConfigureControlSprites.LibraryPath);
        var view=Object.FindFirstObjectByType<FirstRunTutorialView>(FindObjectsInactive.Include);
        var gesture=Get<Image>(view,"gesture");var target=Get<Image>(view,"rockTarget");
        foreach(var direction in new[]{Vector2.up,Vector2.down,Vector2.left,Vector2.right})
        {
            var released=library.Key(direction,false);var pressed=library.Key(direction,true);
            check(released!=null&&pressed!=null&&released!=pressed&&released.rect.size==pressed.rect.size,"Key has distinct, equally sized frames: "+direction);
        }
        check(library.Hand(false)!=library.Hand(true)&&library.Hand(false).rect.size==library.Hand(true).rect.size,"Hand bends without changing frame size");
        check(library.Crosshair(0)!=library.Crosshair(.13f)&&library.Brackets(0)!=library.Brackets(.26f),"Both reticle styles animate");
        var camera=Camera.main;
        float depth=-camera.transform.position.z;
        var from=camera.ViewportToWorldPoint(new Vector3(.5f,.5f,depth));
        var to=from+Vector3.down*3;
        view.ShowGesture(from,to,.1f,false);var releasedFrame=gesture.sprite;
        view.ShowGesture(from,to,.5f,false);
        check(gesture.gameObject.activeSelf&&target.gameObject.activeSelf&&gesture.sprite!=releasedFrame&&gesture.sprite.name=="Key_Down_Pressed","Desktop cue presses the correct arrow and marks the rock");
        view.ShowGesture(from,to,.1f,true);releasedFrame=gesture.sprite;
        var start=gesture.rectTransform.anchoredPosition;
        view.ShowGesture(from,to,.5f,true);
        check(gesture.sprite!=releasedFrame&&gesture.sprite.name=="Hand_Pressed"&&gesture.rectTransform.anchoredPosition!=start,"Phone cue bends its finger and swipes toward the rock");
        view.ShowGesture(from,from+Vector3.right*3,.1f,false);
        view.ShowGesture(from,to,.5f,true);
        check(gesture.rectTransform.localRotation==Quaternion.identity,"Switching input does not leave the hand rotated");
        view.ClearGesture();
        check(!gesture.gameObject.activeSelf&&!target.gameObject.activeSelf,"Hiding the cue clears both images");

        var hint=Object.FindFirstObjectByType<FirstRockInputHint>();
        bool wasWaiting=Get<bool>(hint,"waiting");float idle=Get<float>(hint,"idleSince");
        try
        {
            Call(hint,"OnPhase",RunPhase.Playing);
            check(Get<bool>(hint,"waiting"),"Every run arms the first-rock hint independently of tutorial completion");
            Call(hint,"OnRock",new RockDestroyedInfo(to,0,null,0,secondary:true));
            check(Get<bool>(hint,"waiting"),"Secondary rock destruction does not dismiss the hint");
            var player=hint.GetComponent<PlayerSystem>();
            if(player.IsPlaying&&!player.IsHubLaunching)
            {
                Call(hint,"OnRock",new RockDestroyedInfo(to,0,null,0));
                check(!Get<bool>(hint,"waiting"),"Breaking the first rock dismisses the hint");
            }
            Call(hint,"OnPhase",RunPhase.Finished);
            check(!Get<bool>(hint,"waiting"),"Ending the run clears the hint");
        }
        finally{Set(hint,"waiting",wasWaiting);Set(hint,"idleSince",idle);view.ClearGesture();}

        using(var fixture=new KatokBonusesVerification.Fixture())
        {
            fixture.ReadyRocket(KatokBonusKind.Ice);fixture.B.AdvanceAbilities(.01f);
            var reticle=Get<SpriteRenderer>(fixture.B,"targetReticle");
            check(reticle!=null&&reticle.enabled&&reticle.sprite!=null,"Rocket preparation displays the atlas reticle");
            var first=reticle.sprite;fixture.B.AdvanceAbilities(.13f);
            check(reticle.sprite!=first,"Rocket reticle advances animation frames");
            fixture.B.Interrupt();check(!reticle.enabled,"Cancelling preparation hides the reticle");
            fixture.ReadyRocket(KatokBonusKind.Ice);fixture.Fire();fixture.B.Interrupt();
            check(reticle.enabled,"Interrupting the launcher keeps an in-flight reticle");
            fixture.B.AdvanceAbilities(fixture.B.FlightRemaining+.01f);
            check(!reticle.enabled,"Impact removes the reticle");
            fixture.ReadyRocket(KatokBonusKind.Ice);fixture.Fire();fixture.P.TakeDamage(999);
            check(!reticle.enabled,"Death removes the reticle");
        }
        log.Add("RESULT: "+log.Count+" passed, 0 failed");
        Directory.CreateDirectory("Tests/ControlSprites");
        File.WriteAllLines("Tests/ControlSprites/verification.txt",log);
        return string.Join("\n",log);
    }
}
