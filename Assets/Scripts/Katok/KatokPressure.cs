using System;
using UnityEngine;

/// <summary>One allocation-free pressure timer for lingering near a drilling position.</summary>
[DefaultExecutionOrder(-40), DisallowMultipleComponent]
public sealed class KatokPressure : MonoBehaviour
{
    private enum Phase { Idle, Watching, Boosting, Cooldown }
    [SerializeField] private ChazerController pursuer;
    [SerializeField] private PlayerSystem player;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private RockGridSpawner grid;
    [SerializeField] private HubController hub;
    [SerializeField, Min(1)] private int sideCells=15;
    [SerializeField, Min(.1f)] private float watchSeconds=4f, boostSeconds=3f, cooldownSeconds=8f;
    [SerializeField, Min(0f)] private float warningLeadSeconds=1f;
    [SerializeField, Range(0f,1f)] private float speedBonus=.25f;
    private Phase phase;
    private Vector2Int topCenter;
    private int activeSideCells;
    private float remaining;
    private bool warned,leftDuringPressure;
    public bool IsWatching=>phase==Phase.Watching;
    public bool IsWarning=>IsWatching&&warned;
    public bool IsBoosting=>phase==Phase.Boosting;
    public float SpeedBonus=>IsBoosting?speedBonus:0f;
    public float Remaining=>remaining;
    public event Action WarningStarted;

    private void Awake()
    {
        if(pursuer==null)pursuer=GetComponent<ChazerController>();
        if(player==null)player=FindFirstObjectByType<PlayerSystem>();
        if(movement==null&&player!=null)movement=player.GetComponent<PlayerMovement>();
        if(hub==null&&player!=null)hub=player.GetComponent<HubController>();
        if(grid==null)grid=FindFirstObjectByType<RockGridSpawner>();
    }
    private void OnEnable(){if(movement!=null)movement.StepStarted+=OnStep;}
    private void OnDisable(){if(movement!=null)movement.StepStarted-=OnStep;ResetState();}
    private bool CanRun=>player!=null&&player.IsPlaying&&!player.IsDead&&!player.IsHubLaunching&&pursuer!=null&&!pursuer.TutorialHeld&&pursuer.isActiveAndEnabled&&pursuer.IsChasing&&movement!=null&&grid!=null;
    private void OnStep(bool hitRock)
    {
        if(!hitRock||phase!=Phase.Idle||!CanRun)return;
        StartWatching();
    }
    private void StartWatching()
    {
        topCenter=grid.CellAt(movement.ProgressPosition);
        activeSideCells=Mathf.Max(1,sideCells-player.SpeedUpgradeLevel);
        phase=Phase.Watching;remaining=watchSeconds;warned=false;leftDuringPressure=false;
    }
    private bool Outside()
    {
        Vector2Int now=grid.CellAt(movement.ProgressPosition);
        int left=(activeSideCells-1)/2;
        return now.x<topCenter.x-left||now.x>topCenter.x+activeSideCells-1-left||
            now.y>topCenter.y||now.y<topCenter.y-activeSideCells+1;
    }
    private void Update(){if(Time.timeScale>0)Advance(Time.deltaTime);}
    private void Advance(float seconds)
    {
        if(!CanRun){ResetState();return;}
        if(seconds<=0||phase==Phase.Idle)return;
        bool outside=Outside();
        if(phase==Phase.Watching)
        {
            if(outside){ResetState();return;}
            if(player.PursuitStatus!=null&&player.PursuitStatus.IsFrozen)return;
            remaining=Mathf.Max(0,remaining-seconds);
            if(!warned&&remaining<=warningLeadSeconds){warned=true;WarningStarted?.Invoke();}
            if(remaining<=0){phase=Phase.Boosting;remaining=boostSeconds;}
            return;
        }
        if(outside)leftDuringPressure=true;
        if(phase==Phase.Boosting&&(pursuer.IsStopped||pursuer.IsRetreating||pursuer.CooldownRemaining>0))return;
        remaining=Mathf.Max(0,remaining-seconds);
        if(remaining>0)return;
        if(phase==Phase.Boosting){phase=Phase.Cooldown;remaining=cooldownSeconds;}
        else if(!leftDuringPressure&&!outside)StartWatching();
        else ResetState();
    }
    private void ResetState(){phase=Phase.Idle;remaining=0;warned=false;leftDuringPressure=false;}
}
