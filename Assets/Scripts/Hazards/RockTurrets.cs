using System.Collections.Generic;
using UnityEngine;
using FeedbackArt = RunItemFeedback.Art;

/// <summary>Streams turret attachments on rock cells and advances their attacks in game time.</summary>
[DefaultExecutionOrder(120), DisallowMultipleComponent, RequireComponent(typeof(RockGridSpawner))]
public sealed partial class RockTurrets : MonoBehaviour
{
    // These values are recorded in the player's encounter history.
    internal enum Kind { Beacon = 0, Rifle = 1, Slime = 2, Compressor = 3, Arc = 4, Barricade = 5 }
    private enum Phase { Idle, Warning, Active }
    private const int TurretLimit = 32;
    private const int DestroyedLimit = 1024;
    private const int ScanRadius = 3;
    private const int ArcSpan = 3;
    private const float RifleRange = 6f;
    private const int ReinforcementLimit = 2;
    private const int ResinRange = 5;
    private const float ResinStepTime = .12f;
    private const float ResinSplashTime = .25f;
    private const float ResinDuration = ResinRange * ResinStepTime + ResinSplashTime;
    // Seconds for one full mechanical stroke, in Kind order.
    private static readonly float[] IdlePeriods = { 1.8f, 2.8f, 1.45f, .52f, 1.15f, 2.1f };
    private static readonly Vector2Int[] Directions = { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };
    private static readonly Vector2Int[] ResinDirections =
    {
        new(-1,-1), new(1,-1), new(-1,1), new(1,1)
    };
    private static readonly Color32[] Tints =
    {
        new(207,104,255,255), new(255,87,74,255), new(177,83,238,255),
        new(226,247,252,255), new(83,224,255,255), new(255,196,84,255)
    };

    [SerializeField] private PlayerSystem player;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private Sprite[] bodies;
    [SerializeField] private Sprite[] cycleBodies, engagedBodies;
    [SerializeField] private Sprite rifleHead, signalSprite, shutterSprite;
    [SerializeField, Range(0,100)] private int chancePercent = 9;
    [SerializeField, Tooltip("One depth per turret type. The forecast gets the first depth; the rest are shuffled.")]
    private int[] unlockDepths = { 1000, 3000, 4500, 6500, 7500, 8500 };
    [SerializeField, Min(1)] private float scanInterval = 6f;

    private sealed class Turret
    {
        public Kind Type;
        public Vector2Int Cell, Other, Direction, ArmorA;
        public Vector2Int? ArmorB;
        public Vector2 Aim;
        public float Remaining, IdleOffset;
        public Phase Phase;
        public bool Applied;
        public Vector2Int? Deposit;
        public int WallSide;
        public readonly SpriteRenderer[] Parts = new SpriteRenderer[4];
        public SpriteRenderer[] Marks = new SpriteRenderer[1 + 1 + 4 * (ResinRange + 2)];
    }

    private struct Shot
    {
        public SpriteRenderer View;
        public Vector2 Position, End;
        public Vector2Int Origin;
        public bool Active;
    }

    private sealed class Reinforcement
    {
        public Vector2Int Cell, Source, From;
        public float PlacedAt;
        public bool Intact = true;
        public SpriteRenderer View;
    }

    private readonly List<Turret> active = new(TurretLimit);
    private readonly HashSet<Kind> visibleKindsThisRun = new();
    private readonly List<Vector2Int> rifleWarningCells = new(12);
    private readonly Stack<Turret> pool = new(TurretLimit);
    private readonly Dictionary<Vector2Int, Turret> occupants = new(TurretLimit * 2);
    private readonly Dictionary<Vector2Int, Reinforcement> reinforcedRocks = new();
    private readonly Dictionary<Vector2Int, List<Reinforcement>> reinforcementBySource = new();
    private readonly List<Reinforcement> visibleReinforcement = new();
    private readonly Stack<SpriteRenderer> reinforcementViews = new();
    private readonly HashSet<Vector2Int> destroyed = new();
    private readonly Queue<Vector2Int> destroyedOrder = new();
    private readonly Shot[] hostileShots = new Shot[12];
    private Shot friendlyShot;
    private Turret friendlyTarget;
    private Vector2Int friendlyCell;
    private bool friendlyMine;
    private SpriteRenderer storedRound, signal;
    private Vector2 signalOrigin, previousPlayer, currentPlayer;
    private float scanAt, clock, signalElapsed, signalDuration;
    private int ammo;
    private int[] runUnlockDepths;
    private Kind? runStarter;
    private uint placementSeed;
    private Sprite pixel;
    private Sprite targetCorners, resinSpit, resinSplash;
    private RockGridSpawner grid;
    private RockMines mines;
    private PlayerMovement movement;
    private PlayerPursuitStatus statuses;
    private PlayerRockEffects rewards;
    private ChazerController roller;
    private GameAudio sounds;
    internal int Ammo => ammo;
    internal bool Occupies(Vector2Int cell) => occupants.ContainsKey(cell) || GuardedPrize(cell);
    internal int ReinforcementHealth(Vector2Int cell) =>
        reinforcedRocks.TryGetValue(cell, out var armor) && armor.Intact ? 1 : 0;

    internal bool TryForecast(RockProgression profile, out Kind kind, out int depth, out Sprite sprite)
    {
        kind = default;
        depth = 0;
        sprite = null;
        int count = Mathf.Min(Tints.Length, Mathf.Min(bodies?.Length ?? 0, unlockDepths?.Length ?? 0));
        if (!isActiveAndEnabled || chancePercent <= 0 || count == 0) return false;
        int last = Mathf.Clamp(profile?.LastStartingTurret ?? -1, -1, count - 1);
        int first = -1;
        for (int step = 1; step <= count; step++)
        {
            int index = (last + step) % count;
            if (bodies[index] == null) continue;
            if (first < 0) first = index;
            if (profile?.HasEncounteredTurret((Kind)index) == true) continue;
            first = index;
            break;
        }
        if (first < 0) return false;
        kind = (Kind)first;
        sprite = bodies[first];
        depth = unlockDepths[0];
        foreach (int threshold in unlockDepths) depth = Mathf.Min(threshold, depth);
        return true;
    }

    internal static string DisplayName(Kind kind) => kind switch
    {
        Kind.Beacon => DrillLanguage.Choose("Маячная турель", "Beacon turret"),
        Kind.Rifle => DrillLanguage.Choose("Винтовочная", "Rifle turret"),
        Kind.Slime => DrillLanguage.Choose("Смоляная", "Resin turret"),
        Kind.Compressor => DrillLanguage.Choose("Компрессор", "Compressor"),
        Kind.Arc => DrillLanguage.Choose("Дуговая катушка", "Arc coil"),
        Kind.Barricade => DrillLanguage.Choose("Баррикадная", "Barricade turret"),
        _ => ""
    };

    private void Awake()
    {
        grid = GetComponent<RockGridSpawner>();
        mines = GetComponent<RockMines>();
        if (worldCamera == null) worldCamera = Camera.main;
        if (player == null) player = FindFirstObjectByType<PlayerSystem>();
        if (player != null)
        {
            movement = player.GetComponent<PlayerMovement>();
            statuses = player.GetComponent<PlayerPursuitStatus>();
            rewards = player.GetComponent<PlayerRockEffects>();
        }
        roller = FindFirstObjectByType<ChazerController>();
        sounds = FindFirstObjectByType<GameAudio>();
        targetCorners = Resources.Load<Sprite>("Effects/TargetCorners");
        resinSpit = Resources.Load<Sprite>("Effects/ResinSpit");
        resinSplash = Resources.Load<Sprite>("Effects/ResinSplash");
        var texture = Texture2D.whiteTexture;
        pixel = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f,
            texture.width, 0, SpriteMeshType.FullRect);
    }

    private void OnEnable() { if (player != null) player.RunPhaseChanged += OnPhaseChanged; }
    private void OnDisable()
    {
        if (player != null) player.RunPhaseChanged -= OnPhaseChanged;
        ResetLiveState();
    }
    private void OnDestroy() { if (pixel != null) Destroy(pixel); }

    private void OnPhaseChanged(RunPhase phase)
    {
        if (phase == RunPhase.Starting)
        {
            runUnlockDepths = null;
            runStarter = null;
            visibleKindsThisRun.Clear();
            ClearSectors();
            if (TryForecast(player.Progression, out var starter, out _, out _))
            {
                runStarter = starter;
                player.Progression?.RecordStartingTurret(starter);
            }
            destroyed.Clear();
            destroyedOrder.Clear();
        }
        if (phase != RunPhase.Playing) ResetLiveState();
    }

    private void ResetLiveState()
    {
        while (active.Count > 0) Release(active[active.Count - 1]);
        while (visibleReinforcement.Count > 0) HideReinforcement(visibleReinforcement[visibleReinforcement.Count - 1]);
        reinforcedRocks.Clear();
        reinforcementBySource.Clear();
        for (int i = 0; i < hostileShots.Length; i++) HideShot(ref hostileShots[i]);
        HideShot(ref friendlyShot);
        friendlyTarget = null;
        if (storedRound != null) storedRound.enabled = false;
        if (signal != null) signal.enabled = false;
        ClearPerkBursts();
        scanAt = clock = signalDuration = 0f;
        ammo = 0;
    }

    private bool Playing => player != null && movement != null && player.IsPlaying && !player.IsDead && !player.IsHubLaunching;
    private float CellWidth => grid.CellSize.x;
    private Vector2 World(Vector2Int cell) => grid.WorldAt(cell);

    private void LateUpdate()
    {
        if (!Playing || worldCamera == null || Time.timeScale <= 0f || Time.deltaTime <= 0f) return;
        float deltaTime = Time.deltaTime;
        previousPlayer = clock == 0f ? movement.ProgressPosition : currentPlayer;
        currentPlayer = movement.ProgressPosition;
        clock += deltaTime;
        if (clock >= scanAt)
        {
            scanAt = clock + .16f;
            RefreshTurrets();
        }

        for (int i = active.Count - 1; i >= 0 && Playing; i--) AdvanceTurret(active[i], deltaTime);
        foreach (var armor in visibleReinforcement) RenderReinforcement(armor);
        for (int i = 0; i < hostileShots.Length && Playing; i++) AdvanceHostile(ref hostileShots[i], deltaTime);
        if (!Playing) return;
        AdvanceAmmo(deltaTime);
        RenderSignal(deltaTime);
        RenderPerkBursts(deltaTime);
    }

    private void RefreshTurrets()
    {
        if (unlockDepths == null || unlockDepths.Length == 0) return;
        if (runUnlockDepths == null)
            ConfigureRun(Random.Range(0, int.MaxValue));
        var playerCell = grid.CellAt(movement.ProgressPosition);
        int width = Mathf.Clamp(Mathf.CeilToInt(worldCamera.orthographicSize * worldCamera.aspect / CellWidth), 2, 20);
        int height = Mathf.Clamp(Mathf.CeilToInt(worldCamera.orthographicSize / grid.CellSize.y), 2, 20);
        var center = grid.CellAt(worldCamera.transform.position);
        var window = new RectInt(center.x - width - 2, center.y - height - 2, width * 2 + 5, height * 2 + 5);
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var turret = active[i];
            if (!window.Contains(turret.Cell) || !grid.IsVisibleRock(turret.Cell) ||
                (turret.Type == Kind.Arc && !grid.IsVisibleRock(turret.Other)))
                Release(turret);
        }
        for (int i = visibleReinforcement.Count - 1; i >= 0; i--)
        {
            var armor = visibleReinforcement[i];
            if (!window.Contains(armor.Cell) || !grid.IsVisibleRock(armor.Cell)) HideReinforcement(armor);
        }
        bool formations = CanFormSectors();
        if (chancePercent > 0 && !grid.InTunnelChase)
        {
            if (runStarter is Kind starter && !visibleKindsThisRun.Contains(starter) &&
                player.MaximumDepth >= runUnlockDepths[(int)starter] && active.Count < ActiveLimit)
                PlaceStarter(starter, playerCell, window);
            if (formations) RefreshSectors(playerCell, center, width, height);
        }
        int singleLimit = SingleLimit;
        for (int y = window.yMax - 1; y >= window.yMin; y--)
        for (int x = window.xMin; x < window.xMax; x++)
        {
            var cell = new Vector2Int(x, y);
            if (reinforcedRocks.TryGetValue(cell, out var armor) && armor.View == null && grid.IsVisibleRock(cell))
                ShowReinforcement(armor);
            if (active.Count >= singleLimit || grid.InTunnelChase || (formations && InFormationRow(cell.y))) continue;
            uint hash = Hash(cell);
            if (hash % 100 >= chancePercent) continue;
            var type = (Kind)((hash >> 11) % (uint)Tints.Length);
            TrySpawn(type, cell, playerCell, hash);
        }
    }

    private void PlaceStarter(Kind starter, Vector2Int playerCell, RectInt window)
    {
        foreach (var turret in active)
            if (turret.Type == starter && OnScreen(turret.Cell)) return;
        // Prefer terrain ahead of the drill. Tunnel and deposit cells keep their existing rules.
        for (int y = Mathf.Min(window.yMax - 1, playerCell.y - 2); y >= window.yMin; y--)
        for (int x = window.xMin; x < window.xMax; x++)
        {
            var cell = new Vector2Int(x, y);
            if (!OnScreen(cell) || starter == Kind.Arc && !OnScreen(cell + Vector2Int.right * ArcSpan)) continue;
            if (TrySpawn(starter, cell, playerCell, Hash(cell))) return;
        }
    }

    private bool OnScreen(Vector2Int cell)
    {
        Vector3 point = worldCamera.WorldToViewportPoint(grid.WorldAt(cell));
        return point.z > 0 && point.x >= .03f && point.x <= .97f && point.y >= .03f && point.y <= .97f;
    }

    private bool TrySpawn(Kind type, Vector2Int cell, Vector2Int playerCell, uint hash)
    {
        int index = (int)type;
        if (index >= runUnlockDepths.Length || player.MaximumDepth < runUnlockDepths[index] ||
            bodies == null || index >= bodies.Length || bodies[index] == null || !HostAvailable(cell)) return false;
        var other = cell + Vector2Int.right * ArcSpan;
        if (type == Kind.Arc && !HostAvailable(other)) return false;
        var turret = pool.Count > 0 ? pool.Pop() : new Turret();
        turret.Type = type;
        turret.Cell = cell;
        turret.Other = other;
        turret.Phase = Phase.Idle;
        turret.WallSide = 0;
        turret.Deposit = null;
        turret.Applied = false;
        turret.ArmorB = null;
        turret.IdleOffset = (hash % 101) * .047f;
        turret.Remaining = 1.2f + turret.IdleOffset * .65f;
        turret.Aim = World(playerCell) - World(cell);
        turret.Direction = AimCardinal(turret.Aim);
        if (turret.Aim == Vector2.zero) turret.Aim = Vector2.down;
        active.Add(turret);
        occupants.Add(cell, turret);
        if (type == Kind.Arc) occupants.Add(other, turret);
        return true;
    }

    private bool HostAvailable(Vector2Int cell)
    {
        if (cell.x % 5 == 0 || destroyed.Contains(cell) || Occupies(cell) || grid.IsEncounterReserved(cell) ||
            reinforcedRocks.ContainsKey(cell) || grid.ExitIsSealed(cell) || !grid.IsEncounterRock(cell))
            return false;
        return mines == null || mines.KindAt(grid.WorldAt(cell)) == RockMineKind.None;
    }

    private void ConfigureRun(int seed)
    {
        placementSeed = (uint)seed;
        ClearSectors();
        var random = new System.Random(seed);
        runUnlockDepths = (int[])unlockDepths.Clone();
        for (int i = runUnlockDepths.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (runUnlockDepths[i], runUnlockDepths[j]) = (runUnlockDepths[j], runUnlockDepths[i]);
        }
        if (runStarter is Kind starter)
        {
            int first = 0;
            for (int i = 1; i < runUnlockDepths.Length; i++)
                if (runUnlockDepths[i] < runUnlockDepths[first]) first = i;
            int index = (int)starter;
            (runUnlockDepths[first], runUnlockDepths[index]) = (runUnlockDepths[index], runUnlockDepths[first]);
        }
    }

    private uint Hash(Vector2Int cell)
    {
        unchecked
        {
            uint h = (uint)cell.x * 0x9E3779B9u ^ (uint)cell.y * 0x85EBCA77u ^ 0xA35053BDu ^ placementSeed;
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            return h ^ (h >> 16);
        }
    }

    private void AdvanceTurret(Turret turret, float deltaTime)
    {
        if (!visibleKindsThisRun.Contains(turret.Type) && OnScreen(turret.Cell))
        {
            visibleKindsThisRun.Add(turret.Type);
            player.Progression?.RecordTurretEncounter(turret.Type);
        }
        turret.Remaining -= deltaTime;
        if (turret.Phase == Phase.Active) ApplyActiveAttack(turret, deltaTime);
        if (!Playing) return;
        if (turret.Phase == Phase.Warning && turret.Type == Kind.Rifle && turret.Remaining > 1f)
            turret.Aim = currentPlayer - World(turret.Cell);

        if (turret.Remaining <= 0f)
        {
            switch (turret.Phase)
            {
                case Phase.Idle:
                    StartWarning(turret);
                    break;
                case Phase.Warning:
                    Strike(turret);
                    if (Playing) ApplyActiveAttack(turret, 0f);
                    break;
                case Phase.Active:
                    turret.Phase = Phase.Idle;
                    turret.Remaining = turret.Type == Kind.Beacon ? Mathf.Max(.1f, scanInterval - 1.12f) : 3.2f;
                    break;
            }
        }
        if (Playing) Render(turret);
    }

    private void ApplyActiveAttack(Turret turret, float deltaTime)
    {
        if (turret.Applied) return;
        if (turret.Type == Kind.Arc && InArc(turret))
        {
            turret.Applied = true;
            player.TakeDamage(1);
        }
        else if (turret.Type == Kind.Slime && CrossedResin(turret, deltaTime))
        {
            turret.Applied = true;
            statuses?.ApplyRocket(KatokBonusKind.Slime, 1);
        }
    }

    private bool CrossedResin(Turret turret, float deltaTime)
    {
        float age = ResinDuration - turret.Remaining;
        if (CrossedWetCell(turret.Cell, 0f)) return true;
        for (int step = 1; step <= ResinRange; step++)
        {
            float arrival = step * ResinStepTime;
            if (age < arrival) break;
            foreach (var direction in ResinDirections)
                if (CrossedWetCell(turret.Cell + direction * step, arrival)) return true;
        }
        return false;

        bool CrossedWetCell(Vector2Int cell, float arrival)
        {
            float frameStart = age - deltaTime;
            if (frameStart > arrival + ResinSplashTime) return false;
            if (deltaTime <= 0f) return grid.CellAt(currentPlayer) == cell;
            // Only sweep the portion of the drill's motion for which this splash was live.
            Vector2 start = Vector2.Lerp(previousPlayer, currentPlayer, (arrival - frameStart) / deltaTime);
            Vector2 end = Vector2.Lerp(previousPlayer, currentPlayer, (arrival + ResinSplashTime - frameStart) / deltaTime);
            var bounds = new Bounds(World(cell), new Vector3(grid.CellSize.x, grid.CellSize.y, 1f));
            if (bounds.Contains(start) || bounds.Contains(end)) return true;
            Vector2 motion = end - start;
            return motion.sqrMagnitude > .000001f && bounds.IntersectRay(new Ray(start, motion), out float hit)
                && hit * hit <= motion.sqrMagnitude;
        }
    }

    private void StartWarning(Turret turret)
    {
        Vector2 origin = World(turret.Cell);
        turret.Remaining = .5f;
        if (grid.InTunnelChase || !CanTelegraph(turret)) return;
        float distance = Vector2.Distance(origin, currentPlayer);
        Vector3 viewport = worldCamera.WorldToViewportPoint(grid.WorldAt(turret.Cell));
        Vector2Int offset = grid.CellAt(currentPlayer) - turret.Cell;
        bool onResinRay = turret.Type == Kind.Slime && Mathf.Abs(offset.x) == Mathf.Abs(offset.y) && Mathf.Abs(offset.x) <= ResinRange;
        if ((distance > CellWidth * 6f && !onResinRay) || viewport.z <= 0f ||
            viewport.x < .03f || viewport.x > .97f || viewport.y < .03f || viewport.y > .97f) return;
        turret.Aim = (currentPlayer - origin).normalized;
        if (turret.Aim == Vector2.zero) turret.Aim = Vector2.down;
        turret.Direction = AimCardinal(turret.Aim);
        if (turret.Type == Kind.Rifle && TraceRifle(origin, currentPlayer, turret.Cell) != currentPlayer) return;
        if (turret.Type == Kind.Barricade && !ChooseArmorTargets(turret)) return;
        if (turret.Type == Kind.Arc)
        {
            Vector3 far = worldCamera.WorldToViewportPoint(grid.WorldAt(turret.Other));
            if (far.x > .98f || !CanArcSpan(turret)) return;
        }
        turret.Phase = Phase.Warning;
        turret.Remaining = WarningDuration(turret.Type);
        if (turret.Type == Kind.Rifle) player.ObserveDiary(DiaryEntryId.Rifle);
    }

    private void Strike(Turret turret)
    {
        turret.Phase = Phase.Active;
        turret.Applied = false;
        turret.Remaining = .32f;
        var playerCell = grid.CellAt((Vector3)currentPlayer);
        Vector2Int offset = playerCell - turret.Cell;
        switch (turret.Type)
        {
            case Kind.Slime:
                turret.Remaining = ResinDuration;
                break;
            case Kind.Beacon:
                if (offset.y == 0 && Mathf.Abs(offset.x) <= ScanRadius &&
                    statuses != null && statuses.ApplyRocket(KatokBonusKind.Mark, 1))
                    StartSignal(World(turret.Cell));
                break;
            case Kind.Rifle:
                LaunchHostile(turret);
                break;
            case Kind.Compressor:
                for (int distance = 1; distance <= 3; distance++)
                {
                    if (!grid.IsCellOpen(grid.WorldAt(turret.Cell + turret.Direction * distance))) break;
                    if (offset == turret.Direction * distance && !player.AbsorbHostileEffect())
                        movement.PushFromTurret(turret.Direction);
                }
                break;
            case Kind.Arc:
                turret.Remaining = .65f;
                break;
            case Kind.Barricade:
                PlaceReinforcement(turret.Cell, turret.ArmorA, turret.Cell);
                if (turret.ArmorB is Vector2Int second) PlaceReinforcement(turret.Cell, second, turret.ArmorA);
                break;
        }
    }

    private static Vector2Int AimCardinal(Vector2 aim)
    {
        if (Mathf.Abs(aim.x) > Mathf.Abs(aim.y))
            return aim.x < 0f ? Vector2Int.left : Vector2Int.right;
        return aim.y > 0f ? Vector2Int.up : Vector2Int.down;
    }

    private bool InArc(Turret turret)
    {
        var position = grid.CellAt((Vector3)currentPlayer);
        return position.y == turret.Cell.y && position.x > turret.Cell.x && position.x < turret.Other.x &&
            CanArcSpan(turret);
    }

    private bool CanArcSpan(Turret turret) =>
        grid.IsCellOpen(grid.WorldAt(turret.Cell + Vector2Int.right)) &&
        grid.IsCellOpen(grid.WorldAt(turret.Other + Vector2Int.left));

    private bool ChooseArmorTargets(Turret turret)
    {
        int placed = reinforcementBySource.TryGetValue(turret.Cell, out var armor) ? armor.Count : 0;
        if (placed >= ReinforcementLimit) return false;
        for (int i = -1; i < Directions.Length; i++)
        {
            var direction = i < 0 ? turret.Direction : Directions[i];
            var first = turret.Cell + direction;
            if (!CanReinforce(first)) continue;
            turret.ArmorA = first;
            turret.ArmorB = null;
            if (placed + 1 == ReinforcementLimit) return true;
            foreach (var next in Directions)
            {
                var second = first + next;
                if (second == turret.Cell || !CanReinforce(second)) continue;
                turret.ArmorB = second;
                break;
            }
            return true;
        }
        return false;
    }

    private bool CanReinforce(Vector2Int cell) =>
        cell.x % 5 != 0 && !reinforcedRocks.ContainsKey(cell) && grid.IsEncounterRock(cell)
        && !grid.IsEncounterReserved(cell) && !grid.ExitIsSealed(cell) && !GuardedPrize(cell);

    private void PlaceReinforcement(Vector2Int source, Vector2Int cell, Vector2Int from)
    {
        if (!CanReinforce(cell)) return;
        if (!reinforcementBySource.TryGetValue(source, out var placements))
        {
            placements = new List<Reinforcement>(ReinforcementLimit);
            reinforcementBySource.Add(source, placements);
        }
        if (placements.Count >= ReinforcementLimit) return;
        var armor = new Reinforcement { Cell = cell, Source = source, From = from, PlacedAt = clock };
        placements.Add(armor);
        reinforcedRocks.Add(cell, armor);
        ShowReinforcement(armor);
        player.ObserveDiary(DiaryEntryId.Reinforcement);
    }

    internal bool ConsumeReinforcement(Vector2Int cell)
    {
        if (!reinforcedRocks.TryGetValue(cell, out var armor) || !armor.Intact) return false;
        armor.Intact = false;
        grid.PlayGroundPulse(grid.WorldAt(cell));
        return true;
    }

    private void RemoveReinforcement(Vector2Int cell)
    {
        if (!reinforcedRocks.Remove(cell, out var armor)) return;
        HideReinforcement(armor);
        var placements = reinforcementBySource[armor.Source];
        placements.Remove(armor);
        if (placements.Count == 0) reinforcementBySource.Remove(armor.Source);
    }

    private void ClearReinforcement(Vector2Int source)
    {
        if (!reinforcementBySource.TryGetValue(source, out var placements)) return;
        while (placements.Count > 0)
        {
            var armor = placements[placements.Count - 1];
            if (armor.View != null) grid.PlayGroundPulse(grid.WorldAt(armor.Cell));
            RemoveReinforcement(armor.Cell);
        }
    }

    internal void OnHostRemoved(Vector2Int cell, bool byPlayer)
    {
        RemoveReinforcement(cell);
        if (occupants.TryGetValue(cell, out var turret)) DestroyTurret(turret, cell, byPlayer);
        else ClearReinforcement(cell);
    }

    private void DestroyTurret(Turret turret, Vector2Int hitCell, bool byPlayer)
    {
        RememberDestroyed(turret.Cell);
        ClearReinforcement(turret.Cell);
        if (turret.Type == Kind.Arc) RememberDestroyed(turret.Other);
        if (friendlyTarget == turret) friendlyTarget = null;
        var type = turret.Type;
        grid.PlayExplosion(grid.WorldAt(hitCell));
        sounds?.PlayTurretBlast(grid.WorldAt(hitCell));
        Release(turret);
        if (byPlayer && player != null && !player.IsDead)
            GrantPerk(type, hitCell);
    }

    private void RememberDestroyed(Vector2Int cell)
    {
        if (destroyed.Add(cell)) destroyedOrder.Enqueue(cell);
        while (destroyedOrder.Count > DestroyedLimit) destroyed.Remove(destroyedOrder.Dequeue());
    }

    private void Release(Turret turret)
    {
        occupants.Remove(turret.Cell);
        if (turret.Type == Kind.Arc) occupants.Remove(turret.Other);
        foreach (var sprite in turret.Parts) if (sprite != null) sprite.enabled = false;
        foreach (var sprite in turret.Marks) if (sprite != null) sprite.enabled = false;
        if (friendlyTarget == turret) friendlyTarget = null;
        active.Remove(turret);
        pool.Push(turret);
    }

    private static float WarningDuration(Kind kind) => kind == Kind.Rifle ? 2f : .8f;

    private Vector2 TraceRifle(Vector2 from, Vector2 to, Vector2Int origin)
        => TraceRifle(from, to, origin, to - from, null);

    private Vector2 TraceRifle(Vector2 from, Vector2 to, Vector2Int origin, Vector2 direction,
        List<Vector2Int> crossedCells)
    {
        var cell = grid.CellAt((Vector3)from);
        crossedCells?.Clear();
        crossedCells?.Add(cell);
        var end = grid.CellAt((Vector3)to);
        Vector2 size = grid.CellSize;
        int x = direction.x < 0f ? -1 : 1;
        int y = direction.y < 0f ? -1 : 1;
        Vector2 center = World(cell);
        float deltaX = direction.x == 0f ? float.PositiveInfinity : size.x / Mathf.Abs(direction.x);
        float deltaY = direction.y == 0f ? float.PositiveInfinity : size.y / Mathf.Abs(direction.y);
        float crossingX = direction.x == 0f ? float.PositiveInfinity : ((center.x - from.x) + x * size.x * .5f) / direction.x;
        float crossingY = direction.y == 0f ? float.PositiveInfinity : ((center.y - from.y) + y * size.y * .5f) / direction.y;
        while (cell != end)
        {
            float nextX = cell.x == end.x ? float.PositiveInfinity : crossingX;
            float nextY = cell.y == end.y ? float.PositiveInfinity : crossingY;
            float crossing = Mathf.Min(nextX, nextY);
            if (crossing > 1f) break;
            // A corner belongs to the diagonal path even when the two divisions round differently.
            if (Mathf.Approximately(crossing, nextX)) { cell.x += x; crossingX += deltaX; }
            if (Mathf.Approximately(crossing, nextY)) { cell.y += y; crossingY += deltaY; }
            // Reinforced rock is still terrain and does not obstruct the rifle.
            if (cell != origin && grid.ExitIsSealed(cell))
                return from + direction * Mathf.Max(0f, crossing - .001f);
            crossedCells?.Add(cell);
        }
        return to;
    }

    private Vector2 RifleEnd(Turret turret, List<Vector2Int> crossedCells = null)
    {
        Vector2 origin = World(turret.Cell);
        Vector2 travel = turret.Aim.normalized * (CellWidth * RifleRange);
        return TraceRifle(origin, origin + travel, turret.Cell, travel, crossedCells);
    }

    private void LaunchHostile(Turret turret)
    {
        Vector2 start = World(turret.Cell), end = RifleEnd(turret);
        if ((end - start).sqrMagnitude <= .01f) return;
        for (int i = 0; i < hostileShots.Length; i++)
        {
            if (hostileShots[i].Active) continue;
            ref Shot shot = ref hostileShots[i];
            if (shot.View == null) shot.View = MakeSprite("Turret rifle shot", 86);
            shot.Position = start;
            shot.End = end;
            shot.Origin = turret.Cell;
            shot.Active = true;
            sounds?.PlayTurretShot(grid.WorldAt(turret.Cell));
            return;
        }
    }

    private void AdvanceHostile(ref Shot shot, float deltaTime)
    {
        if (!shot.Active) return;
        Vector2 desired = Vector2.MoveTowards(shot.Position, shot.End, CellWidth * RifleRange * deltaTime);
        Vector2 next = TraceRifle(shot.Position, desired, shot.Origin);
        Vector2 positionBefore = shot.Position - previousPlayer;
        Vector2 relativeStep = next - currentPlayer - positionBefore;
        float t = Mathf.Clamp01(-Vector2.Dot(positionBefore, relativeStep) / Mathf.Max(.0001f, relativeStep.sqrMagnitude));
        float radius = Mathf.Min(CellWidth, grid.CellSize.y) * .30f;
        if ((positionBefore + relativeStep * t).sqrMagnitude <= radius * radius)
        {
            HideShot(ref shot);
            player.TakeDamage(1);
            return;
        }
        shot.Position = next;
        if (next != desired || next == shot.End) HideShot(ref shot);
        else DrawLine(shot.View, shot.Position, shot.Position + (shot.End - shot.Position).normalized * CellWidth * .19f,
            CellWidth * .06f, new Color32(255,222,141,255));
    }

    private static void HideShot(ref Shot shot)
    {
        shot.Active = false;
        if (shot.View != null) shot.View.enabled = false;
    }

    private void AdvanceAmmo(float deltaTime)
    {
        if (friendlyShot.Active)
        {
            friendlyShot.Position = Vector2.MoveTowards(friendlyShot.Position, friendlyShot.End, CellWidth * 9f * deltaTime);
            if (friendlyShot.Position == friendlyShot.End)
            {
                HideShot(ref friendlyShot);
                if (friendlyTarget != null && occupants.TryGetValue(friendlyCell, out var victim) && victim == friendlyTarget)
                    DestroyTurret(victim, friendlyCell, true);
                else if (friendlyMine && mines != null && mines.Detonate(grid.WorldAt(friendlyCell)))
                    grid.PlayExplosion(grid.WorldAt(friendlyCell));
                friendlyTarget = null;
            }
            else DrawLine(friendlyShot.View, friendlyShot.Position,
                friendlyShot.Position + (friendlyShot.End - friendlyShot.Position).normalized * CellWidth * .20f,
                CellWidth * .07f, new Color32(144,246,255,255));
        }

        if (!friendlyShot.Active && ammo > 0)
        {
            var center = grid.CellAt((Vector3)currentPlayer);
            foreach (var direction in Directions)
            {
                var cell = center + direction;
                bool turret = occupants.TryGetValue(cell, out friendlyTarget);
                if (!turret && (mines == null || mines.KindAt(grid.WorldAt(cell)) == RockMineKind.None)) continue;
                ammo--;
                friendlyCell = cell;
                if (friendlyShot.View == null) friendlyShot.View = MakeSprite("Collected turret round", 90);
                friendlyShot.Position = currentPlayer;
                friendlyShot.End = World(cell);
                friendlyMine = !turret;
                friendlyShot.Active = true;
                break;
            }
        }

        if (ammo > 0)
        {
            if (storedRound == null) storedRound = MakeSprite("Stored turret round", 90);
            Vector2 point = currentPlayer + new Vector2(.42f, .37f + Mathf.Sin(clock * 8f) * .06f) * CellWidth;
            DrawLine(storedRound, point, point + Vector2.right * CellWidth * .17f, CellWidth * .07f, Color.cyan);
        }
        else if (storedRound != null) storedRound.enabled = false;
    }

    private void StartSignal(Vector2 origin)
    {
        if (roller == null) return;
        signalOrigin = origin;
        signalElapsed = 0f;
        signalDuration = Mathf.Clamp(Vector2.Distance(origin, roller.transform.position) / 35f, .25f, .9f);
    }

    private void RenderSignal(float deltaTime)
    {
        if (signalDuration <= 0f) return;
        signalElapsed += deltaTime;
        if (signalElapsed >= signalDuration || roller == null)
        {
            signalDuration = 0f;
            if (signal != null) signal.enabled = false;
            return;
        }
        if (signal == null) signal = MakeSprite("Turret signal to Roller", 90);
        Vector2 center = Vector2.Lerp(signalOrigin, roller.transform.position, signalElapsed / signalDuration);
        DrawSprite(signal, signalSprite != null ? signalSprite : pixel, center, Vector2.one * (CellWidth * .16f), Tints[0]);
    }

    private SpriteRenderer MakeSprite(string label, int order)
    {
        var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(transform, false);
        renderer.sortingOrder = order;
        renderer.enabled = false;
        return renderer;
    }

    private void ShowReinforcement(Reinforcement armor)
    {
        armor.View = reinforcementViews.Count > 0 ? reinforcementViews.Pop() : MakeSprite("Rock reinforcement", 80);
        visibleReinforcement.Add(armor);
        RenderReinforcement(armor);
    }

    private void HideReinforcement(Reinforcement armor)
    {
        if (armor.View == null) return;
        armor.View.enabled = false;
        reinforcementViews.Push(armor.View);
        armor.View = null;
        visibleReinforcement.Remove(armor);
    }

    private void RenderReinforcement(Reinforcement armor)
    {
        var sprite = shutterSprite != null ? shutterSprite : bodies[(int)Kind.Barricade];
        Vector2 center = World(armor.Cell);
        Vector2 feed = (center - World(armor.From)).normalized;
        float slide = Mathf.SmoothStep(0f, 1f, (clock - armor.PlacedAt) / .16f);
        float width = CellWidth * Mathf.Lerp(.38f, .92f, slide);
        var size = new Vector2(width, width * sprite.rect.height / sprite.rect.width);
        float angle = Mathf.Atan2(feed.y, feed.x) * Mathf.Rad2Deg + 90f;
        Vector2 position = center - feed * (CellWidth * .24f * (1f - slide));
        DrawSprite(armor.View, sprite, position, size, Color.white, angle);
    }

    private void Render(Turret turret)
    {
        Vector2 center = World(turret.Cell);
        Color tint = Tints[(int)turret.Type];
        bool warning = turret.Phase == Phase.Warning, attacking = turret.Phase == Phase.Active;
        float size = CellWidth;
        int markers = 0;
        int kind = (int)turret.Type;
        float duration = turret.Type == Kind.Arc ? .65f :
            turret.Type == Kind.Slime ? ResinDuration : .32f;
        float age = attacking ? Mathf.Max(0f, duration - turret.Remaining) : 0f;
        float stroke = attacking ? Mathf.Repeat(age * 5f + .5f, 1f) :
            Mathf.Repeat((clock + turret.IdleOffset) * (warning ? 2.4f : 1f) / IdlePeriods[kind], 1f);
        float phase = Mathf.Floor(stroke * 12f) / 12f;
        float idle = Mathf.Sin(phase * Mathf.PI * 2f);
        Sprite housing = bodies[kind];
        var frames = phase < .25f ? cycleBodies : phase >= .5f && phase < .75f ? engagedBodies : null;
        if (frames != null && kind < frames.Length && frames[kind] != null) housing = frames[kind];
        Vector2 mount = center;
        if (turret.WallSide != 0)
            mount = RenderOutcrop(turret, center, tint, ref markers);
        if (turret.Deposit is Vector2Int prize && grid.IsVisibleRock(prize))
        {
            var side = (Vector2)(turret.Cell - prize);
            Vector2 point = World(prize) + side * (.43f * size);
            float pulse = .5f + .5f * Mathf.Cos(clock * 5f);
            Color gold = Color.Lerp(new Color32(255,157,49,255), Color.white, .4f * pulse);
            for (int sign = -1; sign <= 1; sign += 2)
                DrawLine(Mark(), point + side * (.1f * size) + Vector2.up * (sign * .12f * size),
                    point - side * (.03f * size), .055f * size, gold);
        }
        Body(0, housing, mount, turret.WallSide == 0 ? .79f : .65f, 0f);

        switch (turret.Type)
        {
            case Kind.Beacon:
                var reader = mount + Vector2.right * idle * size * .12f;
                DrawLine(Mark(), reader - Vector2.up * size * .055f, reader + Vector2.up * size * .055f,
                    size * .048f, Color.Lerp(tint, Color.white, .45f));
                if (warning || attacking)
                    for (int x = -ScanRadius; x <= ScanRadius; x++) Tile(turret.Cell + Vector2Int.right * x);
                if (attacking)
                {
                    float travel = Mathf.Clamp01(1f - turret.Remaining / .32f);
                    Vector2 leading = Vector2.right * (ScanRadius * size * travel);
                    DrawLine(Mark(), center - leading, center + leading, grid.CellSize.y * .075f, tint);
                    for (int sign = -1; sign <= 1; sign += 2)
                        Effect(FeedbackArt.Signal, travel, center + sign * leading, .56f, -90f * sign);
                }
                break;
            case Kind.Rifle:
                Vector2 direction = turret.Aim.normalized;
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                if (!warning && !attacking) angle += idle * 29f;
                float recoil = attacking ? Mathf.Clamp01((turret.Remaining - .16f) / .16f) * .10f : 0f;
                if (rifleHead != null)
                    Body(1, rifleHead, mount + (Vector2)(Quaternion.Euler(0, 0, angle) * Vector3.right) * (size * (.14f - recoil)), .69f, angle);
                if (warning)
                {
                    Vector2 end = RifleEnd(turret, rifleWarningCells);
                    foreach (var cell in rifleWarningCells) Tile(cell);
                    bool locked = turret.Remaining <= 1f;
                    DrawLine(Mark(), center, end, size * (locked ? .032f : .016f), tint);
                    Spark(end, locked ? .10f : .06f);
                }
                else if (attacking)
                {
                    if (age < .14f)
                        Effect(FeedbackArt.Blast, age / .14f, center + direction * size * (.54f + age), .62f, angle);
                    var side = Vector2.Perpendicular(direction);
                    Vector2 casing = center + (side * (.2f + age) - direction * age * .45f) * size;
                    DrawLine(Mark(), casing, casing + (direction * Mathf.Cos(age * 20f) + side * Mathf.Sin(age * 20f)) * size * .09f,
                        size * .037f, new Color32(255, 190, 94, 255));
                }
                break;
            case Kind.Slime:
                Spark(mount + new Vector2(idle * .08f, -.10f + phase * .22f) * size, .035f + phase * .045f);
                if (warning || attacking)
                {
                    if (warning) Tile(turret.Cell);
                    else Splash(center, age, 0f);
                    foreach (var ray in ResinDirections)
                    {
                        Vector2 stride = World(turret.Cell + ray) - center;
                        float spitAngle = Mathf.Atan2(stride.y, stride.x) * Mathf.Rad2Deg;
                        for (int step = 1; step <= ResinRange; step++)
                        {
                            var cell = turret.Cell + ray * step;
                            float sinceImpact = age - step * ResinStepTime;
                            if (warning || sinceImpact < 0f) Tile(cell);
                            else Splash(World(cell), sinceImpact, spitAngle + step * 90f);
                        }
                        if (attacking)
                        {
                            for (int bead = 0; bead < 2; bead++)
                            {
                                float distance = (age - bead * .048f) / ResinStepTime;
                                if (distance < 0f || distance >= ResinRange) continue;
                                distance = Mathf.Max(distance, .28f + distance * .72f);
                                Vector2 point = center + stride * distance;
                                float bulge = Mathf.Sin(Mathf.Repeat(distance, 1f) * Mathf.PI);
                                point.y += size * .08f * bulge;
                                Vector2 shape = new Vector2(.63f + bulge * .09f, .32f - bulge * .04f);
                                DrawSprite(Mark(), resinSpit, point, shape * size * (bead == 0 ? 1f : .65f), Color.white, spitAngle);
                            }
                        }
                    }
                }
                break;
            case Kind.Compressor:
                float facing = Mathf.Atan2(turret.Direction.y, turret.Direction.x) * Mathf.Rad2Deg;
                var bounce = attacking ? -(Vector2)turret.Direction * (size * .12f * (1f - age / duration)) : Vector2.zero;
                Body(0, housing, mount + bounce, turret.WallSide == 0 ? .84f : .68f, facing);
                Spark(mount + (Vector2)(Quaternion.Euler(0, 0, facing) * new Vector3(-.12f, .13f + idle * .03f)) * size, .05f);
                if (warning || attacking)
                    for (int i = 1; i <= 3; i++)
                    {
                        var cell = turret.Cell + turret.Direction * i;
                        if (!grid.IsCellOpen(grid.WorldAt(cell))) break;
                        Tile(cell);
                        if (attacking)
                        {
                            float gust = Mathf.Clamp01((age - (i - 1) * .045f) / .21f);
                            if (gust > 0f && gust < 1f)
                                Effect(FeedbackArt.Jet, gust, World(cell) + (Vector2)turret.Direction * size * (gust - .5f) * .75f,
                                    .9f, facing - 90f);
                        }
                    }
                break;
            case Kind.Arc:
                Vector2 other = World(turret.Other);
                Body(1, housing, other, .79f, 0f);
                turret.Parts[1].flipX = true;
                var jaw = idle > 0f ? center + Vector2.right * size * .23f : other - Vector2.right * size * .23f;
                DrawLine(Mark(), jaw + Vector2.up * size * .07f, jaw + Vector2.down * size * (.025f + .06f * Mathf.Abs(idle)),
                    size * .048f, Color.Lerp(tint, Color.white, Mathf.Abs(idle)));
                if ((warning || attacking) && CanArcSpan(turret))
                {
                    for (int step = 1; step < ArcSpan; step++)
                        Tile(turret.Cell + Vector2Int.right * step);
                    Vector2 contact = Vector2.right * (size * .23f);
                    Vector2 previous = center + contact;
                    for (int i = 1; i <= 5; i++)
                    {
                        Vector2 next = Vector2.Lerp(center + contact, other - contact, i * .2f);
                        if (i < 5) next.y += Mathf.Sin(Mathf.Floor(clock * 24f) * 2f + i * 2.6f) * size * (attacking ? .16f : .06f);
                        DrawLine(Mark(), previous, next, size * (attacking ? .07f : .018f), tint);
                        if (attacking)
                            DrawLine(Mark(), previous, next, size * .027f, Color.white);
                        previous = next;
                    }
                    if (attacking)
                    {
                        Effect(FeedbackArt.Strike, phase, center + contact, .48f);
                        Effect(FeedbackArt.Strike, phase, other - contact, .48f, 180f);
                    }
                }
                break;
            case Kind.Barricade:
                // The catch advances one brace in the magazine before the shutters deploy.
                Vector2 catchCenter = mount + Vector2.up * size * (.08f + idle * .07f);
                DrawLine(Mark(), catchCenter - Vector2.right * size * .12f, catchCenter + Vector2.right * size * .12f,
                    size * .045f, warning ? tint : new Color32(145,153,172,255));
                if (warning)
                {
                    if (grid.IsVisibleRock(turret.ArmorA)) Tile(turret.ArmorA);
                    if (turret.ArmorB is Vector2Int target && grid.IsVisibleRock(target)) Tile(target);
                }
                break;
        }
        for (int i = markers; i < turret.Marks.Length; i++)
            if (turret.Marks[i] != null) turret.Marks[i].enabled = false;

        void Body(int part, Sprite asset, Vector2 point, float scale, float angle)
        {
            var renderer = turret.Parts[part] ??= MakeSprite("Turret part", 77 + part);
            float width = size * scale;
            float height = width * asset.rect.height / asset.rect.width;
            renderer.flipX = false;
            DrawSprite(renderer, asset, point, new Vector2(width, height), Color.white, angle);
        }
        SpriteRenderer Mark()
        {
            int index = markers++;
            if (index == turret.Marks.Length)
                System.Array.Resize(ref turret.Marks, index * 2);
            var sprite = turret.Marks[index] ??= MakeSprite("Turret warning or effect", 85);
            sprite.sortingOrder = 85;
            return sprite;
        }
        void Tile(Vector2Int cell)
        {
            float lockIn = warning ? 1f - Mathf.Clamp01(turret.Remaining / WarningDuration(turret.Type)) : 1f;
            float pulse = .5f + .5f * Mathf.Cos(lockIn * Mathf.PI * 4f);
            var color = Color.Lerp(tint, Color.white, .18f + .27f * lockIn);
            color.a = .64f + .22f * lockIn + .14f * pulse;
            DrawSprite(Mark(), targetCorners, World(cell), grid.CellSize * Mathf.Lerp(.98f, .83f, lockIn), color);
        }
        void Splash(Vector2 point, float elapsed, float angle)
        {
            if (elapsed >= ResinSplashTime) return;
            float t = elapsed / ResinSplashTime;
            float spread = Mathf.Lerp(.36f, .81f, Mathf.SmoothStep(0f, 1f, t * 3f));
            Color color = Color.white;
            color.a = 1f - Mathf.SmoothStep(0f, 1f, (t - .48f) / .52f);
            DrawSprite(Mark(), resinSplash, point, new Vector2(spread, spread * .72f) * size, color, angle);
        }
        void Spark(Vector2 point, float scale) => DrawSprite(Mark(), pixel, point, Vector2.one * (scale * size), tint);

        void Effect(FeedbackArt art, float progress, Vector2 point, float scale, float angle = 0f)
        {
            var sprite = RunItemFeedback.Frame(art, progress);
            if (sprite != null) DrawSprite(Mark(), sprite, point, Vector2.one * (scale * size), Color.white, angle);
        }

    }

    private void DrawLine(SpriteRenderer renderer, Vector2 from, Vector2 to, float thickness, Color tint)
    {
        Vector2 direction = to - from;
        DrawSprite(renderer, pixel, (from + to) * .5f, new Vector2(direction.magnitude, thickness),
            tint, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }

    private static void DrawSprite(SpriteRenderer renderer, Sprite sprite, Vector2 point, Vector2 size, Color tint, float angle = 0f)
    {
        renderer.sprite = sprite;
        renderer.color = tint;
        renderer.transform.SetPositionAndRotation(new Vector3(point.x, point.y, -.65f), Quaternion.Euler(0f, 0f, angle));
        var bounds = sprite.bounds.size;
        renderer.transform.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
        renderer.enabled = true;
    }
}
