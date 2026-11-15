using System;
using UnityEngine;

[Flags] public enum RunPauseReason { None=0, ItemChoice=1, Focus=2, KatokSlots=4, Menu=8, Tutorial=16 }

public sealed class RunPauseController:MonoBehaviour
{
    private RunPauseReason reasons;
    private float previousScale=1;
    private PlayerSystem player;
    private float hitElapsed,hitHold,hitRecovery,hitMultiplier=1;
    private float hitScale=1;
    private bool hitActive;
    private bool reactiveActive;
    private float reactiveScale=1;
    private float tutorialScale=1;
    private int hitStartedFrame=-1;
    public RunPauseReason Reasons=>reasons;
    public bool HitSlowdownActive=>hitActive;
    private void Awake()=>player=GetComponent<PlayerSystem>();
    public void Set(RunPauseReason reason,bool paused)
    {
        var next=paused?reasons|reason:reasons&~reason;if(next==reasons)return;
        if(reasons==RunPauseReason.None)
        {
            if(!HasSlowdown)previousScale=Time.timeScale;
            GetComponent<PlayerMovement>()?.DiscardInput();
        }
        // A real pause cancels the pulse, retaining the original (unslowed) rate.
        reasons=next;hitActive=false;ApplyScale(true);
    }
    public void SetReactiveSlowdown(bool active,float multiplier=1)
    {
        if(active&&!HasSlowdown&&reasons==RunPauseReason.None)
        {if(Time.timeScale<=0)return;previousScale=Time.timeScale;}
        reactiveActive=active;reactiveScale=active?Mathf.Clamp(multiplier,.1f,1):1;
        ApplyScale();
    }
    private bool HasSlowdown=>hitActive||reactiveActive||tutorialScale<1;
    public void SetTutorialSlowdown(float multiplier=1)
    {
        multiplier=Mathf.Clamp(multiplier,.1f,1f);
        if(tutorialScale==multiplier)return;
        if(!HasSlowdown&&reasons==RunPauseReason.None)
        {if(Time.timeScale<=0)return;previousScale=Time.timeScale;}
        tutorialScale=multiplier;
        ApplyScale();
    }
    private void ApplyScale(bool releaseOwnedPause=false)
    {
        if(reasons!=RunPauseReason.None){Time.timeScale=0;return;}
        if(Time.timeScale<=0&&!releaseOwnedPause)return;
        Time.timeScale=previousScale*Mathf.Min(tutorialScale,Mathf.Min(reactiveActive?reactiveScale:1,
            hitActive?hitScale:1));
    }
    public void PulseHitSlowdown(float multiplier,float hold,float recovery)
    {
        if(!isActiveAndEnabled||hitActive||reasons!=RunPauseReason.None||Time.timeScale<=0)return;
        multiplier=Mathf.Clamp(multiplier,.1f,1f);if(multiplier>=1f)return;
        hitStartedFrame=Time.frameCount;if(!HasSlowdown)previousScale=Time.timeScale;hitMultiplier=hitScale=multiplier;
        hitHold=Mathf.Max(0,hold);hitRecovery=Mathf.Max(.001f,recovery);hitElapsed=0;hitActive=true;
        ApplyScale();
    }
    public void CancelHitSlowdown()
    {
        if(!hitActive)return;hitActive=false;
        // Do not release an unrelated pause which wrote timeScale=0.
        ApplyScale();
    }
    private void Update(){if(hitStartedFrame!=Time.frameCount)AdvanceHitSlowdown(Time.unscaledDeltaTime);}
    private void AdvanceHitSlowdown(float seconds)
    {
        if(!hitActive||seconds<=0)return;
        if(reasons!=RunPauseReason.None||Time.timeScale<=0){hitActive=false;return;}
        hitElapsed+=seconds;
        if(hitElapsed>=hitHold+hitRecovery){CancelHitSlowdown();return;}
        float t=Mathf.Clamp01((hitElapsed-hitHold)/hitRecovery);
        float eased=t*t*(3-2*t);
        hitScale=Mathf.Lerp(hitMultiplier,1,eased);ApplyScale();
    }
    private void OnApplicationFocus(bool focused)
    {
#if !UNITY_EDITOR
        if(focused||(player!=null&&(player.IsPlaying||player.IsHubLaunching)))Set(RunPauseReason.Focus,!focused);
#endif
    }
    private void OnApplicationPause(bool paused)
    {
#if !UNITY_EDITOR
        if(!paused||(player!=null&&(player.IsPlaying||player.IsHubLaunching)))Set(RunPauseReason.Focus,paused);
#endif
    }
    private void OnDisable()
    {
        bool restore=reasons!=RunPauseReason.None||(HasSlowdown&&Time.timeScale>0);
        reasons=RunPauseReason.None;hitActive=reactiveActive=false;tutorialScale=1;
        if(restore)Time.timeScale=previousScale;
    }
}
