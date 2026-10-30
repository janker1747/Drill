using System;
using UnityEngine;

[Flags] public enum RunPauseReason { None=0, ItemChoice=1, Focus=2, KatokSlots=4, Menu=8 }

public sealed class RunPauseController:MonoBehaviour
{
    private RunPauseReason reasons;
    private float previousScale=1;
    private PlayerSystem player;
    private float hitElapsed,hitHold,hitRecovery,hitMultiplier=1;
    private float hitScale=1,katokScale=1;
    private bool katokActive;
    private bool hitActive;
    private bool reactiveActive;
    private float reactiveScale=1;
    private int hitStartedFrame=-1;
    public RunPauseReason Reasons=>reasons;
    public bool HitSlowdownActive=>hitActive;
    public bool KatokSlowdownActive=>katokActive;
    private void Awake()=>player=GetComponent<PlayerSystem>();
    public void Set(RunPauseReason reason,bool paused)
    {
        var next=paused?reasons|reason:reasons&~reason;if(next==reasons)return;
        if(reasons==RunPauseReason.None)
        {
            if(!hitActive&&!katokActive&&!reactiveActive)previousScale=Time.timeScale;
            GetComponent<PlayerMovement>()?.DiscardInput();
        }
        // A real pause cancels the pulse, retaining the original (unslowed) rate.
        reasons=next;hitActive=false;ApplyScale(true);
    }
    // One owner for time: a sustained spin and the short hit pulse share the
    // unslowed baseline. Neither can release a real pause or overwrite the other.
    public void SetKatokSlowdown(bool active,float multiplier=1)
    {
        if(active&&!katokActive&&reasons==RunPauseReason.None&&!hitActive&&!reactiveActive)
        {if(Time.timeScale<=0)return;previousScale=Time.timeScale;}
        if(!active&&!katokActive)return;
        katokActive=active;katokScale=active?Mathf.Clamp(multiplier,.1f,1):1;
        ApplyScale();
    }
    public void SetReactiveSlowdown(bool active,float multiplier=1)
    {
        if(active&&!reactiveActive&&reasons==RunPauseReason.None&&!hitActive&&!katokActive)
        {if(Time.timeScale<=0)return;previousScale=Time.timeScale;}
        reactiveActive=active;reactiveScale=active?Mathf.Clamp(multiplier,.1f,1):1;
        ApplyScale();
    }
    private void ApplyScale(bool releaseOwnedPause=false)
    {
        if(reasons!=RunPauseReason.None){Time.timeScale=0;return;}
        if(Time.timeScale<=0&&!releaseOwnedPause)return;
        Time.timeScale=previousScale*Mathf.Min(reactiveActive?reactiveScale:1,Mathf.Min(katokActive?katokScale:1,hitActive?hitScale:1));
    }
    public void PulseHitSlowdown(float multiplier,float hold,float recovery)
    {
        if(!isActiveAndEnabled||hitActive||reasons!=RunPauseReason.None||Time.timeScale<=0)return;
        multiplier=Mathf.Clamp(multiplier,.1f,1f);if(multiplier>=1f)return;
        hitStartedFrame=Time.frameCount;if(!katokActive&&!reactiveActive)previousScale=Time.timeScale;hitMultiplier=hitScale=multiplier;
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
        bool restore=reasons!=RunPauseReason.None||((hitActive||katokActive||reactiveActive)&&Time.timeScale>0);
        reasons=RunPauseReason.None;hitActive=katokActive=reactiveActive=false;
        if(restore)Time.timeScale=previousScale;
    }
}
