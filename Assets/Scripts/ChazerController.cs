using UnityEngine;

/// <summary>Consumes the player's opened-cell trail without limiting player input.</summary>
[DefaultExecutionOrder(50)]
public sealed class ChazerController : MonoBehaviour
{
    private const int TrailCapacity = 50;
    private const int MaxStepsPerFrame = 50;
    private const int RetreatCells = 10;

    [Header("References")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private PlayerSystem playerSystem;
    [SerializeField] private RockGridSpawner rockSpawner;

    [Header("Chase")]
    [SerializeField, Range(1, 50)] private int drilledCellsToStart = 10;
    [SerializeField, Min(0.01f), Tooltip("Full cell cycle in seconds, including the dash and the pause.")]
    private float cellTravelTime = .7f;
    [SerializeField, Min(0.001f), Tooltip("Duration of the fast dash. The rest of the cell cycle is a pause.")]
    private float cellDashTime = 0.15f;
    [SerializeField, Min(0.01f), Tooltip("World-space distance that counts as catching the player.")]
    private float catchDistance = 0.65f;

    [Header("On Hit")]
    [SerializeField, Min(0f), Tooltip("Seconds to wait after retreating, without moving or attacking.")]
    private float attackCooldown = 3f;
    [SerializeField, Min(0.01f), Tooltip("Duration of the backward jump along up to 10 previously traversed cells.")]
    private float retreatDuration = 0.35f;
    [SerializeField] private bool logDamage = true;

    private readonly Vector3[] route = new Vector3[TrailCapacity];
    private readonly Vector3[] recentTrail = new Vector3[RetreatCells + 1];
    private readonly Vector3[] returnTrail = new Vector3[RetreatCells];
    private int head, count;
    private int recentHead, recentCount, returnIndex, returnCount, retreatCount;
    private Vector3 entrance, stepStart, stepTarget;
    private Vector3 retreatOrigin, retreatAnchor, retreatDestination;
    private Quaternion initialRotation;
    private float stepElapsed;
    private float retreatElapsed;
    private float relocationGrace,relocationGraceCooldown;
    private bool hasTrail, moving, enteringTrail, stepIsReturn, stepArrived, hasPreviousRelative;
    private bool retreatHasPartialCell;
    private Vector2 previousRelative;
    private Renderer[] visualRenderers;
    private bool[] originalRendererStates;
    private PlayerRockEffects playerRockEffects;
    private KatokRunBonuses bonuses;
    public KatokRunBonuses RunBonuses=>bonuses;
    public event System.Action Stopped;
    public float ChaseSpeedMultiplier=>bonuses!=null&&bonuses.isActiveAndEnabled?bonuses.SpeedMultiplier:1;

    public int DrilledCellCount { get; private set; }
    public bool IsChasing { get; private set; }
    public int PendingStepCount => count + (moving && !enteringTrail && !stepIsReturn && !stepArrived ? 1 : 0);
    public int ReturnStepCount => returnCount - returnIndex + (moving && stepIsReturn && !stepArrived ? 1 : 0);
    public bool IsRetreating { get; private set; }
    public float CooldownRemaining { get; private set; }
    public float CellTravelTime => cellTravelTime;
    public float StoppedSeconds { get; private set; }
    public bool IsStopped => StoppedSeconds > 0;
    public int RelocationCount {get;private set;}
    public Vector3 LastRelocationPosition {get;private set;}
    private int FutureStepCount=>PendingStepCount+ReturnStepCount;

    public bool StopFor(float seconds)
    {
        if(!isActiveAndEnabled||!IsChasing||seconds<=0||float.IsNaN(seconds)||float.IsInfinity(seconds))return false;
        StoppedSeconds=Mathf.Max(StoppedSeconds,seconds);
        hasPreviousRelative=false;
        Stopped?.Invoke();
        return true;
    }

    private void Awake()
    {
        if (playerMovement == null) playerMovement = FindFirstObjectByType<PlayerMovement>();
        if (playerMovement != null && playerSystem == null)
            playerSystem = playerMovement.GetComponent<PlayerSystem>();
        if (rockSpawner == null) rockSpawner = FindFirstObjectByType<RockGridSpawner>();
        if(playerSystem!=null)playerRockEffects=playerSystem.GetComponent<PlayerRockEffects>();
        bonuses=GetComponent<KatokRunBonuses>();
        visualRenderers = GetComponentsInChildren<Renderer>(true);
        originalRendererStates = new bool[visualRenderers.Length];
        for (int i = 0; i < visualRenderers.Length; i++) originalRendererStates[i] = visualRenderers[i].enabled;
        SetVisible(false);
    }

    private void OnEnable()
    {
        SetVisible(IsChasing);
        if (playerMovement == null) return;
        playerMovement.StepCompleted += RecordStep;
        playerMovement.TrailFollower = this;
        hasPreviousRelative = false;
        if(rockSpawner!=null)
        {
            rockSpawner.ClearChazerTrailProtection();
            for(int i=0;i<count;i++)rockSpawner.RetainChazerWaypoint(route[(head+i)%route.Length]);
        }
        UpdateProtection();
    }

    private void Start()
    {
        if (playerMovement == null || playerSystem == null || rockSpawner == null)
        {
            Debug.LogError("Chazer requires Player Movement, Player System and Rock Grid Spawner.", this);
            enabled = false;
            return;
        }
        // Preserve the scene's spawn area, aligning it to the player's grid.
        transform.position = rockSpawner.SnapToCell(transform.position);
        initialRotation = transform.rotation;
        RememberPassedCell(transform.position);
    }

    private void OnDisable()
    {
        if (playerMovement != null)
        {
            playerMovement.StepCompleted -= RecordStep;
            if (playerMovement.TrailFollower == this) playerMovement.TrailFollower = null;
        }
        if (rockSpawner != null) rockSpawner.ClearChazerTrailProtection();
    }

    private void RecordStep(Vector3 from, Vector3 to, bool drilled)
    {
        if (!hasTrail)
        {
            if (!drilled) return;
            hasTrail = true;
            entrance = from;
        }
        if(IsChasing)KeepLastTrailSteps(1,to);
        else if (count >= TrailCapacity)
        {
            entrance = route[head];
            rockSpawner?.ReleaseChazerWaypoint(route[head]);
            head = (head + 1) % route.Length;
            count--;
        }
        route[(head + count) % route.Length] = to;
        count++;
        rockSpawner?.RetainChazerWaypoint(to);
        if (drilled && DrilledCellCount < drilledCellsToStart) DrilledCellCount++;
        if (!IsChasing && DrilledCellCount >= drilledCellsToStart)
        {
            IsChasing = true;
            SetVisible(true);
            if(count==TrailCapacity&&!SameCell(transform.position,entrance))RelocateTo(entrance,to);
        }
        UpdateProtection();
    }
    public void StartFromBoost(Vector3 destination)
    {
        if(rockSpawner==null)return;
        Vector3 step=Vector3.up*rockSpawner.CellSize.y;
        Vector3 start=destination+step*TrailCapacity;
        rockSpawner.OpenBoostCell(start);
        for(int i=0;i<TrailCapacity;i++)
        {Vector3 from=start-step*i,to=from-step;rockSpawner.OpenBoostCell(to);RecordStep(from,to,true);}
        RelocateTo(start,destination);
    }

    private void PrependWaypoint(Vector3 point)
    {
        head=(head+TrailCapacity-1)%TrailCapacity;route[head]=point;count++;
        rockSpawner?.RetainChazerWaypoint(point);
    }
    private bool KeepLastTrailSteps(int incoming,Vector3 newest)
    {
        int excess=FutureStepCount+incoming-TrailCapacity;if(excess<=0)return false;
        Vector3 destination=transform.position;
        bool unfinished=moving&&!enteringTrail&&!stepArrived;
        // The chronological future is: unfinished cell, retreat replay, route.
        // Consume only its oldest excess, then put the retained prefix into the
        // same fixed ring. No temporary arrays and no dropped recent turns.
        if(unfinished&&excess>0){destination=stepTarget;unfinished=false;excess--;}
        while(excess>0&&returnIndex<returnCount){destination=returnTrail[returnIndex++];excess--;}
        while(excess>0&&count>0)
        {
            destination=route[head];rockSpawner?.ReleaseChazerWaypoint(destination);
            head=(head+1)%TrailCapacity;count--;excess--;
        }
        for(int i=returnCount-1;i>=returnIndex;i--)PrependWaypoint(returnTrail[i]);
        if(unfinished)PrependWaypoint(stepTarget);
        RelocateTo(destination,newest);return true;
    }
    private void RelocateTo(Vector3 point,Vector3 newest)
    {
        if(IsRetreating)CooldownRemaining=Mathf.Max(CooldownRemaining,attackCooldown);
        point.z=transform.position.z;transform.position=point;entrance=point;
        moving=enteringTrail=stepIsReturn=stepArrived=IsRetreating=false;
        returnIndex=returnCount=retreatCount=recentHead=recentCount=0;
        stepElapsed=retreatElapsed=0;stepStart=stepTarget=point;
        retreatHasPartialCell=hasPreviousRelative=false;
        // Frequent rebases on a looping route must not renew contact protection forever.
        if(relocationGraceCooldown<=0){relocationGrace=.15f;relocationGraceCooldown=1;}
        RememberPassedCell(point);FaceDirection((count>0?route[head]:newest)-point);
        LastRelocationPosition=point;RelocationCount++;
        bonuses?.OnTrailRelocated();
    }

    private void SetVisible(bool visible)
    {
        if (visualRenderers == null) return;
        for (int i = 0; i < visualRenderers.Length; i++)
            if (visualRenderers[i] != null) visualRenderers[i].enabled = visible && originalRendererStates[i];
    }

    private void LateUpdate()
    {
        if(Time.timeScale<=0)return;
        if (playerSystem != null && !playerSystem.IsPlaying && !IsRetreating) return;
        Advance(Time.deltaTime);
    }

    private void Advance(float deltaTime)
    {
        if (!IsChasing || playerMovement == null || playerSystem == null || deltaTime<=0) return;
        float remaining = Mathf.Max(0f, deltaTime);
        relocationGrace=Mathf.Max(0,relocationGrace-remaining);
        relocationGraceCooldown=Mathf.Max(0,relocationGraceCooldown-remaining);
        if(!IsStopped)playerRockEffects?.TryTriggerPuddle(this,transform.position);
        if(IsStopped)
        {
            float frozen=Mathf.Min(remaining,StoppedSeconds);
            StoppedSeconds-=frozen;remaining-=frozen;
            hasPreviousRelative=false;
            if(remaining<=0)return;
        }
        // The retreat is completed even if this hit killed the player.
        if (IsRetreating)
        {
            float duration = Mathf.Max(0.01f, retreatDuration);
            float used = Mathf.Min(remaining, Mathf.Max(0f, duration - retreatElapsed));
            float targetElapsed=retreatElapsed+used;
            if(playerRockEffects!=null&&playerRockEffects.HasArmedPuddles)
            {
                int segments=retreatCount+(retreatHasPartialCell?1:0);
                int first=Mathf.FloorToInt(retreatElapsed/duration*segments)+1;
                int last=Mathf.Min(segments,Mathf.FloorToInt(targetElapsed/duration*segments));
                for(int boundary=first;boundary<=last;boundary++)
                {
                    UpdateRetreatPose(boundary/(float)segments);
                    if(playerRockEffects.TryTriggerPuddle(this,transform.position))
                    {retreatElapsed=boundary/(float)segments*duration;return;}
                }
            }
            retreatElapsed = targetElapsed;
            remaining -= used;
            UpdateRetreatPose(Mathf.Clamp01(retreatElapsed / duration));
            if (retreatElapsed < duration) return;
            transform.position = retreatDestination;
            IsRetreating = false;
            CooldownRemaining = Mathf.Max(0f, attackCooldown);
            hasPreviousRelative = false;
            UpdateProtection();
        }
        if (CooldownRemaining > 0f)
        {
            float used = Mathf.Min(remaining, CooldownRemaining);
            CooldownRemaining -= used;
            remaining -= used;
            if (CooldownRemaining > 0f) return;
            hasPreviousRelative = false;
        }
        if (playerSystem.CurrentHealth <= 0) return;
        if (CheckCatch()) return;
        // Speed bonuses affect only forward pursuit, never retreat/cooldown/stop timers.
        remaining*=ChaseSpeedMultiplier;
        int completed = 0;
        do
        {
            if (!moving && !BeginNextCell()) return;
            float duration = Mathf.Max(0.01f, cellTravelTime);
            float used = Mathf.Min(remaining, Mathf.Max(0f, duration - stepElapsed));
            stepElapsed += used;
            remaining -= used;
            float dashDuration = Mathf.Clamp(cellDashTime, 0.001f, duration * 0.9f);
            float progress = Mathf.Clamp01(stepElapsed / dashDuration);
            float eased = progress * progress * (3f - 2f * progress);
            transform.position = Vector3.LerpUnclamped(stepStart, stepTarget, eased);
            if (progress >= 1f && !stepArrived)
            {
                stepArrived = true;
                RememberPassedCell(stepTarget);
                UpdateProtection();
                if(playerRockEffects!=null&&playerRockEffects.TryTriggerPuddle(this,stepTarget))return;
            }
            if (CheckCatch() || stepElapsed < duration) return;
            moving = false;
            UpdateProtection();
            completed++;
        }
        // Carry leftover frame time into the next cell; bound work during a long stall.
        while (remaining > 0f && completed < MaxStepsPerFrame);
    }

    private bool BeginNextCell()
    {
        Vector3 next;
        stepIsReturn = returnIndex < returnCount;
        enteringTrail = !stepIsReturn && !SameCell(transform.position, entrance);
        if (stepIsReturn) next = returnTrail[returnIndex];
        else if (enteringTrail)
        {
            // Approach the tunnel from the scene's spawn through open cells only.
            // No diagonal shortcuts, teleporting, or digging through walls.
            next = transform.position;
            Vector2 size = playerMovement.CellSize;
            Vector3 difference = entrance - next;
            if (Mathf.Abs(difference.x) > size.x * 0.5f) next.x += Mathf.Sign(difference.x) * size.x;
            else next.y += Mathf.Sign(difference.y) * size.y;
        }
        else
        {
            if (count == 0) return false;
            next = route[head];
        }
        next.z = transform.position.z;
        if (!rockSpawner.IsCellOpen(next)) return false;
        if (stepIsReturn) returnIndex++;
        else if (!enteringTrail)
        {
            rockSpawner.ReleaseChazerWaypoint(route[head]);
            head = (head + 1) % route.Length;
            count--;
            entrance = next;
        }
        stepStart = transform.position;
        stepTarget = next;
        stepElapsed = 0f;
        stepArrived = false;
        moving = true;
        FaceDirection(stepTarget - stepStart);
        UpdateProtection();
        return true;
    }

    private static bool SameCell(Vector3 a, Vector3 b)
        => ((Vector2)(a - b)).sqrMagnitude < 0.0001f;

    private void UpdateProtection()
    {
        if (!hasTrail || rockSpawner == null) return;
        Vector3 from = IsChasing ? (moving ? stepStart : transform.position) : entrance;
        Vector3 to = moving ? stepTarget : entrance;
        rockSpawner.ProtectChazerTrailEndpoints(from, to);
        rockSpawner.ProtectChazerBacktrack(recentTrail, recentHead, recentCount,
            returnTrail, returnIndex, returnCount - returnIndex);
    }

    private void FaceDirection(Vector3 direction)
    {
        if (((Vector2)direction).sqrMagnitude < 0.0001f) return;
        float angle = Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg;
        transform.rotation = initialRotation * Quaternion.Euler(0f, 0f, angle);
    }

    private void RememberPassedCell(Vector3 position)
    {
        if (recentCount > 0 && SameCell(recentTrail[(recentHead + recentCount - 1) % recentTrail.Length], position)) return;
        if (recentCount == recentTrail.Length)
        {
            recentHead = (recentHead + 1) % recentTrail.Length;
            recentCount--;
        }
        recentTrail[(recentHead + recentCount) % recentTrail.Length] = position;
        recentCount++;
    }

    private void BeginRetreat()
    {
        if(KeepLastTrailSteps(0,entrance)){CooldownRemaining=Mathf.Max(CooldownRemaining,attackCooldown);UpdateProtection();return;}
        retreatOrigin = transform.position;
        retreatAnchor = moving && !stepArrived ? stepStart : transform.position;
        if (moving && !stepArrived)
        {
            // Put an unfinished forward step back, so it is not lost after the jump.
            if (stepIsReturn) returnIndex--;
            else if (!enteringTrail)
            {
                PrependWaypoint(stepTarget);
                entrance = stepStart;
            }
        }
        moving = false;
        int outstanding = returnCount - returnIndex;
        retreatCount = Mathf.Min(RetreatCells - outstanding, Mathf.Max(0, recentCount - 1));
        // Keep the remaining forward replay when interrupted by another attack.
        System.Array.Copy(returnTrail, returnIndex, returnTrail, retreatCount, outstanding);
        for (int i = 0; i < retreatCount; i++)
        {
            returnTrail[retreatCount - 1 - i] = recentTrail[(recentHead + recentCount - 1) % recentTrail.Length];
            recentCount--;
        }
        returnIndex = 0;
        returnCount = retreatCount + outstanding;
        retreatDestination = recentCount > 0 ? recentTrail[(recentHead + recentCount - 1) % recentTrail.Length] : retreatAnchor;
        retreatHasPartialCell = !SameCell(retreatOrigin, retreatAnchor);
        retreatElapsed = 0f;
        IsRetreating = retreatCount > 0 || retreatHasPartialCell;
        CooldownRemaining = IsRetreating ? 0f : Mathf.Max(0f, attackCooldown);
        hasPreviousRelative = false;
        if(KeepLastTrailSteps(0,entrance)){UpdateProtection();return;}
        if (IsRetreating) UpdateRetreatPose(0f);
        UpdateProtection();
    }

    private void UpdateRetreatPose(float progress)
    {
        int segmentCount = retreatCount + (retreatHasPartialCell ? 1 : 0);
        float distance = progress * segmentCount;
        int segment = Mathf.Min(segmentCount - 1, Mathf.FloorToInt(distance));
        float fraction = progress >= 1f ? 1f : distance - segment;
        Vector3 from, to;
        if (retreatHasPartialCell && segment == 0)
        {
            from = retreatOrigin;
            to = retreatAnchor;
        }
        else
        {
            int cell = segment - (retreatHasPartialCell ? 1 : 0);
            from = cell == 0 ? retreatAnchor : returnTrail[retreatCount - 1 - cell];
            to = cell == retreatCount - 1 ? retreatDestination : returnTrail[retreatCount - 2 - cell];
        }
        FaceDirection(to - from);
        transform.position = Vector3.LerpUnclamped(from, to, fraction);
    }

    private bool CheckCatch()
    {
        if(relocationGrace>0){hasPreviousRelative=false;return false;}
        Vector2 relative = playerMovement.transform.position - transform.position;
        float radiusSquared = catchDistance * catchDistance;
        bool touching = relative.sqrMagnitude <= radiusSquared;
        bool crossed = false;
        if (hasPreviousRelative)
        {
            Vector2 displacement = relative - previousRelative;
            float lengthSquared = displacement.sqrMagnitude;
            float fraction = lengthSquared > 0f
                ? Mathf.Clamp01(-Vector2.Dot(previousRelative, displacement) / lengthSquared) : 0f;
            crossed = (previousRelative + displacement * fraction).sqrMagnitude <= radiusSquared;
        }
        if (touching || crossed)
        {
            playerSystem.TakeDamage(1);
            if (logDamage) Debug.Log("Chazer нанёс урон игроку (1 HP).", this);
            BeginRetreat();
            return true;
        }
        previousRelative = relative;
        hasPreviousRelative = true;
        return false;
    }

    private void OnValidate()
    {
        drilledCellsToStart = Mathf.Clamp(drilledCellsToStart, 1, 50);
        cellTravelTime = Mathf.Max(0.01f, cellTravelTime);
        cellDashTime = Mathf.Clamp(cellDashTime, 0.001f, cellTravelTime * 0.9f);
        catchDistance = Mathf.Max(0.01f, catchDistance);
        attackCooldown = Mathf.Max(0f, attackCooldown);
        retreatDuration = Mathf.Max(0.01f, retreatDuration);
    }
}
