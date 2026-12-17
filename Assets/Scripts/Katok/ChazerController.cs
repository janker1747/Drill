using System.Collections.Generic;
using UnityEngine;

/// <summary>Chases the player's current position through open cardinal cells.</summary>
[DefaultExecutionOrder(50)]
public sealed class ChazerController : MonoBehaviour
{
    private const int TrailCapacity = 2048;
    private const int BoostLeadCells = 50;
    private const int PathSearchLimit = 2048;
    private const int MaxStepsPerFrame = 50;
    private const int RetreatCells = 10;

    [Header("References")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private PlayerSystem playerSystem;
    [SerializeField] private RockGridSpawner rockSpawner;

    [Header("Chase")]
    [SerializeField, Range(1, 50)] private int drilledCellsToStart = 10;
    [SerializeField, Min(0.01f), Tooltip("Full cell cycle in seconds, including the dash and the pause.")]
    private float cellTravelTime = .34f;
    [SerializeField, Min(0.01f), Tooltip("Slower opening cell cycle in seconds, before reaching full-speed depth.")]
    private float openingCellTravelTime = .44f;
    [SerializeField, Min(0f), Tooltip("Run depth in meters at which the normal cell cycle is restored.")]
    private float fullSpeedDepth = 500f;
    [SerializeField, Min(0.001f), Tooltip("Duration of the fast dash. The rest of the cell cycle is a pause.")]
    private float cellDashTime = .075f;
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
    private static readonly Vector2Int[] Directions={Vector2Int.down,Vector2Int.left,Vector2Int.right,Vector2Int.up};
    private struct PathNode
    {
        public Vector2Int Cell, FirstStep;
        public int Steps, Distance;
    }
    private readonly List<PathNode> frontier=new(128);
    private readonly Dictionary<Vector2Int,int> pathCosts=new(256);
    private int head, count;
    private int recentHead, recentCount, retreatCount;
    private Vector3 entrance, stepStart, stepTarget;
    private Vector3 retreatOrigin, retreatAnchor, retreatDestination;
    private Quaternion initialRotation;
    private float stepElapsed;
    private float retreatElapsed;
    private float relocationGrace;
    private float pathRetrySeconds;
    private Vector2Int retryTarget;
    private bool hasTrail, moving, stepArrived, hasPreviousRelative;
    private bool retreatHasPartialCell;
    private int turretPushCells;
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
    public bool TutorialHeld {get;set;}
    internal bool TunnelPursuit => IsChasing && rockSpawner != null && rockSpawner.InTunnelChase;
    public int PendingStepCount => count;
    public int ReturnStepCount => IsRetreating?retreatCount:0;
    public bool IsRetreating { get; private set; }
    public float CooldownRemaining { get; private set; }
    public float CellTravelTime
    {
        get
        {
            // Keep the first token approachable. Ramp pressure gently instead of a speed jump at 500 m.
            float opening = Mathf.Max(cellTravelTime, openingCellTravelTime);
            if (playerSystem == null) return opening;
            if (playerSystem.MaximumDepth >= fullSpeedDepth) return cellTravelTime;
            float ramp = Mathf.InverseLerp(Mathf.Min(100f, fullSpeedDepth), fullSpeedDepth, playerSystem.MaximumDepth);
            return Mathf.Lerp(opening, cellTravelTime, ramp);
        }
    }
    public float StoppedSeconds { get; private set; }
    public bool IsStopped => StoppedSeconds > 0;
    public int RelocationCount {get;private set;}
    public Vector3 LastRelocationPosition {get;private set;}

    internal void PushAheadFromTurret()
    {
        if (isActiveAndEnabled && IsChasing) turretPushCells = Mathf.Min(TrailCapacity, turretPushCells + 2);
    }

    internal bool IsOccupyingOrHeadingTo(Vector2Int cell) => IsChasing &&
        (rockSpawner.CellAt(transform.position) == cell || (moving && rockSpawner.CellAt(stepTarget) == cell));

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
        if (count >= TrailCapacity)
        {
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
        }
        UpdateProtection();
    }
    public void StartFromBoost(Vector3 destination)
    {
        if(rockSpawner==null)return;
        Vector3 step=Vector3.up*rockSpawner.CellSize.y;
        Vector3 start=destination+step*BoostLeadCells;
        rockSpawner.OpenBoostCell(start);
        for(int i=0;i<BoostLeadCells;i++)
        {Vector3 from=start-step*i,to=from-step;rockSpawner.OpenBoostCell(to);RecordStep(from,to,true);}
        RelocateTo(start,destination);
    }

    private void RelocateTo(Vector3 point,Vector3 newest)
    {
        if(IsRetreating)CooldownRemaining=Mathf.Max(CooldownRemaining,attackCooldown);
        point.z=transform.position.z;transform.position=point;entrance=point;
        moving=stepArrived=IsRetreating=false;
        retreatCount=recentHead=recentCount=0;
        stepElapsed=retreatElapsed=0;stepStart=stepTarget=point;
        retreatHasPartialCell=hasPreviousRelative=false;
        relocationGrace=.15f;
        pathRetrySeconds=0;
        RememberPassedCell(point);FaceDirection(newest-point);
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
        if(TutorialHeld)return;
        if(Time.timeScale<=0)return;
        if (playerSystem != null && !playerSystem.IsPlaying && !IsRetreating) return;
        Advance(Time.deltaTime);
    }

    private void Advance(float deltaTime)
    {
        if (!IsChasing || playerMovement == null || playerSystem == null || deltaTime<=0) return;
        float remaining = Mathf.Max(0f, deltaTime);
        pathRetrySeconds=Mathf.Max(0,pathRetrySeconds-remaining);
        relocationGrace=Mathf.Max(0,relocationGrace-remaining);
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
        float speed = ChaseSpeedMultiplier;
        if (rockSpawner.InTunnelChase)
        {
            float targetRate = playerMovement.PredictionStepRate * 1.15f;
            speed = Mathf.Max(speed * 1.35f, targetRate * CellTravelTime);
        }
        remaining *= speed;
        int completed = 0;
        do
        {
            bool pushed = turretPushCells > 0;
            if (pushed && stepArrived) moving = false;
            if (!moving && !BeginNextCell())
            {
                if (pushed)
                {
                    turretPushCells = 0;
                    UpdateProtection();
                }
                return;
            }
            float duration = Mathf.Max(0.01f, CellTravelTime);
            float dashDuration = Mathf.Clamp(cellDashTime, 0.001f, duration * 0.9f);
            if (pushed) duration = dashDuration;
            float used = Mathf.Min(remaining, Mathf.Max(0f, duration - stepElapsed));
            stepElapsed += used;
            remaining -= used;
            float progress = Mathf.Clamp01(stepElapsed / dashDuration);
            float eased = progress * progress * (3f - 2f * progress);
            transform.position = Vector3.LerpUnclamped(stepStart, stepTarget, eased);
            if (progress >= 1f && !stepArrived)
            {
                stepArrived = true;
                if (pushed) turretPushCells--;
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
        var current=rockSpawner.CellAt(transform.position);
        var target=rockSpawner.CellAt(playerMovement.ProgressPosition);
        if(pathRetrySeconds>0&&target==retryTarget)return false;
        if(!TryFindNextCell(current,target,out var nextCell))
        {
            retryTarget=target;
            pathRetrySeconds=.1f;
            return false;
        }
        pathRetrySeconds=0;
        Vector3 next=rockSpawner.WorldAt(nextCell);
        next.z = transform.position.z;
        stepStart = transform.position;
        stepTarget = next;
        stepElapsed = 0f;
        stepArrived = false;
        moving = true;
        FaceDirection(stepTarget - stepStart);
        UpdateProtection();
        return true;
    }
    private bool TryFindNextCell(Vector2Int start,Vector2Int target,out Vector2Int next)
    {
        next=start;
        if(start==target)return false;
        frontier.Clear();
        pathCosts.Clear();
        int bestDistance=CellDistance(start,target);
        pathCosts.Add(start,0);
        PushNode(new PathNode{Cell=start,FirstStep=start,Distance=bestDistance});
        for(int visited=0;visited<PathSearchLimit&&frontier.Count>0;visited++)
        {
            var current=PopNode();
            if(pathCosts[current.Cell]!=current.Steps)continue;
            if(current.Distance<bestDistance)
            {
                next=current.FirstStep;
                bestDistance=current.Distance;
                if(bestDistance==0)return true;
            }
            foreach(var direction in Directions)
            {
                var cell=current.Cell+direction;
                int cost=current.Steps+1;
                if(pathCosts.TryGetValue(cell,out int previous)&&previous<=cost||!rockSpawner.IsPursuitCellOpen(cell))continue;
                pathCosts[cell]=cost;
                PushNode(new PathNode{Cell=cell,FirstStep=current.Steps==0?cell:current.FirstStep,
                    Steps=cost,Distance=CellDistance(cell,target)});
            }
        }
        // A disconnected tunnel can still have a closer reachable cell.
        return next!=start;
    }
    private static int CellDistance(Vector2Int a,Vector2Int b)=>Mathf.Abs(a.x-b.x)+Mathf.Abs(a.y-b.y);
    private static bool Before(PathNode a,PathNode b)
    {
        int left=a.Steps+a.Distance,right=b.Steps+b.Distance;
        return left<right||left==right&&a.Distance<b.Distance;
    }
    private void PushNode(PathNode node)
    {
        int index=frontier.Count;
        frontier.Add(node);
        while(index>0)
        {
            int parent=(index-1)/2;
            if(!Before(node,frontier[parent]))break;
            frontier[index]=frontier[parent];
            index=parent;
        }
        frontier[index]=node;
    }
    private PathNode PopNode()
    {
        var result=frontier[0];
        int last=frontier.Count-1;
        var tail=frontier[last];
        frontier.RemoveAt(last);
        if(last==0)return result;
        int index=0;
        while(index*2+1<last)
        {
            int child=index*2+1;
            if(child+1<last&&Before(frontier[child+1],frontier[child]))child++;
            if(!Before(frontier[child],tail))break;
            frontier[index]=frontier[child];
            index=child;
        }
        frontier[index]=tail;
        return result;
    }

    private static bool SameCell(Vector3 a, Vector3 b)
        => ((Vector2)(a - b)).sqrMagnitude < 0.0001f;

    private void UpdateProtection()
    {
        if (!hasTrail || rockSpawner == null) return;
        Vector3 from = IsChasing ? (moving ? stepStart : transform.position) : entrance;
        Vector3 to = moving ? stepTarget : from;
        rockSpawner.ProtectChazerTrailEndpoints(from, to);
        rockSpawner.ProtectChazerBacktrack(recentTrail, recentHead, recentCount,
            returnTrail,0,IsRetreating?retreatCount:0);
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
        turretPushCells = 0;
        retreatOrigin = transform.position;
        retreatAnchor = moving && !stepArrived ? stepStart : transform.position;
        moving = false;
        retreatCount = Mathf.Min(RetreatCells, Mathf.Max(0, recentCount - 1));
        for (int i = 0; i < retreatCount; i++)
        {
            returnTrail[retreatCount - 1 - i] = recentTrail[(recentHead + recentCount - 1) % recentTrail.Length];
            recentCount--;
        }
        retreatDestination = recentCount > 0 ? recentTrail[(recentHead + recentCount - 1) % recentTrail.Length] : retreatAnchor;
        retreatHasPartialCell = !SameCell(retreatOrigin, retreatAnchor);
        retreatElapsed = 0f;
        IsRetreating = retreatCount > 0 || retreatHasPartialCell;
        CooldownRemaining = IsRetreating ? 0f : Mathf.Max(0f, attackCooldown);
        hasPreviousRelative = false;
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
        openingCellTravelTime = Mathf.Max(cellTravelTime, openingCellTravelTime);
        fullSpeedDepth = Mathf.Max(0f, fullSpeedDepth);
        cellDashTime = Mathf.Clamp(cellDashTime, 0.001f, cellTravelTime * 0.9f);
        catchDistance = Mathf.Max(0.01f, catchDistance);
        attackCooldown = Mathf.Max(0f, attackCooldown);
        retreatDuration = Mathf.Max(0.01f, retreatDuration);
    }
}
