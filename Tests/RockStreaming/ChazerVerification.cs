using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

// Only copied into the disposable verification project.
public static class ChazerVerification
{
    private static void Set(object target, string field, object value)
        => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static T Get<T>(object target, string field)
        => (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static Action Tick(object target, string method)
        => (Action)Delegate.CreateDelegate(typeof(Action), target,
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic));
    private static Action<float> Advance(ChazerController chazer)
        => (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), chazer,
            typeof(ChazerController).GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic));

    private static ChazerController CreateChazer(PlayerMovement movement, PlayerSystem state,
        RockGridSpawner spawner, Vector3 spawn, int startAt)
    {
        var root = new GameObject("Test Chazer");
        root.SetActive(false);
        root.transform.position = spawn;
        var chazer = root.AddComponent<ChazerController>();
        Set(chazer, "playerMovement", movement);
        Set(chazer, "playerSystem", state);
        Set(chazer, "rockSpawner", spawner);
        Set(chazer, "drilledCellsToStart", startAt);
        Set(chazer, "cellTravelTime", 1f);
        Set(chazer, "cellDashTime", 0.15f);
        Set(chazer, "catchDistance", 0.1f);
        Set(chazer, "retreatDuration", 0.3f);
        Set(chazer, "attackCooldown", 2f);
        root.SetActive(true);
        chazer.enabled = false;
        // Keep event subscriptions while controlling time deterministically.
        Tick(chazer, "OnEnable")();
        Tick(chazer, "Start")();
        return chazer;
    }

    public static IEnumerator Run(Action<bool, string> check)
    {
        var authored = UnityEngine.Object.FindFirstObjectByType<ChazerController>();
        check(authored != null && authored.name == "Chazer" && authored.CellTravelTime >= 0.01f &&
            Get<PlayerMovement>(authored, "playerMovement") != null &&
            Get<PlayerSystem>(authored, "playerSystem") == Get<PlayerMovement>(authored, "playerMovement").GetComponent<PlayerSystem>() &&
            Get<RockGridSpawner>(authored, "rockSpawner") != null,
            "Authored Chazer is connected in DrillGame with editable travel time");
        if (authored != null) authored.enabled = false;

        var player = new GameObject("Chazer test player");
        player.SetActive(false);
        Vector3 origin = new Vector3(40000f, 0f, 0f);
        player.transform.position = origin;
        var state = player.AddComponent<PlayerSystem>();
        Set(state, "maxMoves", 10000);
        Set(state, "maxHealth", 2);
        state.enabled = false;
        var movement = player.AddComponent<PlayerMovement>();
        Set(movement, "stepDuration", 0.000001f);
        Set(movement, "playerSystem", state);
        Set(movement, "limitToCameraTop", false);
        movement.enabled = false;
        var prefab = new GameObject("Chazer test rock template");
        prefab.AddComponent<SpriteRenderer>();
        prefab.SetActive(false);
        var grid = new GameObject("Chazer test grid");
        grid.SetActive(false);
        var spawner = grid.AddComponent<RockGridSpawner>();
        Set(spawner, "player", player.transform);
        Set(spawner, "rockPrefab", prefab);
        Set(spawner, "useCameraBounds", false);
        Set(spawner, "horizontalRadius", 1);
        Set(spawner, "rowsAhead", 6);
        Set(spawner, "rowsBehind", 1);
        Set(spawner, "maxRockObjects", 24);
        Set(spawner, "maxCreationsPerFrame", 24);
        Set(spawner, "maxActivationsPerFrame", 24);
        Set(movement, "rockSpawner", spawner);
        player.SetActive(true);
        grid.SetActive(true);
        yield return null;
        yield return null;
        Action playerTick = Tick(movement, "UpdateStep");
        Action gridTick = Tick(spawner, "LateUpdate");
        var chazer = CreateChazer(movement, state, spawner, origin + Vector3.up * 6f, 10);
        Action<float> chase = Advance(chazer);
        var expected = new Vector3[20];
        int expectedCount = 0;
        Action<Vector2Int> step = direction =>
        {
            if (!movement.TryMove(direction)) throw new Exception("Unexpected rejected test step");
            playerTick();
            gridTick();
            expected[expectedCount++] = player.transform.position;
        };

        step(Vector2Int.right); // Surface travel must not start a trail/count as drilling.
        step(Vector2Int.left);
        expectedCount = 0;
        check(chazer.DrilledCellCount == 0 && chazer.PendingStepCount == 0,
            "Surface moves do not activate Chazer or occupy its excavation trail");
        for (int i = 0; i < 9; i++) step(Vector2Int.down);
        chase(1f);
        check(chazer.DrilledCellCount == 9 && !chazer.IsChasing &&
            chazer.transform.position == origin + Vector3.up * 6f, "Chazer stays at spawn before 10 drilled cells");
        step(Vector2Int.up);
        step(Vector2Int.down);
        check(chazer.DrilledCellCount == 9 && !chazer.IsChasing,
            "Revisiting cleared cells does not count as additional drilling");
        step(Vector2Int.down);
        check(chazer.IsChasing && chazer.DrilledCellCount == 10, "The tenth completed drilled cell activates Chazer");
        Vector3 spawn = chazer.transform.position;
        chazer.transform.position = origin + new Vector3(-6f, -3f, 0f);
        Vector3 blockedSpawn = chazer.transform.position;
        chase(0f);
        check(chazer.transform.position == blockedSpawn && !spawner.IsCellOpen(origin + new Vector3(-3f, -3f, 0f)),
            "Approaching the tunnel never moves Chazer into an undrilled rock");
        chazer.transform.position = spawn;
        chase(0.075f);
        check(Mathf.Abs(chazer.transform.position.y - 4.5f) < 0.0001f,
            "Dash reaches half a cell in half its motion time");
        chase(0.075f);
        Vector3 paused = chazer.transform.position;
        chase(0.35f);
        check(chazer.transform.position == paused && paused.y == 3f,
            "Chazer holds still between fast cell dashes instead of flying continuously");
        chase(0.5f);
        chase(1f);
        check(chazer.transform.position == origin, "Chazer enters from its scene spawn one open surface cell at a time");
        chase(0.4f);
        chase(1.6f);
        check((chazer.transform.position - expected[1]).sqrMagnitude < 0.0001f,
            "Frame-time remainder carries between cells without changing chase speed");

        step(Vector2Int.right);
        step(Vector2Int.right);
        step(Vector2Int.up);
        step(Vector2Int.left);
        step(Vector2Int.down);
        step(Vector2Int.down); // Unique final cell avoids earlier incidental contact.
        bool exactOrder = true;
        bool correctRotations = true;
        int damageLogs = 0;
        Application.LogCallback onLog = (message, trace, type) =>
        {
            if (type == LogType.Log && message == "Chazer нанёс урон игроку (1 HP).") damageLogs++;
        };
        Application.logMessageReceived += onLog;
        for (int i = 2; i < expectedCount; i++)
        {
            Vector3 direction = expected[i] - chazer.transform.position;
            chase(1f);
            exactOrder &= (chazer.transform.position - expected[i]).sqrMagnitude < 0.0001f;
            float angle = Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg;
            if (!chazer.IsRetreating)
                correctRotations &= Mathf.Abs(Mathf.DeltaAngle(chazer.transform.eulerAngles.z, angle)) < 0.01f;
        }
        check(exactOrder && chazer.PendingStepCount == 0,
            "Chazer follows every cleared step in order, including turns and repeated cells");
        check(correctRotations, "Forward cell dashes face left/right/up/down along the ordered route");
        check(state.CurrentHealth == 1 && damageLogs == 1, "Catching deals one HP and writes the requested debug message once");
        for (int i = 0; i < 100; i++) chase(0f);
        check(state.CurrentHealth == 1 && damageLogs == 1, "Starting a retreat prevents repeated contact damage");
        Vector3 caughtAt = player.transform.position;
        Vector3 tenBack = expected[expectedCount - 1 - 10];
        chase(0.3f);
        check(chazer.transform.position == tenBack && !chazer.IsRetreating && chazer.ReturnStepCount == 10 &&
            Mathf.Abs(chazer.CooldownRemaining - 2f) < 0.0001f,
            "Hit retreats exactly 10 path cells, including turns, then starts the Inspector cooldown");
        Vector3 coolingAt = chazer.transform.position;
        chase(1f);
        player.transform.position = coolingAt;
        chase(0.5f);
        check(chazer.transform.position == coolingAt && state.CurrentHealth == 1 && damageLogs == 1,
            "Cooldown freezes movement and prevents damage even when the player touches Chazer");
        player.transform.position = caughtAt;
        chase(0.5f);
        check(chazer.CooldownRemaining == 0f && chazer.ReturnStepCount == 10,
            "Chasing resumes only after the complete cooldown");
        bool replayOrder = true;
        for (int i = expectedCount - 10; i < expectedCount; i++)
        {
            chase(1f);
            replayOrder &= (chazer.transform.position - expected[i]).sqrMagnitude < 0.0001f;
        }
        check(replayOrder && state.CurrentHealth == 0 && damageLogs == 2 && chazer.IsRetreating,
            "After cooldown, Chazer retraces the same 10 cells and a new catch deals one HP again");
        chase(0.3f);
        check(chazer.transform.position == tenBack && !chazer.IsRetreating,
            "Retreat still completes when the hit reduces the player to zero HP");
        Application.logMessageReceived -= onLog;
        Tick(chazer, "OnDisable")();
        UnityEngine.Object.Destroy(chazer.gameObject);
        state.RestoreHealth();

        Vector3 partialStart = player.transform.position;
        chazer = CreateChazer(movement, state, spawner, partialStart, 1);
        chase = Advance(chazer);
        check(movement.TryMove(Vector2Int.down), "Partial-dash encounter starts from a freshly drilled cell");
        playerTick(); gridTick();
        Vector3 unfinishedTarget = player.transform.position;
        chase(0.075f);
        player.transform.position = chazer.transform.position;
        chase(0f);
        check(chazer.IsRetreating && chazer.PendingStepCount == 1 && state.CurrentHealth == 1,
            "A catch during a dash returns the unfinished waypoint to the queue");
        player.transform.position = unfinishedTarget;
        chase(0.3f);
        check(chazer.transform.position == partialStart && chazer.CooldownRemaining == 2f,
            "A short available trail retreats only through its known open segment");
        chase(2f);
        chase(1f);
        check(chazer.transform.position == unfinishedTarget && state.CurrentHealth == 0 && chazer.ReturnStepCount == 1,
            "Unfinished waypoint is reached after cooldown and does not get skipped");
        Tick(chazer, "OnDisable")();
        UnityEngine.Object.Destroy(chazer.gameObject);
        state.RestoreHealth();

        chazer = CreateChazer(movement, state, spawner, player.transform.position, 1);
        chase = Advance(chazer);
        check(movement.TryMove(Vector2Int.down), "New growing-route scenario starts with a drilled step");
        playerTick(); gridTick();
        Vector3 oldest = player.transform.position;
        for (int i = 0; i < 49; i++)
        {
            movement.TryMove(Vector2Int.right);
            playerTick(); gridTick();
        }
        int moves = state.CurrentMoves;
        Vector3 stopped = player.transform.position;
        bool acceptedBeyond50=movement.TryMove(Vector2Int.right);playerTick();gridTick();
        check(acceptedBeyond50 && chazer.PendingStepCount == 50 && chazer.RelocationCount>0 && chazer.transform.position==oldest &&
            state.CurrentMoves == moves-1 && player.transform.position != stopped,
            "The 51st player step relocates Katok to the oldest retained boundary without locking input");
        check(spawner.RememberedDugCellCount == 50 && spawner.ProtectedDugCellCount <= chazer.PendingStepCount+24 && spawner.IsCellOpen(oldest),
            "Recent history stays bounded and every pending route cell remains open after unloading");
        chase(1f);
        check(chazer.PendingStepCount == 49 && movement.TryMove(Vector2Int.right),
            "Pursuer consumes its own route independently of player input");
        playerTick(); gridTick();
        check(!spawner.IsRememberedDugCell(oldest) && spawner.IsCellOpen(oldest),
            "Current Chazer cell stays open even after its excavation-history entry expires");
        chase(1f);
        check(spawner.IsCellOpen(oldest), "Recent passed cells remain open for a possible 10-cell retreat");

        // Traverse with a constant backlog: allocation checks exclude reflection/setup/reporting.
        for (int i = 0; i < 30; i++)
        {
            chase(1f); movement.TryMove(Vector2Int.right); playerTick(); gridTick();
        }
        check(!spawner.IsCellOpen(oldest), "Passed cells older than the retreat window are released and can regenerate");
        int created = spawner.CreatedRockCount;
        bool bounded = true;
#if !UNITY_WEBGL || UNITY_EDITOR
        long before = GC.GetAllocatedBytesForCurrentThread();
#endif
        for (int i = 0; i < 1000; i++)
        {
            chase(1f);
            bounded &= movement.TryMove(Vector2Int.right);
            playerTick(); gridTick();
            bounded &= chazer.PendingStepCount+chazer.ReturnStepCount <= 50 && chazer.ReturnStepCount <= 10 && spawner.ProtectedDugCellCount <= 74 &&
                spawner.RememberedDugCellCount <= 50 && spawner.TotalRockCount <= 24;
        }
#if !UNITY_WEBGL || UNITY_EDITOR
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        check(bytes == 0, "1,000 warmed player/chase/streaming steps allocate " + bytes + " managed bytes");
#endif
        check(bounded && spawner.CreatedRockCount == created,
            "Long chase preserves bounded queues/cells/objects and reuses existing rock instances");
        Tick(chazer, "OnDisable")();
        check(spawner.ProtectedDugCellCount == 0, "Disabling Chazer releases its terrain protection");
        UnityEngine.Object.Destroy(chazer.gameObject);
        UnityEngine.Object.Destroy(grid);
        UnityEngine.Object.Destroy(player);
        UnityEngine.Object.Destroy(prefab);
        yield return null;
    }
}
