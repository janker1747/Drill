using UnityEngine;

/// <summary>Demonstrates the device's input while waiting at the first rock of a run.</summary>
[DisallowMultipleComponent]
public sealed class FirstRockInputHint : MonoBehaviour
{
    [SerializeField] private FirstRunTutorialView view;
    private PlayerSystem player;
    private PlayerMovement movement;
    private RockGridSpawner grid;
    private MobileArrowControls touchControls;
    private RunPauseController pause;
    private bool waiting;
    private float idleSince;
    private static readonly Vector2Int[] Directions={Vector2Int.down,Vector2Int.left,Vector2Int.right};

    private void Awake()
    {
        player=GetComponent<PlayerSystem>();movement=GetComponent<PlayerMovement>();
        pause=GetComponent<RunPauseController>();
        grid=FindFirstObjectByType<RockGridSpawner>();
        touchControls=FindFirstObjectByType<MobileArrowControls>(FindObjectsInactive.Include);
    }
    private void OnEnable()
    {
        if(player!=null)player.RunPhaseChanged+=OnPhase;
        if(movement!=null)movement.StepStarted+=OnStep;
        if(grid!=null)grid.RockDestroyed+=OnRock;
    }
    private void OnDisable()
    {
        if(player!=null)player.RunPhaseChanged-=OnPhase;
        if(movement!=null)movement.StepStarted-=OnStep;
        if(grid!=null)grid.RockDestroyed-=OnRock;
        view?.ClearGesture();
    }
    private void OnPhase(RunPhase phase)
    {
        waiting=phase==RunPhase.Starting||phase==RunPhase.Playing;
        idleSince=Time.time;view?.ClearGesture();
    }
    private void OnStep(bool hitRock){idleSince=Time.time;view?.ClearGesture();}
    private void OnRock(RockDestroyedInfo info)
    {
        if(!waiting||info.Secondary||player==null||!player.IsPlaying||player.IsHubLaunching)return;
        waiting=false;view?.ClearGesture();
    }
    private void LateUpdate()
    {
        if(!waiting||view==null||player==null||movement==null||grid==null)return;
        if(!player.IsPlaying||player.IsHubLaunching||movement.IsMoving||Time.timeScale<=0||
            (pause!=null&&pause.Reasons!=RunPauseReason.None))
        {idleSince=Time.time;view.ClearGesture();return;}
        float phase=((Time.time-idleSince)%2.4f)/1.4f;
        if(phase>=1f){view.ClearGesture();return;}
        var origin=grid.CellAt(player.transform.position);
        foreach(var direction in Directions)
        {
            var cell=origin+direction;
            if(!grid.IsEncounterRock(cell))continue;
            bool touch=touchControls!=null?touchControls.IsSupported:Application.isMobilePlatform;
            view.ShowGesture(grid.WorldAt(origin),grid.WorldAt(cell),phase,touch);
            return;
        }
        view.ClearGesture();
    }
}
