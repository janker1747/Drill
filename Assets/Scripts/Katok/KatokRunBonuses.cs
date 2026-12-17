using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-30),DisallowMultipleComponent]
public sealed class KatokRunBonuses : MonoBehaviour
{
    [SerializeField] private KatokBonusCatalog catalog;
    [SerializeField] private ChazerController controller;
    [SerializeField] private PlayerSystem player;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerPursuitStatus statuses;
    [SerializeField] private RunPauseController pause;
    [SerializeField] private Camera gameCamera;
    [SerializeField] private RockGridSpawner rockSpawner;
    [SerializeField] private SpriteRenderer rocket,rocketExhaust,warningIcon,turboExhaust;
    [SerializeField] private LineRenderer targetOutline,targetCountdown,impactOutline;
    [SerializeField] private ControlSpriteLibrary controlSprites;
    private SpriteRenderer targetReticle;
    private float reticleClock;
    public KatokBonusRun Run {get;private set;}
    public KatokBonusCatalog Catalog=>catalog;
    public PlayerSystem Player=>player;
    public bool IsSpinning {get;private set;}
    public bool IsQuickSpin {get;private set;}
    public float SpinElapsed {get;private set;}
    public float SpinMilestoneDepth {get;private set;}
    public float ReelElapsed=>Mathf.Max(0,SpinElapsed-catalog.entranceSeconds);
    public float PresentationSeconds=>catalog.entranceSeconds+catalog.spinSeconds+catalog.resultSeconds+catalog.exitSeconds;
    public bool ResultVisible=>IsSpinning&&ReelElapsed>=catalog.spinSeconds;
    public bool IsWinding {get;private set;}
    public bool HasProjectile {get;private set;}
    public KatokBonusKind PreparingKind {get;private set;}
    public Vector3 AimPosition {get;private set;}
    public Vector3 ProjectilePosition=>projectilePosition;
    public float FlightRemaining=>flight;
    internal enum SalvoDisplay { Unarmed, Countdown, Ready, Aiming, Firing, Paused }
    internal SalvoDisplay GetSalvoDisplay(out float seconds,out float duration)
    {
        seconds=0;duration=1;
        if(catalog==null||Run==null||!HasWeapons())return SalvoDisplay.Unarmed;
        if(IsWinding&&PreparingKind!=KatokBonusKind.Turbo)
        {
            seconds=windup;duration=Mathf.Max(.1f,warningDuration);
            return SalvoDisplay.Aiming;
        }
        if(HasProjectile||SalvoRemaining>0)return SalvoDisplay.Firing;
        if(controller==null||!controller.IsChasing||controller.TutorialHeld||controller.IsRetreating)return SalvoDisplay.Paused;
        duration=Mathf.Max(.1f,catalog.rocketCooldown);
        seconds=Mathf.Max(rocketWait,Mathf.Max(gap,impactSeconds));
        seconds=Mathf.Max(seconds,controller.StoppedSeconds+controller.CooldownRemaining);
        if(IsWinding)seconds=Mathf.Max(seconds,windup+catalog.abilityGap);
        return seconds>0?SalvoDisplay.Countdown:SalvoDisplay.Ready;
    }
    public int SalvoRemaining {get;private set;}
    public float TurboSeconds {get;private set;}
    public float MarkSeconds {get;private set;}
    public int ShotsFired {get;private set;}
    public int ProjectileHits {get;private set;}
    public event Action Changed;
    public event Action<Vector3> RocketImpact;
    public event Action<bool> SpinStarted;
    public event Action<int,bool> ReelStopped;
    public event Action<int,bool> SpinResolved;
    private RockMines mines;
    private HubController hub;
    private KatokPressure pressure;
    private int quickThroughMilestone;
    private float mineSpeedBonus;
    float windup,warningDuration,rocketWait,turboWait,gap,markPower,flight,flightDuration,plannedFlight,impactSeconds,exhaustClock;
    bool resolved;
    int weaponCursor=2;
    int projectileRank;
    int salvoRank;
    KatokBonusKind salvoKind;
    KatokBonusKind projectileKind;
    Vector3 projectilePosition,projectileVelocity,projectileStart,previousPlayer,impactPosition;
    Vector3 previousAbilityPlayer;
    bool hasPreviousAbilityPlayer;
    Vector3 rocketScale=Vector3.one;
    Color impactColor;
    Vector2 impactHalfSize;
    readonly Vector3[] corners=new Vector3[5];
    readonly KatokBonusKind[] volley=new KatokBonusKind[30];
    readonly int[] volleyRanks=new int[30];
    readonly Vector2Int[] volleyTargets=new Vector2Int[30];
    readonly Vector3[] mineQueue=new Vector3[128];
    readonly Vector3[] dangerQueue=new Vector3[128];
    readonly HashSet<Vector2Int> dangerCells=new HashSet<Vector2Int>();
    readonly LineRenderer[] dangerLines=new LineRenderer[128];
    int volleyLength,volleyIndex,targetCount;
    public float SpeedMultiplier
    {
        get
        {
            if(catalog==null||Run==null)return 1;
            int engine=Run.Rank(KatokBonusKind.Motor);
            float bonus=engine>0?catalog.Get(KatokBonusKind.Motor).Power(engine):0;
            if(TurboSeconds>0)bonus+=catalog.Get(KatokBonusKind.Turbo).Power(Run.Rank(KatokBonusKind.Turbo));
            if(MarkSeconds>0)bonus+=markPower;
            if(pressure!=null)bonus+=pressure.SpeedBonus;
            return Mathf.Clamp(1+bonus,1,Mathf.Max(1,catalog.maximumSpeedMultiplier))+mineSpeedBonus;
        }
    }
    void Awake()
    {
        if(controller==null)controller=GetComponent<ChazerController>();
        pressure=GetComponent<KatokPressure>();
        if(player==null)player=FindFirstObjectByType<PlayerSystem>();
        if(player!=null)
        {
            if(movement==null)movement=player.GetComponent<PlayerMovement>();
            if(statuses==null)statuses=player.GetComponent<PlayerPursuitStatus>();
            if(pause==null)pause=player.GetComponent<RunPauseController>();
            hub=player.GetComponent<HubController>();
        }
        if(gameCamera==null)gameCamera=Camera.main;
        if(rockSpawner==null)rockSpawner=FindFirstObjectByType<RockGridSpawner>();
        if(controlSprites!=null)
        {
            var obj=new GameObject("Animated landing reticle");
            obj.transform.SetParent(targetOutline!=null?targetOutline.transform.parent:transform,false);
            targetReticle=obj.AddComponent<SpriteRenderer>();
            targetReticle.sortingOrder=85;
            targetReticle.enabled=false;
        }
        mines=FindFirstObjectByType<RockMines>();
        if(rocket!=null)rocketScale=rocket.transform.localScale;
        if(targetOutline!=null)for(int i=0;i<dangerLines.Length;i++)
        {dangerLines[i]=Instantiate(targetOutline,targetOutline.transform.parent);dangerLines[i].name="Mine danger cell";dangerLines[i].enabled=false;}
        Run=new KatokBonusRun(unchecked(Environment.TickCount*397+GetInstanceID()));
        rocketWait=catalog!=null?catalog.rocketCooldown:18;turboWait=catalog!=null?catalog.turboCooldown:14;
        HideVisuals();
    }
    void OnEnable()
    {
        if(player!=null){player.DepthChanged+=ObserveDepth;player.Died+=EndRun;}
        if(controller!=null)controller.Stopped+=Interrupt;
    }
    void OnDisable()
    {
        if(player!=null){player.DepthChanged-=ObserveDepth;player.Died-=EndRun;}
        if(controller!=null)controller.Stopped-=Interrupt;
        EndRun();
    }
    void OnDestroy(){if(targetReticle!=null)Destroy(targetReticle.gameObject);}
    void ObserveDepth(float depth)
    {
        if(Run==null||catalog==null)return;
        Run.ObserveDepth(depth,catalog);
        if(hub!=null&&hub.IsReactiveBoosting)quickThroughMilestone=Mathf.Max(quickThroughMilestone,Run.ReachedMilestones);
    }
    void Update()
    {
        if(catalog==null||player==null||Run==null)return;
        if(controller!=null&&controller.TutorialHeld){if(player.IsPlaying&&!player.IsDead)ObserveDepth(player.MaximumDepth);return;}
        if(IsSpinning)
        {
            if(player.IsDead||!player.IsPlaying){EndRun();return;}
            if(pause!=null&&pause.Reasons!=RunPauseReason.None||Time.timeScale<=0)return;
            AdvanceSpin(Time.unscaledDeltaTime);
        }
        if(!player.IsPlaying||player.IsDead)return;
        ObserveDepth(player.MaximumDepth);
        if(!IsSpinning&&(!player.IsHubLaunching||(hub!=null&&hub.IsReactiveBoosting))&&Run.Pending>0&&Time.timeScale>0&&
            (pause==null||pause.Reasons==RunPauseReason.None))
            BeginSpin();
        AdvanceAbilities(Time.deltaTime);
    }
    public bool BeginSpin()
    {
        if(rockSpawner!=null&&rockSpawner.TunnelDefersChoices)return false;
        if(controller!=null&&controller.TutorialHeld)return false;
        if(IsSpinning||Run==null||Run.Pending<=0||catalog==null||player==null||!player.IsPlaying||player.IsDead||pause==null)return false;
        if(player.IsHubLaunching&&(hub==null||!hub.IsReactiveBoosting))return false;
        if(pause.Reasons!=RunPauseReason.None||Time.timeScale<=0)return false;
        SpinMilestoneDepth=catalog.MilestoneAt(Run.CompletedMilestones);
        Run.Roll(catalog);SpinElapsed=0;resolved=false;IsSpinning=true;
        IsQuickSpin=Run.CompletedMilestones<quickThroughMilestone;
        SpinStarted?.Invoke(IsQuickSpin);Changed?.Invoke();return true;
    }
    public bool TryBeginPendingSpin()
    {
        if(player==null||catalog==null||Run==null)return false;
        ObserveDepth(player.MaximumDepth);return Run.Pending>0&&BeginSpin();
    }
    public void AdvanceSpin(float seconds)
    {
        if(!IsSpinning||seconds<=0)return;
        if(pause!=null&&pause.Reasons!=RunPauseReason.None||Time.timeScale<=0)return;
        float previousReel=ReelElapsed;
        SpinElapsed+=seconds*(IsQuickSpin?4f:1f);
        for(int i=0;i<3;i++)
        {
            float stop=catalog.spinSeconds*(.6f+i*.2f);
            if(previousReel<stop&&ReelElapsed>=stop)ReelStopped?.Invoke(i,IsQuickSpin);
        }
        if(!resolved&&ReelElapsed>=catalog.spinSeconds)
        {
            var kind=Run.ResultKind;int oldRank=Run.Rank(kind);
            resolved=true;Run.Resolve();
            if(Run.ResultChanged&&kind>=KatokBonusKind.Ice&&oldRank==0&&!HasProjectile&&!IsWinding&&SalvoRemaining==0)
                rocketWait=Mathf.Min(rocketWait,Mathf.Max(0,catalog.firstRocketDelay));
            SpinResolved?.Invoke(Run.ResultRank,IsQuickSpin);Changed?.Invoke();
        }
        if(SpinElapsed>=PresentationSeconds)
        {IsSpinning=false;IsQuickSpin=false;Changed?.Invoke();}
    }
    public void ApplyMark(int rank)
    {
        var e=catalog.Get(KatokBonusKind.Mark);markPower=Mathf.Max(MarkSeconds>0?markPower:0,e.Power(rank));
        MarkSeconds=Mathf.Max(MarkSeconds,e.Duration(rank));
    }
    public bool TryJamRandomBonus(System.Random selection,out KatokBonusKind removed)
    {
        removed=default;if(IsSpinning||Run==null||!Run.TryRemoveRandomBonus(selection,out removed))return false;
        if(removed==KatokBonusKind.Turbo)TurboSeconds=0;
        if(IsWinding&&PreparingKind==removed){IsWinding=false;windup=0;gap=Mathf.Max(gap,.25f);}
        // Purge this weapon from the queued salvo. Already launched rockets
        // retain their physical flight, and other owned weapons keep their turns.
        int write=volleyIndex;
        for(int read=volleyIndex;read<volleyLength;read++)if(volley[read]!=removed)
        {volley[write]=volley[read];volleyRanks[write++]=volleyRanks[read];}
        volleyLength=write;SalvoRemaining=Mathf.Max(0,volleyLength-volleyIndex);
        RenderVisuals(0);Changed?.Invoke();return true;
    }
    public void AdvanceAbilities(float dt)
    {
        if(dt<=0||catalog==null||player==null||!player.IsPlaying||player.IsDead)return;
        Vector3 currentPlayer=player.transform.position;
        Vector3 previousFramePlayer=hasPreviousAbilityPlayer?previousAbilityPlayer:currentPlayer;
        previousAbilityPlayer=currentPlayer;hasPreviousAbilityPlayer=true;
        TurboSeconds=Mathf.Max(0,TurboSeconds-dt);MarkSeconds=Mathf.Max(0,MarkSeconds-dt);
        gap=Mathf.Max(0,gap-dt);rocketWait=Mathf.Max(0,rocketWait-dt);turboWait=Mathf.Max(0,turboWait-dt);
        impactSeconds=Mathf.Max(0,impactSeconds-dt);
        if(HasProjectile)AdvanceProjectile(dt);
        if(controller==null||!controller.IsChasing||controller.IsStopped||controller.IsRetreating||controller.CooldownRemaining>0)
        {if(IsWinding||SalvoRemaining>0)Interrupt();RenderVisuals(dt);return;}
        if(IsWinding)
        {
            if(PreparingKind==KatokBonusKind.Turbo&&!InView(transform.position)){Interrupt();RenderVisuals(dt);return;}
            float warningUsed=Mathf.Min(dt,Mathf.Max(0,windup));
            windup=Mathf.Max(0,windup-dt);
            if(windup<=.00001f)
            {
                IsWinding=false;gap=catalog.abilityGap;
                if(PreparingKind==KatokBonusKind.Turbo)
                {TurboSeconds=catalog.Get(PreparingKind).Duration(Run.Rank(PreparingKind));turboWait=catalog.turboCooldown;}
                else
                {
                    LaunchProjectile();rocketWait=catalog.rocketCooldown;
                    if(HasProjectile)
                    {
                        previousPlayer=Vector3.Lerp(previousFramePlayer,currentPlayer,warningUsed/dt);
                        float remainder=dt-warningUsed;
                        if(remainder>0)AdvanceProjectile(remainder);
                    }
                }
            }
        }
        else if(!HasProjectile&&impactSeconds<=0&&gap<=0&&InView(player.transform.position))
        {
            if(SalvoRemaining>0){SalvoRemaining--;BeginWarning(volley[volleyIndex++],true);RenderVisuals(dt);return;}
            bool rocketReady=rocketWait<=0&&HasWeapons();
            bool turboReady=turboWait<=0&&Run.Rank(KatokBonusKind.Turbo)>0&&TurboSeconds<=0&&InView(transform.position);
            // Shared warning/attack slot: several systems never attack together.
            if(rocketReady){BuildVolley();if(volleyLength>0){SalvoRemaining=volleyLength-1;BeginWarning(volley[volleyIndex++],true);}}
            else if(turboReady)BeginWarning(KatokBonusKind.Turbo);
        }
        RenderVisuals(dt);
    }
    bool HasWeapons(){for(int i=2;i<8;i++)if(Run.Rank((KatokBonusKind)i)>0)return true;return false;}
    void BuildVolley()
    {
        volleyLength=volleyIndex=targetCount=0;
        for(int round=0;round<catalog.maximumRocketsPerSalvo;round++)
            for(int i=2;i<8&&volleyLength<volley.Length;i++)
            {var kind=(KatokBonusKind)i;if(Run.Rank(kind)>0&&Run.RocketCount(kind)>round){volley[volleyLength]=kind;volleyRanks[volleyLength++]=Run.Rank(kind);}}
    }
    KatokBonusKind NextWeapon()
    {
        for(int i=0;i<5;i++){int n=2+(weaponCursor-2+i)%5;if(Run.Rank((KatokBonusKind)n)>0){weaponCursor=2+(n-1)%5;return (KatokBonusKind)n;}}
        return KatokBonusKind.Ice;
    }
    void BeginWarning(KatokBonusKind kind,bool continuation=false)
    {
        PreparingKind=kind;IsWinding=true;
        if(kind>=KatokBonusKind.Ice)salvoRank=continuation&&volleyIndex>0&&volleyIndex<=volleyLength?volleyRanks[volleyIndex-1]:Run.Rank(kind);
        // Predict once before the telegraph. The announced landing cell never
        // follows a dodge, even after launch or after the pursuer leaves view.
        AimPosition=kind==KatokBonusKind.Turbo?transform.position:PredictLanding();
        // If a mine is close to the predicted landing point, aim at it so the
        // area attack can actually threaten the player's route. The warning
        // remains fixed and shows the full area before launch.
        if(kind!=KatokBonusKind.Turbo&&movement!=null)
        {
            Vector3 predicted=AimPosition;Vector2 size=movement.CellSize;Vector3 best=predicted;
            float bestScore=float.NegativeInfinity;
            for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++)
            {
                Vector3 candidate=predicted+new Vector3(x*size.x,y*size.y,0);
                if(!InView(candidate))continue;
                Vector3 current=movement.ProgressPosition;
                if(Mathf.Abs(candidate.x-current.x)>size.x*2.5f||Mathf.Abs(candidate.y-current.y)>size.y*2.5f)continue;
                Vector2Int cell=new Vector2Int(Mathf.RoundToInt(candidate.x/size.x),Mathf.RoundToInt(candidate.y/size.y));
                bool used=false;for(int i=0;i<targetCount;i++)if(volleyTargets[i]==cell){used=true;break;}
                if(used)continue;
                float score=(mines!=null&&mines.HasMine(candidate)?100f:0f)-Mathf.Abs(x)-Mathf.Abs(y)+UnityEngine.Random.value*.2f;
                if(score>bestScore){bestScore=score;best=candidate;}
            }
            AimPosition=best;if(targetCount<volleyTargets.Length)volleyTargets[targetCount++]=new Vector2Int(Mathf.RoundToInt(best.x/size.x),Mathf.RoundToInt(best.y/size.y));
        }
        warningDuration=kind==KatokBonusKind.Turbo?Mathf.Max(.3f,catalog.warningSeconds):Mathf.Max(.2f,catalog.rocketWarningSeconds);
        plannedFlight=PreferredFlightTime(Vector3.Distance(ShotOrigin(AimPosition),AimPosition));
        if(kind!=KatokBonusKind.Turbo&&movement!=null&&movement.PredictionDirection!=Vector2Int.zero)
        {
            var d=movement.PredictionDirection;var current=movement.ProgressPosition;
            float cells=d.x!=0?(AimPosition.x-current.x)/(d.x*movement.CellSize.x):(AimPosition.y-current.y)/(d.y*movement.CellSize.y);
            if(cells>0)
            {
                float arrival=cells/Mathf.Max(.1f,movement.PredictionStepRate);
                float minWarning=Mathf.Clamp(catalog.rocketMinWarning,.2f,warningDuration);
                plannedFlight=Mathf.Min(plannedFlight,Mathf.Max(Mathf.Max(.1f,catalog.rocketMinimumFlight),arrival-minWarning));
                warningDuration=Mathf.Clamp(arrival-plannedFlight,minWarning,warningDuration);
            }
        }
        windup=warningDuration;
        if(kind!=KatokBonusKind.Turbo)player?.ObserveDiary(DiaryEntryId.Rocket);
        Changed?.Invoke();
    }
    float PreferredFlightTime(float distance)=>Mathf.Clamp(distance/Mathf.Max(1,catalog.rocketSpeed),
        Mathf.Max(.1f,Mathf.Max(catalog.rocketMinimumFlight,catalog.rocketPreferredFlight)),Mathf.Max(catalog.rocketPreferredFlight,catalog.rocketLifetime));
    Vector3 ShotOrigin(Vector3 target)
    {
        Vector3 start=transform.position,delta=target-start;delta.z=0;
        if(gameCamera==null||!gameCamera.isActiveAndEnabled)return start;
        Vector3 from=gameCamera.WorldToViewportPoint(start),to=gameCamera.WorldToViewportPoint(target);
        if(from.x>=0&&from.x<=1&&from.y>=0&&from.y<=1)
            return start+(delta.sqrMagnitude>.001f?delta.normalized:Vector3.down)*1.2f;
        // Clip the physical launcher-to-target ray to just outside the camera.
        // This is only the projectile's visual origin; the pursuer never moves.
        float entry=0;const float edge=.06f;
        if(from.x< -edge&&to.x>from.x)entry=Mathf.Max(entry,(-edge-from.x)/(to.x-from.x));
        if(from.x>1+edge&&to.x<from.x)entry=Mathf.Max(entry,(1+edge-from.x)/(to.x-from.x));
        if(from.y< -edge&&to.y>from.y)entry=Mathf.Max(entry,(-edge-from.y)/(to.y-from.y));
        if(from.y>1+edge&&to.y<from.y)entry=Mathf.Max(entry,(1+edge-from.y)/(to.y-from.y));
        return Vector3.Lerp(start,target,Mathf.Clamp01(entry));
    }
    Vector3 PredictLanding()
    {
        Vector3 current=movement!=null?movement.ProgressPosition:player.transform.position;
        Vector3 aligned=movement!=null?movement.SnapToCell(current):current;
        if(movement==null)return current;
        var direction=movement.PredictionDirection;
        if(direction==Vector2Int.zero)return InView(aligned)?aligned:current;
        float flightTime=PreferredFlightTime(Vector3.Distance(ShotOrigin(current),current));
        int cells=Mathf.Clamp(Mathf.RoundToInt(movement.PredictionStepRate*(catalog.rocketWarningSeconds+flightTime)),1,Mathf.Max(1,catalog.rocketLeadCells));
        if(catalog.rocketLeadCells<=0)cells=0;
        Vector3 step=new(direction.x*movement.CellSize.x,direction.y*movement.CellSize.y,0);
        for(int lead=cells;lead>=0;lead--)
        {
            Vector3 candidate=aligned+step*lead;
            if(InView(candidate))return candidate;
        }
        return current;
    }
    void LaunchProjectile()
    {
        projectileStart=projectilePosition=ShotOrigin(AimPosition);
        Vector3 delta=AimPosition-projectilePosition;delta.z=0;
        if(delta.sqrMagnitude<.001f)delta=Vector3.down;
        Vector3 direction=delta.normalized;
        projectileVelocity=direction*catalog.rocketSpeed;
        previousPlayer=player.transform.position;
        flight=flightDuration=plannedFlight;
        HasProjectile=true;ShotsFired++;
        projectileKind=PreparingKind;projectileRank=salvoRank;
        if(rocket!=null){rocket.sprite=catalog.Get(PreparingKind).icon;rocket.color=PreparingKind==KatokBonusKind.Damage?new Color(1f,.4f,.3f):Color.white;rocket.transform.rotation=Quaternion.FromToRotation(Vector3.down,direction);}
    }
    void AdvanceProjectile(float dt)
    {
        float used=Mathf.Min(dt,flight);flight=Mathf.Max(0,flight-used);
        float t=1-flight/Mathf.Max(.001f,flightDuration);
        projectilePosition=Vector3.Lerp(projectileStart,AimPosition,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*catalog.rocketArcHeight);
        projectileVelocity=(AimPosition-projectileStart+Vector3.up*(Mathf.PI*catalog.rocketArcHeight*Mathf.Cos(t*Mathf.PI)))/Mathf.Max(.001f,flightDuration);
        if(flight<=0)
        {
            // Only the announced ground area hits, at landing time. Passing
            // beneath the flying sprite is safe; low-FPS overshoot is sampled
            // at the actual landing fraction of this frame.
            Vector3 atImpact=Vector3.Lerp(previousPlayer,player.transform.position,used/Mathf.Max(.0001f,dt));
            var mineKind=mines!=null?mines.DetonateKind(AimPosition):RockMineKind.None;
            bool mine=mineKind==RockMineKind.Area;
            Vector2 cell=movement!=null?movement.CellSize:new Vector2(3,3);
            Color blastColor=catalog.Get(projectileKind).color;
            Vector2 size=RocketAreaSize(mineKind,cell);
            bool hit=ResolveRocketArea(atImpact,AimPosition,size,blastColor);
            if(mineKind==RockMineKind.PursuerSpeed)mineSpeedBonus+=.001f;
            if(mine){int head=0,tail=1;mineQueue[0]=AimPosition;while(head<tail){Vector3 origin=mineQueue[head++];for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
                if(x==0&&y==0)continue;Vector3 pos=origin+new Vector3(x*cell.x,y*cell.y,0);var k=mines.DetonateKind(pos);if(k==RockMineKind.None)continue;
                if(k==RockMineKind.PursuerSpeed)mineSpeedBonus+=.001f;
                if(k==RockMineKind.Area){if(ResolveRocketArea(atImpact,pos,RocketAreaSize(k,cell),blastColor))hit=true;if(tail<mineQueue.Length)mineQueue[tail++]=pos;}
            }}}
            if(hit)
            {ProjectileHits++;statuses?.ApplyRocket(projectileKind,projectileRank);}
            // Flying over rocks is safe. Only the announced landing cell is
            // destroyed, after mine effects have read the intact ground.
            rockSpawner?.DestroyRockFromPursuerAt(AimPosition);
            projectilePosition=AimPosition;HasProjectile=false;
            gap=SalvoRemaining>0?Mathf.Max(.05f,catalog.salvoGap):catalog.abilityGap;
            if(SalvoRemaining<=0)rocketWait=catalog.rocketCooldown;
            impactPosition=AimPosition;
            impactHalfSize=size*.5f;
            impactColor=blastColor;
            impactSeconds=.25f;
            gameCamera?.GetComponent<CameraFollow>()?.Shake(mine ? .32f : .16f,mine ? .25f : .16f);
            RocketImpact?.Invoke(AimPosition);
        }
        previousPlayer=player.transform.position;
    }
    Vector2 RocketAreaSize(RockMineKind kind,Vector2 cell)
    {
        return kind==RockMineKind.Area ? cell*3f : Vector2.one*(2f*ImpactRadius);
    }

    bool ResolveRocketArea(Vector3 playerAtImpact,Vector3 center,Vector2 size,Color tint)
    {
        rockSpawner?.PlayRocketImpact(center,size,tint,catalog.rocketImpactFrames);
        Vector3 delta=playerAtImpact-center;
        return Mathf.Abs(delta.x)<size.x*.5f && Mathf.Abs(delta.y)<size.y*.5f;
    }
    void RenderMineDanger(Vector3 center,Color color,bool active)
    {
        int shown=0;
        if(active&&mines!=null&&movement!=null&&dangerLines[0]!=null)
        {
            var first=mines.KindAt(center);Vector2 size=movement.CellSize;
            if(first==RockMineKind.Area)
            {
                dangerCells.Clear();int head=0,tail=1;dangerQueue[0]=center;
                while(head<tail&&shown<dangerLines.Length)
                {
                    Vector3 origin=dangerQueue[head++];var kind=mines.KindAt(origin);
                    for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)
                    {
                        Vector3 pos=origin+new Vector3(x*size.x,y*size.y,0);
                        var key=new Vector2Int(Mathf.RoundToInt(pos.x/size.x),Mathf.RoundToInt(pos.y/size.y));
                        if(!dangerCells.Add(key))continue;
                        if(shown<dangerLines.Length){var line=dangerLines[shown++];line.enabled=InView(pos);if(line.enabled)Square(line,pos,Mathf.Min(size.x,size.y)*.48f,color);}
                        var next=mines.KindAt(pos);
                        if(kind==RockMineKind.Area&&next==RockMineKind.Area&&tail<dangerQueue.Length)dangerQueue[tail++]=pos;
                    }
                }
            }
        }
        for(int i=shown;i<dangerLines.Length;i++)if(dangerLines[i]!=null)dangerLines[i].enabled=false;
    }
    float ImpactRadius=>(movement!=null?Mathf.Min(movement.CellSize.x,movement.CellSize.y):3)*Mathf.Clamp(catalog.rocketImpactRadiusCells,.15f,.49f);
    public void Interrupt()
    {
        IsWinding=false;SalvoRemaining=0;TurboSeconds=0;windup=0;gap=catalog!=null?catalog.abilityGap:3;
        rocketWait=Mathf.Max(rocketWait,3);turboWait=Mathf.Max(turboWait,3);
        if(!HasProjectile){if(targetOutline!=null)targetOutline.enabled=false;if(targetCountdown!=null)targetCountdown.enabled=false;}
        if(!HasProjectile&&targetReticle!=null)targetReticle.enabled=false;
        if(warningIcon!=null)warningIcon.enabled=false;
        if(turboExhaust!=null)turboExhaust.enabled=false;
        Changed?.Invoke();
    }
    public void OnTrailRelocated()
    {
        // Keep the announced rocket if the scripted launch repositions Katok.
        // Only an offscreen turbo animation is cancelled; real stuns interrupt
        // attacks separately through Interrupt().
        if(IsWinding&&PreparingKind==KatokBonusKind.Turbo&&!InView(transform.position))
        {IsWinding=false;windup=0;if(warningIcon!=null)warningIcon.enabled=false;if(targetOutline!=null)targetOutline.enabled=false;if(targetReticle!=null)targetReticle.enabled=false;}
        Changed?.Invoke();
    }
    bool InView(Vector3 position)
    {
        if(gameCamera==null||!gameCamera.isActiveAndEnabled)return false;
        var p=gameCamera.WorldToViewportPoint(position);
        return p.z>=gameCamera.nearClipPlane&&p.z<=gameCamera.farClipPlane&&p.x>=.03f&&p.x<=.97f&&p.y>=.04f&&p.y<=.96f;
    }
    internal bool TryGetVisibleRocketTarget(out Vector3 position)
    {
        position=AimPosition;
        return (HasProjectile||(IsWinding&&PreparingKind!=KatokBonusKind.Turbo))&&InView(position)&&
            ((targetReticle!=null&&targetReticle.enabled&&targetReticle.gameObject.activeInHierarchy&&targetReticle.sprite!=null)||
             (targetOutline!=null&&targetOutline.enabled&&targetOutline.gameObject.activeInHierarchy));
    }
    void RenderVisuals(float dt)
    {
        bool warning=IsWinding&&(PreparingKind!=KatokBonusKind.Turbo||InView(transform.position));
        Vector3 marker=PreparingKind==KatokBonusKind.Turbo?transform.position:AimPosition;
        bool landing=HasProjectile||(warning&&PreparingKind!=KatokBonusKind.Turbo);
        var markerKind=HasProjectile?projectileKind:PreparingKind;
        bool marked=(landing||warning)&&InView(marker);
        Color tint=catalog.Get(markerKind).color;
        reticleClock=Mathf.Repeat(reticleClock+dt,60f);
        RenderMineDanger(marker,tint,landing&&marked);
        float remaining=HasProjectile?flight:windup+plannedFlight;
        float fraction=Mathf.Clamp01(remaining/Mathf.Max(.1f,warningDuration+(HasProjectile?flightDuration:plannedFlight)));
        if(targetReticle!=null)
        {
            targetReticle.enabled=marked;
            if(marked)
            {
                targetReticle.sprite=controlSprites.Crosshair(reticleClock);
                targetReticle.color=Color.Lerp(tint,Color.white,.25f);
                targetReticle.transform.position=marker+new Vector3(0,0,-.6f);
                float diameter=ImpactRadius*2.5f;
                float frameWidth=targetReticle.sprite!=null?targetReticle.sprite.bounds.size.x:1f;
                targetReticle.transform.localScale=Vector3.one*(diameter/Mathf.Max(.001f,frameWidth));
            }
        }
        if(targetOutline!=null)
        {
            targetOutline.enabled=marked;
            if(marked){var c=Color.Lerp(tint,Color.white,.2f+.2f*Mathf.Sin((1-fraction)*28));var mineKind=mines!=null?mines.KindAt(marker):RockMineKind.None;float danger=landing&&mineKind==RockMineKind.Area&&movement!=null?Mathf.Min(movement.CellSize.x,movement.CellSize.y)*1.5f:ImpactRadius;Square(targetOutline,marker,landing?danger:1.28f,c);}
        }
        if(targetCountdown!=null)
        {targetCountdown.enabled=marked&&landing;if(targetCountdown.enabled)Square(targetCountdown,marker,Mathf.Max(.12f,ImpactRadius*fraction),tint);}
        if(warningIcon!=null)
        {
            warningIcon.enabled=warning;
            if(warning)
            {
                warningIcon.sprite=catalog.Get(PreparingKind).icon;
                Vector3 pos=transform.position+Vector3.up*2.1f;
                if(!InView(pos)&&gameCamera!=null)
                {var vp=gameCamera.WorldToViewportPoint(transform.position);vp.x=Mathf.Clamp(vp.x,.05f,.95f);vp.y=Mathf.Clamp(vp.y,.05f,.95f);pos=gameCamera.ViewportToWorldPoint(vp);}
                warningIcon.transform.position=pos;
            }
        }
        bool flying=HasProjectile&&InView(projectilePosition);
        if(rocket!=null)
        {
            rocket.enabled=flying;
            if(flying){rocket.transform.position=projectilePosition;rocket.transform.rotation=Quaternion.FromToRotation(Vector3.down,projectileVelocity.normalized);rocket.transform.localScale=rocketScale*(1+.18f*Mathf.Sin((1-flight/Mathf.Max(.001f,flightDuration))*Mathf.PI));}
        }
        if(rocketExhaust!=null)
        {
            rocketExhaust.enabled=flying;
            if(flying){rocketExhaust.transform.position=projectilePosition-projectileVelocity.normalized*.85f;rocketExhaust.transform.rotation=Quaternion.FromToRotation(Vector3.up,-projectileVelocity.normalized);}
        }
        bool turbo=TurboSeconds>0&&!controller.IsStopped&&InView(transform.position);
        if(turboExhaust!=null)
        {
            turboExhaust.enabled=turbo;
            if(turbo){turboExhaust.transform.position=transform.position+transform.up*1.6f;turboExhaust.transform.rotation=transform.rotation;}
        }
        if((flying||turbo)&&catalog.exhaustFrames!=null&&catalog.exhaustFrames.Length>0)
        {
            exhaustClock=Mathf.Repeat(exhaustClock+dt,60);
            var frame=catalog.exhaustFrames[Mathf.FloorToInt(exhaustClock*18)%catalog.exhaustFrames.Length];
            if(flying&&rocketExhaust!=null)rocketExhaust.sprite=frame;
            if(turbo&&turboExhaust!=null)turboExhaust.sprite=frame;
        }
        if(impactOutline!=null)
        {
            impactOutline.enabled=impactSeconds>0&&InView(impactPosition);
            if(impactOutline.enabled)
            {
                var tintAtImpact=impactColor;
                tintAtImpact.a*=impactSeconds/.25f;
                Rectangle(impactOutline,impactPosition,impactHalfSize,tintAtImpact);
            }
        }
    }
    void Square(LineRenderer line,Vector3 center,float radius,Color tint)
        =>Rectangle(line,center,Vector2.one*radius,tint);
    void Rectangle(LineRenderer line,Vector3 center,Vector2 halfSize,Color tint)
    {
        corners[0]=center+new Vector3(-halfSize.x,-halfSize.y);corners[1]=center+new Vector3(-halfSize.x,halfSize.y);
        corners[2]=center+new Vector3(halfSize.x,halfSize.y);corners[3]=center+new Vector3(halfSize.x,-halfSize.y);corners[4]=corners[0];
        line.startColor=line.endColor=tint;line.SetPositions(corners);
    }
    void HideVisuals()
    {
        if(rocket!=null)rocket.enabled=false;if(rocketExhaust!=null)rocketExhaust.enabled=false;
        if(warningIcon!=null)warningIcon.enabled=false;if(turboExhaust!=null)turboExhaust.enabled=false;
        if(targetReticle!=null)targetReticle.enabled=false;
        if(targetOutline!=null)targetOutline.enabled=false;if(targetCountdown!=null)targetCountdown.enabled=false;if(impactOutline!=null)impactOutline.enabled=false;
        for(int i=0;i<dangerLines.Length;i++)if(dangerLines[i]!=null)dangerLines[i].enabled=false;
    }
    void EndRun()
    {
        IsSpinning=IsQuickSpin=IsWinding=HasProjectile=false;quickThroughMilestone=0;SalvoRemaining=0;TurboSeconds=MarkSeconds=impactSeconds=mineSpeedBonus=0;
        HideVisuals();Changed?.Invoke();
    }
}
