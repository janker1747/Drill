using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Streams a bounded grid using per-type pools and a fixed excavation history.</summary>
[DefaultExecutionOrder(100)]
public sealed class RockGridSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField, Tooltip("Used when Rock Types is empty, for existing scenes.")]
    private GameObject rockPrefab;
    [SerializeField] private Transform player;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private RockTypeDefinition[] rockTypes = Array.Empty<RockTypeDefinition>();

    [SerializeField] private RockCatalog catalog;
    [SerializeField] private RockEconomy economy;

    [Header("Grid")]
    [SerializeField] private Vector2 cellSize = new(3f, 3f);
    [SerializeField, Min(1)] private int horizontalRadius = 20;
    [SerializeField, Min(1)] private int rowsAhead = 30;
    [SerializeField, Min(0)] private int rowsBehind = 5;
    [SerializeField] private float rockZ = 0.1f;
    [SerializeField] private int worldSeed = 12345;
    [SerializeField, Min(0), Tooltip("Free surface rows between the hub dock and the underground spawn grid.")]
    private int hubExitCells;
    public int HubExitCells => hubExitCells;

    [Header("Appearance")]
    [SerializeField, Tooltip("Choose a spawn angle from Rock Rotation Angles. Stable per cell and World Seed.")]
    private bool randomizeRockRotation = true;
    [SerializeField, Tooltip("Allowed Z rotation angles in degrees, added to the prefab rotation. Empty keeps the prefab rotation. Quarter turns preserve square grid seams.")]
    private float[] rockRotationAngles = { 0f, 90f, 180f, 270f };

    [Header("WebGL Streaming")]
    [SerializeField, Tooltip("Load the camera viewport plus buffer, including when the camera lags behind the player. Grid radii are the fallback when camera bounds are unavailable.")]
    private bool useCameraBounds = true;
    [SerializeField, Min(0)] private int cameraBufferCells = 2; 
    [SerializeField, Min(1), Tooltip("Global limit for all active and pooled rock objects combined. Also limits the loaded grid window.")]
    private int maxRockObjects = 768;
    [SerializeField, Min(1), Tooltip("Maximum prefab creations in a single frame, including warmup.")]
    private int maxCreationsPerFrame = 4;
    [SerializeField, Min(1)] private int maxActivationsPerFrame = 32;
    [SerializeField, Min(0), Tooltip("Optional reserve per type, filled gradually after visible cells are loaded.")]
    private int warmPoolPerType = 8;

    [Header("Excavation History")]
    [SerializeField, Range(1, 50), Tooltip("Keep at most 50 recent dug cells. Forgotten cells regenerate after unloading and revisiting.")]
    private int rememberedDugCells = 50;

    private enum CellStatus : byte { Pending, Empty, Rock }

    private struct CellState
    {
        public CellStatus Status;
        public int PoolIndex;
        public PooledRock Rock;
        public int Health;
    }

    private sealed class PooledRock
    {
        public GameObject Object;
        public Transform Transform;
        public SpriteRenderer SpriteRenderer;
        public PilotPanelMarker PanelMarker;
        public IRockPoolLifecycle[] Lifecycle;
        public RockDamageVisual DamageVisual;
        public RockSpriteRandomizer Randomizer;
    }

    private sealed class RockPool
    {
        public int TypeId;
        public RockTypeDefinition Definition;
        public bool EnabledForRun = true;
        public RockSpriteRandomizer Randomizer;
        public GameObject Prefab;
        public Vector3 Scale;
        public Quaternion Rotation;
        public float Weight;
        public int MinimumDepth;
        public int MaximumDepth;
        public int BaseExperience;
        public Sprite ExperienceSprite;
        public Stack<PooledRock> Available;
        public int MaxHealth;
        public bool CountsHits;
        public bool IsDashPanel;
        public Vector2Int DashDirection;
        public RockBreakStyle BreakStyle;
        public SpriteRenderer Appearance;
    }

    private Dictionary<Vector2Int, CellState> cells;
    private List<Vector2Int> unloadBuffer;
    private Queue<Vector2Int> pending;
    private RecentDugCells history;
    // Small endpoint/retreat set; the pending route has incremental references.
    private const int ChazerProtectionLimit = 74;
    private readonly HashSet<Vector2Int> protectedDugCells = new(ChazerProtectionLimit);
    // Reference counts preserve repeated visits to the same cell. Only the
    // unconsumed chase lead grows; pooled rock objects remain viewport-bounded.
    private readonly Dictionary<Vector2Int,int> queuedChazerCells = new(128);
    private RockPool[] pools;
    private Transform inactiveRoot;
    private Vector3 gridOrigin;
    private RectInt window;
    private Vector2Int lastPlayerCell = new(int.MinValue, int.MinValue);
    private bool initialized;
    private int creationsThisFrame;
    private RockDestructionEffects destructionEffects;
    private PlayerRockEffects playerEffects;
    private RunItemController runItems;
    private PilotDefinition.PanelKind selectedPanelKind;
    private readonly Dictionary<Vector2Int,RockTarget> rockLives=new(1024);
    private readonly Queue<RockTarget> lifeOrder=new(1024);
    private uint nextLife;
    private int furthestChosenDepth;
    private readonly int[] weightBandDepth=new int[8];
    private readonly float[] weightBandMultiplier=new float[8];
    private int weightBandCount;
    private float lastWeightMultiplier=1;
    // Keep recent damage across streaming without an ever-growing world dictionary.
    private const int DamageMemoryCapacity = 50;
    private readonly Dictionary<Vector2Int, int> damagedCells = new(DamageMemoryCapacity);
    private readonly List<Vector2Int> damageOrder = new(DamageMemoryCapacity);

    public int LoadedCellCount => cells?.Count ?? 0;
    public int ActiveRockCount { get; private set; }
    public int TotalRockCount { get; private set; }
    public int CachedRockCount => TotalRockCount - ActiveRockCount;
    public int CreatedRockCount { get; private set; }
    public int DestroyedRockCount { get; private set; }
    public int RememberedDugCellCount => history?.Count ?? 0;
    public int PendingCellCount { get; private set; }
    public int RockObjectLimit => maxRockObjects;
    public int ProtectedDugCellCount
    {
        get
        {
            int total=queuedChazerCells.Count;
            foreach(var cell in protectedDugCells)if(!queuedChazerCells.ContainsKey(cell))total++;
            return total;
        }
    }
    public int QueuedChazerCellCount=>queuedChazerCells.Count;
    public Vector2 CellSize=>cellSize;

    public event Action<RockDestroyedInfo> RockDestroyed;
    public event Action<Vector3> BoostRockBroken;

    private void Awake()
    {
        destructionEffects = GetComponent<RockDestructionEffects>();
        if (destructionEffects == null) destructionEffects = gameObject.AddComponent<RockDestructionEffects>();
        if (player == null)
        {
            GameObject playerObject = GameObject.Find("Player");
            if (playerObject != null) player = playerObject.transform;
        }
        if (worldCamera == null) worldCamera = Camera.main;
        if (economy == null) economy = FindFirstObjectByType<RockEconomy>();
        if (player != null) gridOrigin = player.position + Vector3.down * (Mathf.Abs(cellSize.y) * hubExitCells);
        if(player!=null)playerEffects=player.GetComponent<PlayerRockEffects>();
        if(player!=null)runItems=player.GetComponent<RunItemController>();

        maxRockObjects = Mathf.Max(1, maxRockObjects);
        cells = new Dictionary<Vector2Int, CellState>(maxRockObjects);
        unloadBuffer = new List<Vector2Int>(maxRockObjects);
        pending = new Queue<Vector2Int>(maxRockObjects);
        history = new RecentDugCells(Mathf.Clamp(rememberedDugCells, 1, 50));
    }

    private void Start()
    {
        if (player == null || !BuildPools())
        {
            Debug.LogError("RockGridSpawner requires Player and at least one valid rock prefab/type.", this);
            enabled = false;
            return;
        }
        var poolRoot = new GameObject("Rock Pool");
        poolRoot.transform.SetParent(transform, false);
        poolRoot.SetActive(false);
        inactiveRoot = poolRoot.transform;
        initialized = true;
        RefreshAroundPlayer(WorldToCell(player.position));
    }

    private bool BuildPools()
    {
        selectedPanelKind = runItems != null && runItems.Pilot != null ? runItems.Pilot.Panel : PilotDefinition.PanelKind.Dash;
        var valid = new List<RockPool>();
        var ids = new HashSet<int>();
        int catalogCount = catalog != null ? catalog.Count : (rockTypes?.Length ?? 0);
        for (int typeIndex = 0; typeIndex < catalogCount; typeIndex++)
        {
            RockTypeDefinition type = catalog != null ? catalog.Get(typeIndex) : rockTypes[typeIndex];
            if (type == null || type.Prefab == null || type.SpawnWeight <= 0f) continue;
            if (!ids.Add(type.TypeId))
            {
                Debug.LogError("Rock types must have unique Type IDs.", this);
                return false;
            }
            RockPool pool = CreatePool(type.TypeId, type.Prefab, type.SpawnWeight,
                Mathf.Max(1, type.MinimumDepth), Mathf.Max(0, type.MaximumDepth));
            pool.Definition = type;
            if(type.UseDefinitionExperience)pool.BaseExperience=type.BaseExperience;
            pool.EnabledForRun = IsSelected(type);
            pool.MaxHealth = type.MaxHealth;
            pool.CountsHits = type.HitsToBreak > 0;
            pool.IsDashPanel = type.Kind == RockTypeDefinition.BlockKind.DashPanel;
            pool.DashDirection = type.DashDirection;
            pool.BreakStyle = new RockBreakStyle(type.DestructionFragments);
            valid.Add(pool);
        }
        if (catalogCount == 0 && rockPrefab != null)
            valid.Add(CreatePool(1, rockPrefab, 1f, 1, 0));
        pools = valid.ToArray();
        // Stable IDs make selection independent of the catalog's Inspector order.
        Array.Sort(pools, (left, right) => left.TypeId.CompareTo(right.TypeId));
        return pools.Length > 0;
    }

    private RockPool CreatePool(int id, GameObject prefab, float weight, int minDepth, int maxDepth)
    {
        ExperienceRock experienceRock = prefab.GetComponentInChildren<ExperienceRock>(true);
        SpriteRenderer spriteRenderer = prefab.GetComponentInChildren<SpriteRenderer>(true);
        return new RockPool
        {
            TypeId = id, Prefab = prefab, Weight = weight,
            MinimumDepth = minDepth, MaximumDepth = maxDepth,
            Scale = prefab.transform.localScale, Rotation = prefab.transform.localRotation,
            BaseExperience = experienceRock != null ? experienceRock.BaseExperience : 0,
            ExperienceSprite = spriteRenderer != null ? spriteRenderer.sprite : null,
            Available = new Stack<PooledRock>(maxRockObjects), MaxHealth = 1,
            Randomizer = prefab.GetComponentInChildren<RockSpriteRandomizer>(true),
            Appearance = spriteRenderer
        };
    }

    private bool IsSelected(RockTypeDefinition type)
        => type.Kind==RockTypeDefinition.BlockKind.DashPanel ? (runItems==null || (runItems.Pilot!=null && (runItems.Pilot.HasDashPanels || runItems.Pilot.Panel==PilotDefinition.PanelKind.Explosion)))
            : economy==null || economy.Progression==null || economy.Progression.IsEnabled(type);

    // Called once when leaving the pre-run menu. Existing pool objects are retained.
    public void ApplySelectedTypes()
    {
        if (!initialized || economy == null) return;
        var currentKind = runItems != null && runItems.Pilot != null ? runItems.Pilot.Panel : PilotDefinition.PanelKind.Dash;
        bool changed = currentKind != selectedPanelKind;
        selectedPanelKind = currentKind;
        foreach (var pool in pools)
        {
            bool selected = pool.Definition == null || IsSelected(pool.Definition);
            changed |= selected != pool.EnabledForRun;
            pool.EnabledForRun = selected;
        }
        if (!changed) return;
        foreach (var pair in cells) if (pair.Value.Status == CellStatus.Rock) ReturnRock(pair.Value);
        cells.Clear(); pending.Clear(); PendingCellCount = 0;
        RefreshAroundPlayer(WorldToCell(player.position));
    }

    // Runs after movement and camera following, without scanning the grid every frame.
    private void LateUpdate()
    {
        if (!initialized || player == null) return;
        Vector2Int playerCell = WorldToCell(player.position);
        RectInt desiredWindow = CalculateWindow(playerCell);
        if (playerCell != lastPlayerCell || desiredWindow != window)
            RefreshAroundPlayer(playerCell, desiredWindow);

        creationsThisFrame = 0;
        LoadPendingCells();
        WarmPools();
    }

    public void DestroyRockAt(Vector3 worldPosition) => TryDestroyRockAt(worldPosition);

    /// <summary>Deals damage once. A surviving rock stays solid and grants no rewards.</summary>
    public RockHitResult HitRockAt(Vector3 worldPosition, int damage,bool secondary=false,Vector2Int direction=default, bool forceBreak=false)
    {
        Vector2Int cell = WorldToCell(worldPosition);
        if (!HasSolidRock(cell, out CellState state, out int poolIndex))
        {
            // Preserve the old revisit behaviour for already-open underground cells.
            if (initialized && cell.y < 0 && (poolIndex < 0 || !pools[poolIndex].IsDashPanel))
                history.Remember(cell);
            return default;
        }
        int maximum = pools[poolIndex].MaxHealth;
        int health = state.Health > 0 ? state.Health : GetRememberedHealth(cell, maximum);
        int appliedDamage = pools[poolIndex].CountsHits ? (damage > 0 ? 1 : 0) : Mathf.Max(0, damage);
        if (forceBreak && damage > 0) appliedDamage = health;
        if(damage>0&&pools[poolIndex].TypeId==9&&runItems!=null&&runItems.Has(1))appliedDamage=health;
        int remaining = (int)Math.Max(0L, (long)health - appliedDamage);
        if (remaining == 0)
        {
            TryDestroyRockAt(worldPosition,secondary,direction);
            return new RockHitResult(true, true, 0, maximum);
        }
        if (damage > 0)
        {
            RememberDamage(cell, remaining);
            if (cells.ContainsKey(cell))
            {
                state.Health = remaining;
                cells[cell] = state;
                if (state.Rock != null && state.Rock.DamageVisual != null)
                    state.Rock.DamageVisual.SetHealth(remaining, maximum);
            }
        }
        return new RockHitResult(true, false, remaining, maximum);
    }

    public int GetRockHealthAt(Vector3 worldPosition)
    {
        Vector2Int cell = WorldToCell(worldPosition);
        return HasSolidRock(cell, out CellState state, out int poolIndex)
            ? (state.Health > 0 ? state.Health : GetRememberedHealth(cell, pools[poolIndex].MaxHealth)) : 0;
    }

    public bool TryGetDashDirectionAt(Vector3 worldPosition, out Vector2Int direction)
    {
        direction = Vector2Int.zero;
        if (!initialized) return false;
        int index = SelectPool(WorldToCell(worldPosition));
        if (index < 0 || !pools[index].IsDashPanel) return false;
        direction = pools[index].DashDirection;
        return true;
    }

    private bool HasSolidRock(Vector2Int cell, out CellState state, out int poolIndex)
    {
        state = default;
        poolIndex = -1;
        if (cell.y >= 0 || !initialized) return false;
        bool loaded = cells.TryGetValue(cell, out state);
        poolIndex = loaded ? state.PoolIndex : SelectPool(cell);
        if (poolIndex < 0 || pools[poolIndex].IsDashPanel) return false;
        return loaded ? state.Status != CellStatus.Empty
            : !history.Contains(cell) && !IsChazerCellProtected(cell);
    }

    private int GetRememberedHealth(Vector2Int cell, int maximum)
        => damagedCells.TryGetValue(cell, out int health) ? health : maximum;

    private void RememberDamage(Vector2Int cell, int health)
    {
        if (!damagedCells.ContainsKey(cell) && damageOrder.Count == DamageMemoryCapacity)
        {
            damagedCells.Remove(damageOrder[0]);
            damageOrder.RemoveAt(0);
        }
        else damageOrder.Remove(cell);
        damageOrder.Add(cell);
        damagedCells[cell] = health;
    }

    private void ForgetDamage(Vector2Int cell)
    {
        damagedCells.Remove(cell);
        damageOrder.Remove(cell);
    }

    /// <returns>True only when a rock is cleared, not when revisiting an empty cell.</returns>
    public bool TryDestroyRockAt(Vector3 worldPosition,bool secondary=false,Vector2Int direction=default)
    {
        Vector2Int cell = WorldToCell(worldPosition);
        if (cell.y >= 0 || history == null || !initialized) return false;
        bool drilled = HasSolidRock(cell, out CellState state, out int poolIndex);
        bool loaded = cells.ContainsKey(cell);
        // Panels are open floor, not destructible rocks or excavation rewards.
        if (poolIndex >= 0 && pools[poolIndex].IsDashPanel) return false;

        RockDestroyedInfo destroyedInfo = default;
        if (drilled)
        {
            RockPool pool = pools[poolIndex];
            Vector3 destroyedPosition = CellToWorld(cell);
            Sprite destroyedSprite = pool.ExperienceSprite;
            if (loaded && state.Status == CellStatus.Rock && state.Rock != null)
            {
                destroyedPosition = state.Rock.Transform.position;
                if (state.Rock.SpriteRenderer != null)
                    destroyedSprite = state.Rock.SpriteRenderer.sprite;
            }
            int variant = loaded && state.Rock != null && state.Rock.Randomizer != null
                ? state.Rock.Randomizer.CurrentSpriteIndex
                : (int)(HashCell(cell, 0x91E10DA5u) % (uint)Mathf.Max(1, pool.Randomizer != null ? pool.Randomizer.SpriteCount : 1));
            if ((!loaded || state.Rock == null) && pool.Definition != null && pool.Definition.RockSprites != null
                && variant < pool.Definition.RockSprites.Length) destroyedSprite = pool.Definition.RockSprites[variant];
            destroyedInfo = new RockDestroyedInfo(
                destroyedPosition, pool.TypeId, destroyedSprite, pool.BaseExperience, variant,secondary,direction,
                playerEffects!=null?playerEffects.ConsumeCoinBonus():0);
            SpriteRenderer appearance = loaded && state.Rock != null ? state.Rock.SpriteRenderer : pool.Appearance;
            if (appearance != null)
            {
                Quaternion rotation = loaded && state.Rock != null
                    ? appearance.transform.rotation : GetRockRotation(cell, pool.Rotation);
                destructionEffects.Play(pool.BreakStyle, destroyedPosition, rotation,
                    appearance.transform.lossyScale, appearance, HashCell(cell, 0x6C8E9CF5u));
            }
        }
        history.Remember(cell);
        ForgetDamage(cell);
        rockLives.Remove(cell);

        if (loaded)
        {
            if (state.Status == CellStatus.Rock) ReturnRock(state);
            else if (state.Status == CellStatus.Pending) PendingCellCount--;
            // Retain empty cells while loaded. Expiring history must not refill visible holes.
            cells[cell] = new CellState { Status = CellStatus.Empty };
        }
        if (drilled)
        {
            DestroyedRockCount++;
            if(runItems!=null)destroyedInfo=runItems.ResolveDestroyed(destroyedInfo);
            RockDestroyed?.Invoke(destroyedInfo);
        }
        return drilled;
    }

    public Vector3 SnapToCell(Vector3 position)
    {
        Vector3 result = CellToWorld(WorldToCell(position));
        result.z = position.z;
        return result;
    }
    public Vector3 WorldAt(Vector2Int cell)=>CellToWorld(cell);
    public Vector2Int CellAt(Vector3 position)=>WorldToCell(position);
    public void OpenBoostCell(Vector3 position, bool showBreak = false)
    {
        if(!initialized)return;var cell=WorldToCell(position);if(cell.y>=0)return;
        history.Remember(cell);ForgetDamage(cell);rockLives.Remove(cell);
        if(cells.TryGetValue(cell,out CellState state))
        {
            if(state.Status==CellStatus.Rock)
            {
                if(showBreak && state.Rock!=null && state.Rock.SpriteRenderer!=null && state.PoolIndex>=0 && state.PoolIndex<pools.Length)
                {
                    var pool=pools[state.PoolIndex];var source=state.Rock.SpriteRenderer;
                    if(!pool.IsDashPanel && destructionEffects!=null)
                        destructionEffects.Play(pool.BreakStyle,state.Rock.Transform.position,source.transform.rotation,source.transform.lossyScale,source,HashCell(cell,0x6C8E9CF5u),2);
                    if(!pool.IsDashPanel)BoostRockBroken?.Invoke(state.Rock.Transform.position);
                }
                ReturnRock(state);
            }
            else if(state.Status==CellStatus.Pending)PendingCellCount--;
            cells[cell]=new CellState{Status=CellStatus.Empty};
        }
    }
    public bool IsVisibleRock(Vector2Int cell)
    {return cells.TryGetValue(cell,out CellState state)&&state.Status==CellStatus.Rock&&state.Rock!=null&&state.Rock.Transform.gameObject.activeInHierarchy;}
    public bool HasVisiblePendingCells()
    {
        if(!initialized||worldCamera==null)return false;
        float h=worldCamera.orthographicSize,w=h*worldCamera.aspect;
        Vector3 p=worldCamera.transform.position;
        var a=WorldToCell(new Vector3(p.x-w,p.y-h,0));
        var b=WorldToCell(new Vector3(p.x+w,p.y+h,0));
        for(int x=Mathf.Min(a.x,b.x);x<=Mathf.Max(a.x,b.x);x++)
        for(int y=Mathf.Min(a.y,b.y);y<=Mathf.Max(a.y,b.y);y++)
            if(cells.TryGetValue(new Vector2Int(x,y),out CellState state)&&state.Status==CellStatus.Pending)return true;
        return false;
    }
    public bool TryCaptureRock(Vector3 position,out RockTarget target)
    {
        var cell=WorldToCell(position);target=default;
        if(!HasSolidRock(cell,out CellState state,out int index))return false;
        int maximum=pools[index].MaxHealth;
        int health=state.Health>0?state.Health:GetRememberedHealth(cell,maximum);
        if(!rockLives.TryGetValue(cell,out RockTarget previous)||previous.TypeId!=pools[index].TypeId)
        {
            if(lifeOrder.Count>=1024){var old=lifeOrder.Dequeue();if(rockLives.TryGetValue(old.Cell,out RockTarget stored)&&stored.Life==old.Life)rockLives.Remove(old.Cell);}
            if(++nextLife==0)nextLife++;
            previous=new RockTarget(cell,pools[index].TypeId,nextLife,health,maximum);rockLives[cell]=previous;lifeOrder.Enqueue(previous);
        }
        target=new RockTarget(cell,pools[index].TypeId,previous.Life,health,maximum);return true;
    }
    public bool Matches(RockTarget target)=>target.IsValid&&TryCaptureRock(CellToWorld(target.Cell),out RockTarget current)&&target.Equals(current);
    public void SetOptionalWeightMultiplier(float multiplier)
    {
        multiplier=Mathf.Max(1,multiplier);
        if(Mathf.Approximately(multiplier,lastWeightMultiplier))return;
        int depth=furthestChosenDepth+1;
        if(weightBandCount>0&&weightBandDepth[weightBandCount-1]==depth)weightBandMultiplier[weightBandCount-1]=multiplier;
        else if(weightBandCount<weightBandDepth.Length){weightBandDepth[weightBandCount]=depth;weightBandMultiplier[weightBandCount++]=multiplier;}
        lastWeightMultiplier=multiplier;
    }
    private float EffectiveWeight(RockPool pool,int depth)
    {
        if(pool.IsDashPanel||pool.Definition==null||pool.Definition.RequiredInPool)return pool.Weight;
        float multiplier=1;
        for(int i=0;i<weightBandCount;i++)if(depth>=weightBandDepth[i])multiplier=weightBandMultiplier[i];
        return pool.Weight*multiplier;
    }

    public bool IsCellOpen(Vector3 position)
    {
        if (!initialized) return false;
        Vector2Int cell = WorldToCell(position);
        if (cell.y >= 0 || history.Contains(cell) || IsChazerCellProtected(cell)) return true;
        int poolIndex = SelectPool(cell);
        if (poolIndex < 0 || pools[poolIndex].IsDashPanel) return true;
        return cells.TryGetValue(cell, out CellState state) && state.Status == CellStatus.Empty;
    }

    // Legacy bounded snapshot API; the live pursuer updates queued references
    // incrementally and only refreshes the small endpoint/retreat set.
    public void ProtectChazerTrail(Vector3 from, Vector3 to, Vector3[] route, int head, int count)
    {
        ProtectChazerTrailEndpoints(from,to);
        int limit = Mathf.Min(50, count);
        for (int i = 0; i < limit; i++) ProtectDugCell(route[(head + i) % route.Length]);
    }

    public void ProtectChazerTrailEndpoints(Vector3 from,Vector3 to)
    {protectedDugCells.Clear();ProtectDugCell(from);ProtectDugCell(to);}

    private bool IsChazerCellProtected(Vector2Int cell)
        =>protectedDugCells.Contains(cell)||queuedChazerCells.ContainsKey(cell);

    public void RetainChazerWaypoint(Vector3 position)
    {
        var cell=WorldToCell(position);if(cell.y>=0)return;
        queuedChazerCells.TryGetValue(cell,out int visits);queuedChazerCells[cell]=visits+1;
    }

    public void ReleaseChazerWaypoint(Vector3 position)
    {
        var cell=WorldToCell(position);
        if(!queuedChazerCells.TryGetValue(cell,out int visits))return;
        if(visits<=1)queuedChazerCells.Remove(cell);else queuedChazerCells[cell]=visits-1;
    }

    private void ProtectDugCell(Vector3 position)
    {
        Vector2Int cell = WorldToCell(position);
        if (cell.y < 0 && protectedDugCells.Count < ChazerProtectionLimit) protectedDugCells.Add(cell);
    }

    public void ProtectChazerBacktrack(Vector3[] recent, int recentHead, int recentCount,
        Vector3[] returning, int returnHead, int returnCount)
    {
        for (int i = 0; i < Mathf.Min(11, recentCount); i++) ProtectDugCell(recent[(recentHead + i) % recent.Length]);
        for (int i = 0; i < Mathf.Min(10, returnCount); i++) ProtectDugCell(returning[(returnHead + i) % returning.Length]);
    }

    public void ClearChazerTrailProtection(){protectedDugCells.Clear();queuedChazerCells.Clear();}

    public bool IsRememberedDugCell(Vector3 worldPosition)
        => history != null && history.Contains(WorldToCell(worldPosition));

    public int GetRockTypeIdAt(Vector3 worldPosition)
    {
        if (!initialized) return -1;
        Vector2Int cell = WorldToCell(worldPosition);
        if (cell.y >= 0) return -1;
        int index = SelectPool(cell);
        return index < 0 ? -1 : pools[index].TypeId;
    }

    private void RefreshAroundPlayer(Vector2Int playerCell)
        => RefreshAroundPlayer(playerCell, CalculateWindow(playerCell));

    private void RefreshAroundPlayer(Vector2Int playerCell, RectInt desiredWindow)
    {
        lastPlayerCell = playerCell;
        window = desiredWindow;
        unloadBuffer.Clear();
        foreach (var pair in cells)
            if (!window.Contains(pair.Key)) unloadBuffer.Add(pair.Key);

        foreach (var cell in unloadBuffer)
        {
            CellState state = cells[cell];
            if (state.Status == CellStatus.Rock) ReturnRock(state);
            else if (state.Status == CellStatus.Pending) PendingCellCount--;
            cells.Remove(cell);
        }

        for (int x = window.xMin; x < window.xMax; x++)
        for (int y = window.yMin; y < window.yMax; y++)
        {
            var cell = new Vector2Int(x, y);
            if (cells.ContainsKey(cell)) continue;
            int poolIndex = SelectPool(cell);
            bool empty = poolIndex < 0 || (!pools[poolIndex].IsDashPanel &&
                (cell == playerCell || history.Contains(cell) || IsChazerCellProtected(cell)));
            cells.Add(cell, new CellState
            {
                Status = empty ? CellStatus.Empty : CellStatus.Pending, PoolIndex = poolIndex,
                Health = poolIndex >= 0 ? GetRememberedHealth(cell, pools[poolIndex].MaxHealth) : 0
            });
            if (!empty) PendingCellCount++;
        }
        RebuildPendingQueue(playerCell);
    }

    private void RebuildPendingQueue(Vector2Int center)
    {
        pending.Clear();
        if (window.width == 0 || window.height == 0) return;
        // With a lagging camera and a tight budget the player can be outside the window.
        // Keep queue construction bounded by the loaded window, not that distance.
        center.x = Mathf.Clamp(center.x, window.xMin, window.xMax - 1);
        center.y = Mathf.Clamp(center.y, window.yMin, window.yMax - 1);
        int radius = Mathf.Max(
            Mathf.Max(Mathf.Abs(window.xMin - center.x), Mathf.Abs(window.xMax - 1 - center.x)),
            Mathf.Max(Mathf.Abs(window.yMin - center.y), Mathf.Abs(window.yMax - 1 - center.y)));
        EnqueuePending(center);
        // Closest cells first: terrain ahead of the drill loads before distant borders.
        for (int r = 1; r <= radius; r++)
        {
            for (int x = center.x - r; x <= center.x + r; x++)
            {
                EnqueuePending(new Vector2Int(x, center.y - r));
                EnqueuePending(new Vector2Int(x, center.y + r));
            }
            for (int y = center.y - r + 1; y < center.y + r; y++)
            {
                EnqueuePending(new Vector2Int(center.x - r, y));
                EnqueuePending(new Vector2Int(center.x + r, y));
            }
        }
    }

    private void EnqueuePending(Vector2Int cell)
    {
        if (cells.TryGetValue(cell, out CellState state) && state.Status == CellStatus.Pending)
            pending.Enqueue(cell);
    }

    private void LoadPendingCells()
    {
        int activations = 0;
        while (pending.Count > 0 && activations < Mathf.Max(1, maxActivationsPerFrame))
        {
            Vector2Int cell = pending.Peek();
            if (!cells.TryGetValue(cell, out CellState state) || state.Status != CellStatus.Pending)
            {
                pending.Dequeue();
                continue;
            }
            PooledRock rock = RentRock(state.PoolIndex);
            if (rock == null) break;
            pending.Dequeue();
            state.Status = CellStatus.Rock;
            state.Rock = rock;
            cells[cell] = state;
            PendingCellCount--;
            ActiveRockCount++;
            activations++;

            RockPool pool = pools[state.PoolIndex];
            rock.Transform.SetParent(transform, false);
            Quaternion rotation = pool.IsDashPanel
                ? Quaternion.Euler(0f, 0f, Mathf.Atan2(pool.DashDirection.x, -pool.DashDirection.y) * Mathf.Rad2Deg) * pool.Rotation
                : GetRockRotation(cell, pool.Rotation);
            rock.Transform.SetPositionAndRotation(CellToWorld(cell), rotation);
            rock.Transform.localScale = pool.Scale;
            rock.Object.SetActive(true);
            if (pool.IsDashPanel && rock.SpriteRenderer != null)
            {
                var kind = runItems != null && runItems.Pilot != null ? runItems.Pilot.Panel : PilotDefinition.PanelKind.Dash;
                rock.SpriteRenderer.color = kind == PilotDefinition.PanelKind.Charge ? new Color(.35f,.9f,1f) : kind == PilotDefinition.PanelKind.Explosion ? new Color(1f,.38f,.22f) : Color.white;
                if(rock.PanelMarker==null)rock.PanelMarker=rock.Object.AddComponent<PilotPanelMarker>();
                rock.PanelMarker.Show(rock.SpriteRenderer,kind);
            }
            foreach (var lifecycle in rock.Lifecycle) lifecycle.OnRockSpawned(cell, pool.TypeId);
            if (rock.DamageVisual != null) rock.DamageVisual.SetHealth(state.Health, pool.MaxHealth);
        }
    }

    private PooledRock RentRock(int poolIndex)
    {
        RockPool pool = pools[poolIndex];
        if (pool.Available.Count > 0) return pool.Available.Pop();
        if (creationsThisFrame >= Mathf.Max(1, maxCreationsPerFrame)) return null;
        if (TotalRockCount >= maxRockObjects)
        {
            // Destroy is deferred by Unity. Wait until the next frame before replacing
            // an unused object of another type, keeping the physical object cap too.
            EvictUnusedRock();
            return null;
        }
        return CreateRock(pool);
    }

    private PooledRock CreateRock(RockPool pool)
    {
        GameObject instance = Instantiate(pool.Prefab, inactiveRoot);
        instance.SetActive(false);
        // Allocate reset-hook arrays only when creating an object, never on rent/return.
        var behaviours = instance.GetComponentsInChildren<MonoBehaviour>(true);
        int count = 0;
        foreach (var behaviour in behaviours) if (behaviour is IRockPoolLifecycle) count++;
        var hooks = count == 0 ? Array.Empty<IRockPoolLifecycle>() : new IRockPoolLifecycle[count];
        int index = 0;
        foreach (var behaviour in behaviours)
            if (behaviour is IRockPoolLifecycle lifecycle) hooks[index++] = lifecycle;

        TotalRockCount++;
        CreatedRockCount++;
        creationsThisFrame++;
        return new PooledRock
        {
            Object = instance,
            Transform = instance.transform,
            SpriteRenderer = instance.GetComponentInChildren<SpriteRenderer>(true),
            Lifecycle = hooks,
            DamageVisual = instance.GetComponentInChildren<RockDamageVisual>(true),
            Randomizer = instance.GetComponentInChildren<RockSpriteRandomizer>(true)
        };
    }

    private void ReturnRock(CellState state)
    {
        PooledRock rock = state.Rock;
        foreach (var lifecycle in rock.Lifecycle) lifecycle.OnRockDespawned();
        rock.Object.SetActive(false);
        rock.Transform.SetParent(inactiveRoot, false);
        pools[state.PoolIndex].Available.Push(rock);
        ActiveRockCount--;
    }

    private bool EvictUnusedRock()
    {
        int largestPool = -1;
        int largestCount = 0;
        for (int i = 0; i < pools.Length; i++)
        {
            if (pools[i].Available.Count <= largestCount) continue;
            largestPool = i;
            largestCount = pools[i].Available.Count;
        }
        if (largestPool < 0) return false;
        Destroy(pools[largestPool].Available.Pop().Object);
        TotalRockCount--;
        return true;
    }

    private void WarmPools()
    {
        if (PendingCellCount > 0 || warmPoolPerType <= 0) return;
        foreach (var pool in pools)
        {
            if (!pool.EnabledForRun) continue;
            if (creationsThisFrame >= Mathf.Max(1, maxCreationsPerFrame) || TotalRockCount >= maxRockObjects) return;
            if (pool.Available.Count < warmPoolPerType) pool.Available.Push(CreateRock(pool));
        }
    }

    private int SelectPool(Vector2Int cell)
    {
        int depth = -cell.y;
        furthestChosenDepth=Mathf.Max(furthestChosenDepth,depth);
        float totalWeight = 0f;
        foreach (var pool in pools)
            if (pool.EnabledForRun && depth >= pool.MinimumDepth && (pool.MaximumDepth == 0 || depth <= pool.MaximumDepth))
                totalWeight += EffectiveWeight(pool,depth);
        if (totalWeight <= 0f) return -1;
        uint hash = HashCell(cell, 0);
        float choice = (hash & 0x00FFFFFFu) * (1f / 16777216f) * totalWeight;
        int lastEligible = -1;
        for (int i = 0; i < pools.Length; i++)
        {
            RockPool pool = pools[i];
            if (!pool.EnabledForRun || depth < pool.MinimumDepth || (pool.MaximumDepth > 0 && depth > pool.MaximumDepth)) continue;
            lastEligible = i;
            choice -= EffectiveWeight(pool,depth);
            if (choice < 0f) return i;
        }
        return lastEligible;
    }

    private Quaternion GetRockRotation(Vector2Int cell, Quaternion prefabRotation)
    {
        if (!randomizeRockRotation || rockRotationAngles == null || rockRotationAngles.Length == 0)
            return prefabRotation;
        // Independent of type selection, without storing angles or using global Random state.
        int angleIndex = (int)(HashCell(cell, 0xD1B54A35u) % (uint)rockRotationAngles.Length);
        return Quaternion.AngleAxis(rockRotationAngles[angleIndex], Vector3.forward) * prefabRotation;
    }

    private uint HashCell(Vector2Int cell, uint salt)
    {
        unchecked
        {
            uint hash = (uint)worldSeed ^ ((uint)cell.x * 0x9E3779B9u) ^ ((uint)cell.y * 0x85EBCA6Bu) ^ salt;
            hash ^= hash >> 16;
            hash *= 0x7FEB352Du;
            hash ^= hash >> 15;
            hash *= 0x846CA68Bu;
            hash ^= hash >> 16;
            return hash;
        }
    }

    private RectInt CalculateWindow(Vector2Int center)
    {
        int left = center.x - horizontalRadius;
        int right = center.x + horizontalRadius + 1;
        int bottom = center.y - rowsAhead;
        int top = center.y + rowsBehind + 1;
        Vector2Int budgetCenter = center;
        RectInt visible = default;
        bool protectVisible = false;
        if (useCameraBounds && worldCamera != null && worldCamera.orthographic)
        {
            Vector3 cameraPosition = worldCamera.transform.position;
            float height = worldCamera.orthographicSize;
            float width = height * worldCamera.aspect;
            float sizeX = Mathf.Max(0.0001f, Mathf.Abs(cellSize.x));
            float sizeY = Mathf.Max(0.0001f, Mathf.Abs(cellSize.y));
            // Include edge cells whose sprites overlap the viewport, then add the buffer.
            int cameraLeft = Mathf.FloorToInt((cameraPosition.x - width - gridOrigin.x) / sizeX - 0.5f);
            int cameraRight = Mathf.CeilToInt((cameraPosition.x + width - gridOrigin.x) / sizeX + 0.5f) + 1;
            int cameraBottom = Mathf.FloorToInt((cameraPosition.y - height - gridOrigin.y) / sizeY - 0.5f);
            int cameraTop = Mathf.Min(0, Mathf.CeilToInt((cameraPosition.y + height - gridOrigin.y) / sizeY + 0.5f) + 1);
            visible = new RectInt(cameraLeft, Mathf.Min(cameraBottom, cameraTop),
                cameraRight - cameraLeft, Mathf.Max(0, cameraTop - cameraBottom));
            protectVisible = visible.height > 0 && (long)visible.width * visible.height <= maxRockObjects;
            // Player-relative limits must not cut through the camera's visible terrain.
            left = Mathf.Min(cameraLeft - cameraBufferCells, center.x);
            right = Mathf.Max(cameraRight + cameraBufferCells, center.x + 1);
            bottom = Mathf.Min(cameraBottom - cameraBufferCells, center.y - 1);
            top = Mathf.Max(cameraTop + cameraBufferCells, center.y + 1);
            budgetCenter = WorldToCell(cameraPosition);
        }
        top = Mathf.Min(0, top);
        bottom = Mathf.Min(bottom, top);
        // Reduce off-screen reserves first. If the viewport itself exceeds the configured
        // cap, retain a bounded window around the camera rather than growing the pool.
        while ((long)(right - left) * (top - bottom) > maxRockObjects)
        {
            bool trimLeft = right - left > 1 && (!protectVisible || left < visible.xMin);
            bool trimRight = right - left > 1 && (!protectVisible || right > visible.xMax);
            bool trimBottom = top - bottom > 1 && (!protectVisible || bottom < visible.yMin);
            bool trimTop = top - bottom > 1 && (!protectVisible || top > visible.yMax);
            bool trimX = trimLeft || trimRight;
            bool trimY = trimBottom || trimTop;
            if (!trimX && !trimY) break;
            if (trimX && (!trimY || right - left >= top - bottom))
            {
                if (trimLeft && (!trimRight || budgetCenter.x - left > right - 1 - budgetCenter.x)) left++;
                else right--;
            }
            else
            {
                if (trimBottom && (!trimTop || budgetCenter.y - bottom > top - 1 - budgetCenter.y)) bottom++;
                else top--;
            }
        }
        return new RectInt(left, bottom, Mathf.Max(0, right - left), Mathf.Max(0, top - bottom));
    }

    private Vector2Int WorldToCell(Vector3 worldPosition)
    {
        return new Vector2Int(
            Mathf.RoundToInt((worldPosition.x - gridOrigin.x) / Mathf.Max(0.0001f, Mathf.Abs(cellSize.x))),
            Mathf.RoundToInt((worldPosition.y - gridOrigin.y) / Mathf.Max(0.0001f, Mathf.Abs(cellSize.y))));
    }

    private Vector3 CellToWorld(Vector2Int cell)
    {
        return new Vector3(gridOrigin.x + cell.x * Mathf.Abs(cellSize.x),
            gridOrigin.y + cell.y * Mathf.Abs(cellSize.y), gridOrigin.z + rockZ);
    }

    private void OnValidate()
    {
        cellSize.x = Mathf.Max(0.0001f, Mathf.Abs(cellSize.x));
        cellSize.y = Mathf.Max(0.0001f, Mathf.Abs(cellSize.y));
        horizontalRadius = Mathf.Max(1, horizontalRadius);
        rowsAhead = Mathf.Max(1, rowsAhead);
        rowsBehind = Mathf.Max(0, rowsBehind);
        cameraBufferCells = Mathf.Max(0, cameraBufferCells);
        maxRockObjects = Mathf.Max(1, maxRockObjects);
        maxCreationsPerFrame = Mathf.Max(1, maxCreationsPerFrame);
        maxActivationsPerFrame = Mathf.Max(1, maxActivationsPerFrame);
        warmPoolPerType = Mathf.Max(0, warmPoolPerType);
        rememberedDugCells = Mathf.Clamp(rememberedDugCells, 1, 50);
    }
}
