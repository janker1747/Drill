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

    [Header("Brown Rock Progression")]
    [SerializeField, Min(1f)] private float brownFullDensityDepth = 4000f;
    [SerializeField, Min(1f)] private float brownMaximumWeightMultiplier = 10f;

    [Header("Tunnels and Experience Deposits")]
    [SerializeField] private bool generateTunnels = true;
    [SerializeField, Tooltip("Choose a new tunnel layout seed each time the scene starts. Disable to reproduce Tunnel Seed.")]
    private bool randomizeTunnelsEachRun = true;
    [SerializeField] private int tunnelSeed = 12345;
    [SerializeField, Min(0f)] private float firstTunnelDepth = 1000f;
    [SerializeField, Min(1f)] private float tunnelSpacing = 1000f;
    [SerializeField, Min(1f)] private float maximumTunnelSpacing = 2000f;
    [SerializeField, Min(1f)] private float tunnelScreens = 2f;
    [SerializeField, Min(1f)] private float experienceScreens = 1f;
    [SerializeField, Range(0f, 1f)] private float experienceDensity = .75f;
    [SerializeField, Min(1f)] private float freeRunScreens = 1f;

    public enum TerrainPhase { Ordinary, Tunnel, RichDeposit, FreeRun }

    // Freeze screen dimensions and entrance positions before streaming a section.
    // Revisiting the retained world cannot move a passage or change its rocks.
    private const int TunnelAnchorCapacity = 128;
    private readonly Dictionary<int, int> tunnelAnchors = new(TunnelAnchorCapacity);
    private readonly Queue<int> tunnelAnchorOrder = new(TunnelAnchorCapacity);
    private sealed class TunnelPath
    {
        public int[] Left, Right;
        public int PocketRow=-1, PocketX;
    }
    private readonly Dictionary<int, TunnelPath> tunnelPaths = new(TunnelAnchorCapacity);
    private int runTunnelSeed;
    private TunnelChase tunnelChase;
    internal bool InTunnelChase => tunnelChase != null && tunnelChase.IsRunning;
    internal bool TunnelDefersChoices => tunnelChase != null && tunnelChase.DefersChoices;
    internal event Action TunnelEntered;
    internal void NotifyTunnelEntered() => TunnelEntered?.Invoke();
    internal bool ExitIsSealed(Vector2Int cell) => tunnelChase != null && tunnelChase.IsSealed(cell);
    internal int TunnelRows => tunnelRows;
    public int RunTunnelSeed => runTunnelSeed;
    public MineFormation Formation { get; private set; }
    private int screenRows, tunnelRows, experienceRows, freeRunRows, firstTunnelRow, tunnelPeriodRows, maximumTunnelPeriodRows;
    private int brownPool = -1, experiencePool = -1, simplePool = -1;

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
    // The pursuer protects its endpoints and short retreat separately from retained tunnel cells.
    private const int ChazerProtectionLimit = 74;
    private readonly HashSet<Vector2Int> protectedDugCells = new(ChazerProtectionLimit);
    // Reference counts preserve repeated visits until they leave the retained tunnel history.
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
    private PlayerSystem runPlayer;
    private EnergyBatteryPowerup battery;
    private int movePool = -1;
    // At most one prepared opportunity per descent. Keeping its coordinates
    // here makes queries, pending spawns and streamed re-entry agree.
    private int opportunityPool = -1;
    private Vector2Int opportunityCell;
    private bool opportunityPair;
    private bool pendingDemo, pendingAssist;
    private float assistStartDepth;
    private PilotDefinition.PanelKind selectedPanelKind;
    private RunEncounterDirector encounterDirector;
    internal RockTurrets Turrets { get; private set; }
    internal bool IsEncounterReserved(Vector2Int cell) => encounterDirector != null && encounterDirector.ReservesCell(cell);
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
    internal void PlayExplosion(Vector3 position) =>
        destructionEffects?.PlayExplosion(position, Mathf.Min(cellSize.x, cellSize.y));
    internal void PlayGroundPulse(Vector3 position, bool diagonals = false)
    {
        float rigDepth = player != null ? player.position.z : gridOrigin.z;
        position.z = Mathf.Lerp(rigDepth, gridOrigin.z + rockZ, .5f);
        destructionEffects?.PlayGroundPulse(position, cellSize * (diagonals ? 1.25f : 1f));
    }
    internal void PlayRocketImpact(Vector3 center, Vector2 size, Color tint, Sprite[] frames) =>
        destructionEffects?.PlayRocketImpact(center, size, tint, frames);

    internal void PlayLavaSpill(Vector3 position, Vector2Int direction)
    {
        // Let surviving rocks occlude the lava, including its lateral lobes in adjacent cells.
        position.z = gridOrigin.z + rockZ + .05f;
        Vector2 scale = direction.x == 0 ? cellSize : new Vector2(cellSize.y, cellSize.x);
        destructionEffects?.PlayLavaSpill(position, Vector2.SignedAngle(Vector2.up, direction), scale);
    }

    public event Action<RockDestroyedInfo> RockDestroyed;
    public event Action<Vector3> BoostRockBroken;
    public event Action<Vector2Int> RockHit;

    private void Awake()
    {
        // Independent of combat rolls, catalog choices and Unity's global RNG.
        runTunnelSeed = randomizeTunnelsEachRun ? Guid.NewGuid().GetHashCode() : tunnelSeed;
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
        if(player!=null)runPlayer=player.GetComponent<PlayerSystem>();
        if(player!=null)battery=player.GetComponent<EnergyBatteryPowerup>();
        encounterDirector=GetComponent<RunEncounterDirector>();
        Turrets = GetComponent<RockTurrets>();

        maxRockObjects = Mathf.Max(1, maxRockObjects);
        cells = new Dictionary<Vector2Int, CellState>(maxRockObjects);
        unloadBuffer = new List<Vector2Int>(maxRockObjects);
        pending = new Queue<Vector2Int>(maxRockObjects);
        history = new RecentDugCells(Mathf.Clamp(rememberedDugCells, 1, 50));
    }

    private void Start()
    {
        Formation = MineForecast.ForRun(economy?.Inventory?.RunNumber ?? 0);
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
        if (generateTunnels && player.TryGetComponent<PlayerMovement>(out var movement))
        {
            tunnelChase = gameObject.AddComponent<TunnelChase>();
            tunnelChase.Initialize(this, movement, economy, encounterDirector, catalog?.Find(9));
        }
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
        brownPool = Array.FindIndex(pools, p => p.TypeId == 9);
        experiencePool = Array.FindIndex(pools, p => p.TypeId == 2);
        simplePool = Array.FindIndex(pools, p => p.TypeId == 1);
        movePool = Array.FindIndex(pools, p => p.TypeId == RockProgression.TutorialRockId);
        ConfigureTunnelLayout();
        return pools.Length > 0;
    }

    private void ConfigureTunnelLayout()
    {
        float height = worldCamera != null && worldCamera.orthographic ? worldCamera.orthographicSize * 2f : 36f;
        float size = Mathf.Max(.0001f, Mathf.Abs(cellSize.y));
        screenRows = Mathf.Max(4, Mathf.CeilToInt(height / size));
        tunnelRows = Mathf.Max(4, Mathf.RoundToInt(screenRows * tunnelScreens));
        experienceRows = Mathf.Max(1, Mathf.RoundToInt(screenRows * experienceScreens));
        freeRunRows = Mathf.Max(1, Mathf.RoundToInt(screenRows * freeRunScreens));
        firstTunnelRow = Mathf.Max(2, Mathf.CeilToInt(firstTunnelDepth / size));
        tunnelPeriodRows = Mathf.Max(tunnelRows + experienceRows + freeRunRows + screenRows, Mathf.CeilToInt(tunnelSpacing / size));
        maximumTunnelPeriodRows = Mathf.Max(tunnelPeriodRows, Mathf.FloorToInt(maximumTunnelSpacing / size));
        tunnelAnchors.Clear();
        tunnelAnchorOrder.Clear();
        tunnelPaths.Clear();
    }

    private bool TryGetTunnelSection(Vector2Int cell, out int section, out int row)
    {
        section = row = 0;
        if (!generateTunnels || tunnelPeriodRows <= 0 || -cell.y < firstTunnelRow) return false;
        int offset = -cell.y - firstTunnelRow;
        int pairLength = tunnelPeriodRows + maximumTunnelPeriodRows;
        int pair = offset / pairLength;
        int withinPair = offset % pairLength;
        int split = TunnelPairSplit(pair);
        section = pair * 2 + (withinPair >= split ? 1 : 0);
        row = withinPair >= split ? withinPair - split : withinPair;
        return row < tunnelRows + experienceRows + freeRunRows;
    }

    private int TunnelPairSplit(int pair)
        => tunnelPeriodRows + (int)(HashCell(new Vector2Int(pair, -1), (uint)runTunnelSeed ^ 0x3E5F17A9u)
            % (uint)(maximumTunnelPeriodRows - tunnelPeriodRows + 1));

    private int GetTunnelStartRow(int section)
        => firstTunnelRow + section / 2 * (tunnelPeriodRows + maximumTunnelPeriodRows)
            + (section % 2 == 0 ? 0 : TunnelPairSplit(section / 2));

    public TerrainPhase GetTerrainPhaseAt(Vector3 position)
    {
        var cell = WorldToCell(position);
        if (!initialized || !TryGetTunnelSection(cell, out _, out int row) || !IsPoolEligible(brownPool, -cell.y))
            return TerrainPhase.Ordinary;
        if (row < tunnelRows) return TerrainPhase.Tunnel;
        if (!IsPoolEligible(experiencePool, -cell.y) || !IsPoolEligible(simplePool, -cell.y)) return TerrainPhase.Ordinary;
        return row < tunnelRows + experienceRows ? TerrainPhase.RichDeposit : TerrainPhase.FreeRun;
    }

    private int TunnelAnchor(int section)
    {
        if (tunnelAnchors.TryGetValue(section, out int anchor)) return anchor;
        anchor = player != null ? WorldToCell(player.position).x : 0;
        if (tunnelAnchors.Count >= TunnelAnchorCapacity)
        {
            int oldest = tunnelAnchorOrder.Dequeue();
            tunnelAnchors.Remove(oldest);
            tunnelPaths.Remove(oldest);
        }
        tunnelAnchors.Add(section, anchor);
        tunnelAnchorOrder.Enqueue(section);
        return anchor;
    }

    private TunnelPath GetTunnelPath(int section)
    {
        if (tunnelPaths.TryGetValue(section, out var path)) return path;
        int anchor = TunnelAnchor(section);
        var random = new System.Random(unchecked((int)HashCell(new Vector2Int(section, 0), (uint)runTunnelSeed ^ 0x718A9C43u)));
        path = new TunnelPath { Left = new int[tunnelRows], Right = new int[tunnelRows] };
        int row = 1, offset = 0;
        while (row < tunnelRows)
        {
            int straightRows = random.Next(2, 6);
            for (int i = 0; i < straightRows && row < tunnelRows; i++, row++)
                path.Left[row] = path.Right[row] = anchor + offset;
            if (row >= tunnelRows) break;
            if (row == tunnelRows - 1)
            {
                path.Left[row] = path.Right[row] = anchor + offset;
                break;
            }
            int direction = random.Next(2) == 0 ? -1 : 1;
            if (offset <= -2) direction = 1;
            if (offset >= 2) direction = -1;
            int next = Mathf.Clamp(offset + direction * random.Next(1, 3), -2, 2);
            // A horizontal bridge joins the two vertical runs. At least two
            // straight rows separate bridges, preventing branches and loops.
            path.Left[row] = anchor + Mathf.Min(offset, next);
            path.Right[row] = anchor + Mathf.Max(offset, next);
            offset = next;
            row++;
        }
        for (int i=2;i<tunnelRows-1;i++)
        {
            if (path.Left[i]==path.Right[i]) continue;
            path.PocketRow=i;
            path.PocketX=path.Left[i+1]==path.Left[i] ? path.Left[i]-1 : path.Right[i]+1;
            break;
        }
        if(path.PocketRow<0)
        {
            path.PocketRow=tunnelRows/2;
            path.PocketX=path.Right[path.PocketRow]+1;
        }
        tunnelPaths.Add(section, path);
        return path;
    }

    internal bool TryGetTunnelRow(Vector2Int cell, out int section, out int row)
    {
        section=row=0;
        return initialized && IsPoolEligible(brownPool,-cell.y) &&
            TryGetTunnelSection(cell,out section,out row) && row<tunnelRows;
    }

    internal void GetPassage(int section,int row,out Vector2Int left,out Vector2Int right,out bool pocket,out int pocketX)
    {
        var path=GetTunnelPath(section);
        int y=-GetTunnelStartRow(section)-row;
        left=new Vector2Int(path.Left[row],y);
        right=new Vector2Int(path.Right[row],y);
        pocket=row==path.PocketRow;
        pocketX=path.PocketX;
    }

    private bool IsPoolEligible(int index, int depth)
        => index >= 0 && pools[index].EnabledForRun && depth >= pools[index].MinimumDepth &&
            (pools[index].MaximumDepth == 0 || depth <= pools[index].MaximumDepth);

    private bool TrySelectTunnelPool(Vector2Int cell, out int poolIndex)
    {
        poolIndex = -1;
        int depth = -cell.y;
        if (!TryGetTunnelSection(cell, out int section, out int row) || !IsPoolEligible(brownPool, depth)) return false;
        if (row < tunnelRows)
        {
            // An open entrance apron connects every approach to the single passage.
            if (row == 0) return true;
            var path = GetTunnelPath(section);
            bool passage = cell.x >= path.Left[row] && cell.x <= path.Right[row];
            poolIndex = passage || (row==path.PocketRow && cell.x==path.PocketX) ? -1 : brownPool;
            return true;
        }
        if (!IsPoolEligible(experiencePool, depth) || !IsPoolEligible(simplePool, depth)) return false;
        // The deposit reserves most cells for XP. Its remaining cells and the
        // following free run use the player's selected soft rock mixture.
        if (row >= tunnelRows + experienceRows) return false;
        float roll = (HashCell(cell, (uint)runTunnelSeed ^ 0xA72F09D1u) & 0x00FFFFFFu) * (1f / 16777216f);
        if (roll >= experienceDensity) return false;
        poolIndex = experiencePool;
        return true;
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
        var profile = economy.Progression;
        pendingDemo = profile?.PendingMoveRockDemo == true && movePool >= 0 && pools[movePool].EnabledForRun;
        pendingAssist = !pendingDemo && profile != null && profile.TutorialCompleted &&
            !profile.PendingCapsuleDemo && profile.AssistTier is 1 or 3;
        if (pendingAssist)
            assistStartDepth = Mathf.Max(0f, profile.AssistDepth - Mathf.Min(126f, profile.AssistDepth * .45f));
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
        if ((pendingDemo || pendingAssist) && opportunityPool < 0 && playerCell != lastPlayerCell)
            TryPrepareOpportunity(playerCell);
        RectInt desiredWindow = CalculateWindow(playerCell);
        if (playerCell != lastPlayerCell || desiredWindow != window)
            RefreshAroundPlayer(playerCell, desiredWindow);

        creationsThisFrame = 0;
        LoadPendingCells();
        WarmPools();
    }

    // Only on a changed drill cell, never a sweep of the streamed window.
    // Prefer a rock just beyond the bottom of the view so nothing pops in.
    private void TryPrepareOpportunity(Vector2Int origin)
    {
        if (runPlayer == null || !runPlayer.IsPlaying || runPlayer.IsHubLaunching || runPlayer.IsDead ||
            origin.y >= 0 || InTunnelChase || (encounterDirector != null && encounterDirector.TutorialMode)) return;
        var profile = economy.Progression;
        if (pendingDemo)
        {
            if (!profile.PendingMoveRockDemo) { pendingDemo = false; return; }
            if (runPlayer.CurrentMoves >= runPlayer.MaxMoves) return;
        }
        else
        {
            if (runPlayer.MaximumDepth < assistStartDepth) return;
            if (runPlayer.MaximumDepth >= profile.AssistDepth) { pendingAssist = false; return; }
        }

        int targetPool = movePool >= 0 && pools[movePool].EnabledForRun ? movePool : experiencePool;
        if (targetPool < 0) return;
        bool pair = pendingAssist && profile.AssistTier == 3;
        int ahead = 5;
        if (worldCamera != null && worldCamera.orthographic)
        {
            float bottom = worldCamera.transform.position.y - worldCamera.orthographicSize;
            ahead = Mathf.CeilToInt((CellToWorld(origin).y - bottom) / Mathf.Abs(cellSize.y) + .6f);
        }
        int maxAhead = pendingDemo ? Mathf.Max(2, 14 + origin.y) :
            Mathf.FloorToInt((profile.AssistDepth - runPlayer.MaximumDepth) /
                (Mathf.Abs(cellSize.y) * PlayerSystem.DepthMetersPerWorldUnit)) - (pair ? 2 : 1);
        if (maxAhead < 2) return;
        ahead = Mathf.Clamp(ahead, 2, Mathf.Min(10, maxAhead));
        // A two-rock seam is a detour, leaving the central route open.
        for (int lane = pair ? 1 : 0; lane <= 2; lane++)
        for (int offset = 0; offset < 3; offset++)
        {
            int row = ahead + (offset == 0 ? 0 : offset == 1 ? 1 : -1);
            if (row < 2 || row > maxAhead) continue;
            var candidate = origin + new Vector2Int(lane == 0 ? 0 : lane == 1 ? -1 : 1, -row);
            if (lane != 0 && !CanPrepare(new Vector2Int(origin.x, candidate.y), targetPool)) continue;
            if (!CanPrepare(candidate, targetPool) || (pair && !CanPrepare(candidate + Vector2Int.down, targetPool))) continue;
            opportunityPool = targetPool;
            opportunityCell = candidate;
            opportunityPair = pair;
            pendingDemo = pendingAssist = false;
            PrepareLoadedCell(candidate);
            if (pair) PrepareLoadedCell(candidate + Vector2Int.down);
            return;
        }
    }

    private bool CanPrepare(Vector2Int cell, int index)
    {
        if (!IsPoolEligible(index, -cell.y) || GetTerrainPhaseAt(CellToWorld(cell)) != TerrainPhase.Ordinary ||
            history.Contains(cell) || IsChazerCellProtected(cell) || damagedCells.ContainsKey(cell) ||
            rockLives.ContainsKey(cell) || IsEncounterReserved(cell) || ExitIsSealed(cell) ||
            (battery != null && battery.IsPlaced && battery.Cell == cell) ||
            (Turrets != null && (Turrets.Occupies(cell) || Turrets.ReinforcementHealth(cell) > 0))) return false;
        int original;
        if (cells.TryGetValue(cell, out var state))
        {
            if (state.Status == CellStatus.Empty) return false;
            original = state.PoolIndex;
        }
        else original = SelectPool(cell);
        return original >= 0 && !pools[original].IsDashPanel &&
            (original == index || pools[original].Definition?.RequiredInPool == true);
    }

    private void PrepareLoadedCell(Vector2Int cell)
    {
        if (!cells.TryGetValue(cell, out var state) || state.PoolIndex == opportunityPool) return;
        // The imminent RefreshAroundPlayer rebuilds the pending queue. Reuse
        // its normal activation budget and lifecycle instead of instantiating.
        if (state.Status == CellStatus.Rock) { ReturnRock(state); PendingCellCount++; }
        cells[cell] = new CellState { Status = CellStatus.Pending, PoolIndex = opportunityPool,
            Health = pools[opportunityPool].MaxHealth };
    }

    private bool IsOpportunity(Vector2Int cell) => opportunityPool >= 0 &&
        (cell == opportunityCell || (opportunityPair && cell == opportunityCell + Vector2Int.down));

    private void ConsumeOpportunity(Vector2Int cell)
    {
        if (!IsOpportunity(cell)) return;
        if (!opportunityPair) opportunityPool = -1;
        else if (cell == opportunityCell) opportunityCell += Vector2Int.down;
        opportunityPair = false;
    }

    public void DestroyRockAt(Vector3 worldPosition) => TryDestroyRockAt(worldPosition);

    /// <summary>Deals damage once. A surviving rock stays solid and grants no rewards.</summary>
    public RockHitResult HitRockAt(Vector3 worldPosition, int damage,bool secondary=false,Vector2Int direction=default, bool forceBreak=false)
    {
        Vector2Int cell = WorldToCell(worldPosition);
        if (ExitIsSealed(cell)) return new RockHitResult(true,false,1,1);
        if (!HasSolidRock(cell, out CellState state, out int poolIndex))
        {
            // Preserve the old revisit behaviour for already-open underground cells.
            if (initialized && cell.y < 0 && (poolIndex < 0 || !pools[poolIndex].IsDashPanel))
                history.Remember(cell);
            return default;
        }
        if (damage > 0)
        {
            if (!secondary && direction != Vector2Int.zero)
                destructionEffects.PlayContact(CellToWorld(cell), direction, cellSize);
            RockHit?.Invoke(cell);
        }
        if (encounterDirector != null && encounterDirector.BlocksRock(cell))
            return new RockHitResult(true, false, state.Health > 0 ? state.Health : pools[poolIndex].MaxHealth, pools[poolIndex].MaxHealth);
        int maximum = pools[poolIndex].MaxHealth;
        int health = state.Health > 0 ? state.Health : GetRememberedHealth(cell, maximum);
        int appliedDamage = pools[poolIndex].CountsHits ? (damage > 0 ? 1 : 0) : Mathf.Max(0, damage);
        int armor = Turrets?.ReinforcementHealth(cell) ?? 0;
        if (forceBreak && damage > 0) appliedDamage = health + armor;
        if (armor > 0 && appliedDamage > 0 && Turrets.ConsumeReinforcement(cell))
        {
            appliedDamage -= armor;
            armor = 0;
        }
        int remaining = (int)Math.Max(0L, (long)health - appliedDamage);
        if (remaining == 0)
        {
            bool destroyed = TryDestroyRockAt(worldPosition, secondary, direction);
            // Forced breaks and rocks that count hits do not have a damage remainder.
            int excess = destroyed && !forceBreak && !pools[poolIndex].CountsHits
                ? appliedDamage - health : 0;
            return new RockHitResult(true, destroyed, destroyed ? 0 : health, maximum, excess);
        }
        if (appliedDamage > 0)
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
        return new RockHitResult(true, false, remaining + armor, maximum + armor);
    }

    public int GetRockHealthAt(Vector3 worldPosition)
    {
        Vector2Int cell = WorldToCell(worldPosition);
        return HasSolidRock(cell, out CellState state, out int poolIndex)
            ? (state.Health > 0 ? state.Health : GetRememberedHealth(cell, pools[poolIndex].MaxHealth))
                + (Turrets?.ReinforcementHealth(cell) ?? 0) : 0;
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
        => DestroyRockCell(worldPosition, secondary, direction, true);

    /// <summary>Enemy terrain damage opens the cell and plays fragments without player rewards or procs.</summary>
    public bool DestroyRockFromPursuerAt(Vector3 worldPosition)
        => DestroyRockCell(worldPosition, true, Vector2Int.zero, false);

    private bool DestroyRockCell(Vector3 worldPosition, bool secondary, Vector2Int direction, bool grantRewards)
    {
        Vector2Int cell = WorldToCell(worldPosition);
        if (cell.y >= 0 || history == null || !initialized) return false;
        if (grantRewards && encounterDirector != null && encounterDirector.BlocksRock(cell)) return false;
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
            if (grantRewards)
                destroyedInfo = new RockDestroyedInfo(
                    destroyedPosition, pool.TypeId, destroyedSprite, pool.BaseExperience, variant,secondary,direction,
                    playerEffects!=null?playerEffects.ConsumeCoinBonus():0);
            SpriteRenderer appearance = loaded && state.Rock != null ? state.Rock.SpriteRenderer : pool.Appearance;
            if (appearance != null)
            {
                Quaternion rotation = loaded && state.Rock != null
                    ? appearance.transform.rotation : GetRockRotation(cell, pool.Rotation);
                destructionEffects.Play(pool.BreakStyle, destroyedPosition, rotation,
                    appearance.transform.lossyScale, appearance, HashCell(cell, 0x6C8E9CF5u), typeId: pool.TypeId);
            }
        }
        history.Remember(cell);
        ConsumeOpportunity(cell);
        ForgetDamage(cell);
        rockLives.Remove(cell);

        if (loaded)
        {
            if (state.Status == CellStatus.Rock) ReturnRock(state);
            else if (state.Status == CellStatus.Pending) PendingCellCount--;
            // Retain empty cells while loaded. Expiring history must not refill visible holes.
            cells[cell] = new CellState { Status = CellStatus.Empty };
        }
        if (drilled) Turrets?.OnHostRemoved(cell, grantRewards);
        if (drilled && !grantRewards) encounterDirector?.OnPursuerDestroyedRock(cell);
        if (drilled && grantRewards)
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
        history.Remember(cell);ConsumeOpportunity(cell);ForgetDamage(cell);rockLives.Remove(cell);
        if(cells.TryGetValue(cell,out CellState state))
        {
            if(state.Status==CellStatus.Rock)
            {
                if(showBreak && state.Rock!=null && state.Rock.SpriteRenderer!=null && state.PoolIndex>=0 && state.PoolIndex<pools.Length)
                {
                    var pool=pools[state.PoolIndex];var source=state.Rock.SpriteRenderer;
                    if(!pool.IsDashPanel && destructionEffects!=null)
                        destructionEffects.Play(pool.BreakStyle,state.Rock.Transform.position,source.transform.rotation,source.transform.lossyScale,source,HashCell(cell,0x6C8E9CF5u),2, typeId: pool.TypeId);
                    if(!pool.IsDashPanel)BoostRockBroken?.Invoke(state.Rock.Transform.position);
                }
                ReturnRock(state);
                Turrets?.OnHostRemoved(cell, false);
            }
            else if(state.Status==CellStatus.Pending)PendingCellCount--;
            cells[cell]=new CellState{Status=CellStatus.Empty};
        }
    }
    public bool IsVisibleRock(Vector2Int cell)
    {return cells.TryGetValue(cell,out CellState state)&&state.Status==CellStatus.Rock&&state.Rock!=null&&state.Rock.Transform.gameObject.activeInHierarchy;}
    internal SpriteRenderer VisibleRockSprite(Vector2Int cell) =>
        cells.TryGetValue(cell,out var state) && state.Status==CellStatus.Rock && state.Rock!=null
            ? state.Rock.SpriteRenderer : null;
    internal int VisibleRockTypeAt(Vector2Int cell)
    {
        if(!cells.TryGetValue(cell,out CellState state)||state.Status!=CellStatus.Rock||state.PoolIndex<0||
            state.Rock==null||!state.Rock.Object.activeInHierarchy)return 0;
        return pools[state.PoolIndex].TypeId;
    }
    public bool IsEncounterRock(Vector2Int cell)
    {
        if (IsOpportunity(cell)) return false;
        if (GetTerrainPhaseAt(CellToWorld(cell)) != TerrainPhase.Ordinary) return false;
        if (Turrets != null && Turrets.Occupies(cell)) return false;
        return cells.TryGetValue(cell,out CellState state) && state.Status==CellStatus.Rock && state.Rock!=null &&
            state.Rock.Object.activeInHierarchy && state.PoolIndex>=0 && !pools[state.PoolIndex].IsDashPanel;
    }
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
        int armor=Turrets?.ReinforcementHealth(cell)??0;
        if(!rockLives.TryGetValue(cell,out RockTarget previous)||previous.TypeId!=pools[index].TypeId)
        {
            if(lifeOrder.Count>=1024){var old=lifeOrder.Dequeue();if(rockLives.TryGetValue(old.Cell,out RockTarget stored)&&stored.Life==old.Life)rockLives.Remove(old.Cell);}
            if(++nextLife==0)nextLife++;
            previous=new RockTarget(cell,pools[index].TypeId,nextLife,health,maximum);rockLives[cell]=previous;lifeOrder.Enqueue(previous);
        }
        target=new RockTarget(cell,pools[index].TypeId,previous.Life,health+armor,maximum+armor);return true;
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
        if (pool.TypeId == 9)
        {
            float progress = Mathf.Clamp01(depth * Mathf.Abs(cellSize.y) / Mathf.Max(1f, brownFullDensityDepth));
            return pool.Weight * Mathf.Lerp(1f, Mathf.Max(1f, brownMaximumWeightMultiplier), progress);
        }
        if(pool.IsDashPanel) return pool.Weight;
        if(pool.Definition==null||pool.Definition.RequiredInPool)return pool.Weight;
        float multiplier=1;
        for(int i=0;i<weightBandCount;i++)if(depth>=weightBandDepth[i])multiplier=weightBandMultiplier[i];
        return pool.Weight*multiplier;
    }

    public bool IsCellOpen(Vector3 position)
    {
        if (!initialized) return false;
        Vector2Int cell = WorldToCell(position);
        if (ExitIsSealed(cell)) return false;
        if (cell.y >= 0 || history.Contains(cell) || IsChazerCellProtected(cell)) return true;
        int poolIndex = SelectPool(cell);
        if (poolIndex < 0 || pools[poolIndex].IsDashPanel) return true;
        return cells.TryGetValue(cell, out CellState state) && state.Status == CellStatus.Empty;
    }
    internal bool IsPursuitCellOpen(Vector2Int cell)
    {
        if(!initialized || ExitIsSealed(cell))return false;
        if(cell.y>=0)return true;
        if(cells.TryGetValue(cell,out var state))
            return state.Status==CellStatus.Empty||state.PoolIndex>=0&&pools[state.PoolIndex].IsDashPanel;
        return history.Contains(cell)||IsChazerCellProtected(cell)||SelectPool(cell)<0;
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
        if (IsOpportunity(cell)) return opportunityPool;
        int depth = -cell.y;
        furthestChosenDepth=Mathf.Max(furthestChosenDepth,depth);
        if (TrySelectTunnelPool(cell, out int tunnelPool)) return tunnelPool;
        // Regular terrain retains a soft vertical lane every five columns.
        // Increasing the brown density can never create an all-brown barrier.
        var phase = GetTerrainPhaseAt(CellToWorld(cell));
        int column = ((cell.x % 5) + 5) % 5;
        bool safeLane = column == 0;
        int original = RollPool(cell, depth, phase, safeLane);
        if (safeLane || depth <= 10 || phase != TerrainPhase.Ordinary || !FormationRock(original) ||
            economy?.Inventory == null) return original;

        // Between two easy lanes, pair columns 1↔2 and 3↔4. Move the featured
        // material toward the same seam on both sides. Each pair keeps its exact
        // rock counts, even when streamed in reverse or revisited after unloading.
        int band = Formation == MineFormation.SoftSeams ? 8 : Formation == MineFormation.CrystalVeins ? 5 : 3;
        uint hash = HashCell(new Vector2Int(cell.x - column, depth / band), (uint)runTunnelSeed ^ 0x7AAA25B3u);
        bool inner = column == 2 || column == 3;
        bool preferred = inner == ((hash & 3u) != 0u);
        int featured = MineForecast.RockId(Formation);
        if ((pools[original].TypeId == featured) == preferred) return original;
        var sibling = cell + ((column & 1) == 1 ? Vector2Int.right : Vector2Int.left);
        int alternative = RollPool(sibling, depth, phase, false);
        if (!FormationRock(alternative) || (pools[alternative].TypeId == featured) != preferred) return original;
        return alternative;
    }

    private bool FormationRock(int index) =>
        index >= 0 && pools[index].TypeId is 1 or 2 or 3 or 9 && !pools[index].IsDashPanel;

    private int RollPool(Vector2Int cell, int depth, TerrainPhase phase, bool safeLane)
    {
        float totalWeight = 0f;
        foreach (var pool in pools)
            if (AllowedInPhase(pool, phase, safeLane) &&
                pool.EnabledForRun && depth >= pool.MinimumDepth && (pool.MaximumDepth == 0 || depth <= pool.MaximumDepth))
                totalWeight += EffectiveWeight(pool,depth);
        if (totalWeight <= 0f) return -1;
        uint hash = HashCell(cell, 0);
        float choice = (hash & 0x00FFFFFFu) * (1f / 16777216f) * totalWeight;
        int lastEligible = -1;
        for (int i = 0; i < pools.Length; i++)
        {
            RockPool pool = pools[i];
            if (!AllowedInPhase(pool, phase, safeLane)) continue;
            if (!pool.EnabledForRun || depth < pool.MinimumDepth || (pool.MaximumDepth > 0 && depth > pool.MaximumDepth)) continue;
            lastEligible = i;
            choice -= EffectiveWeight(pool,depth);
            if (choice < 0f) return i;
        }
        return lastEligible;
    }

    private static bool AllowedInPhase(RockPool pool, TerrainPhase phase, bool safeLane)
    {
        if (safeLane && pool.MaxHealth > 1) return false;
        if (phase == TerrainPhase.RichDeposit || phase == TerrainPhase.FreeRun)
        {
            // Keep equipped special rocks at their authored health and reward
            // values. Only dense clay and five-hit red boulders are excluded.
            if (pool.TypeId == 9 || pool.TypeId == 3) return false;
            if (phase == TerrainPhase.RichDeposit && (pool.TypeId == 2 || pool.IsDashPanel)) return false;
        }
        return true;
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
        brownFullDensityDepth = Mathf.Max(1f, brownFullDensityDepth);
        brownMaximumWeightMultiplier = Mathf.Max(1f, brownMaximumWeightMultiplier);
        firstTunnelDepth = Mathf.Max(0f, firstTunnelDepth);
        tunnelSpacing = Mathf.Max(1f, tunnelSpacing);
        maximumTunnelSpacing = Mathf.Max(tunnelSpacing, maximumTunnelSpacing);
        tunnelScreens = Mathf.Max(1f, tunnelScreens);
        experienceScreens = Mathf.Max(1f, experienceScreens);
        experienceDensity = Mathf.Clamp01(experienceDensity);
        freeRunScreens = Mathf.Max(1f, freeRunScreens);
    }
}
