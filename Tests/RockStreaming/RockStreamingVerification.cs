using System;
using System.Collections;
using System.Reflection;
using System.Text;
using UnityEngine;

// Copied into a disposable Unity project for Play Mode / WebGL verification.
// Kept outside Assets so this runner is never included in the game.
public sealed class RockStreamingVerification : MonoBehaviour
{
    private readonly StringBuilder report = new StringBuilder();
    private int failures;
    private int checks;

    private void Check(bool condition, string message)
    {
        checks++;
        if (!condition) failures++;
        report.AppendLine((condition ? "PASS " : "FAIL ") + message);
    }

    private static void Set(object target, string name, object value)
        => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    private static T Get<T>(object target, string name)
        => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

    private static Action Tick(RockGridSpawner spawner)
        => (Action)Delegate.CreateDelegate(typeof(Action), spawner,
            typeof(RockGridSpawner).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic));

    private static Vector3 Cell(Vector3 origin, int x, int y) => origin + new Vector3(x * 3f, y * 3f, 0f);

    private static GameObject FindRock(RockGridSpawner spawner, Vector3 position)
    {
        for (int i = 0; i < spawner.transform.childCount; i++)
        {
            Transform child = spawner.transform.GetChild(i);
            if (child.gameObject.activeSelf && (new Vector2(child.position.x, child.position.y) -
                new Vector2(position.x, position.y)).sqrMagnitude < 0.01f && child.GetComponent<SpriteRenderer>() != null)
                return child.gameObject;
        }
        return null;
    }

    private IEnumerator WaitForReady(RockGridSpawner spawner, int creationBudget)
    {
        int previous = spawner.CreatedRockCount;
        bool budgetOkay = true;
        for (int frame = 0; frame < 600; frame++)
        {
            yield return null;
            budgetOkay &= spawner.CreatedRockCount - previous <= creationBudget;
            previous = spawner.CreatedRockCount;
            if (spawner.LoadedCellCount > 0 && spawner.PendingCellCount == 0)
            {
                Check(budgetOkay, "Per-frame prefab creation budget");
                yield break;
            }
        }
        Check(false, "Loading completes within 600 frames");
    }

    private IEnumerator Start()
    {
        Application.runInBackground = true;
        yield return null;
        var spawner = FindFirstObjectByType<RockGridSpawner>();
        var playerMovement = FindFirstObjectByType<PlayerMovement>();
        playerMovement.enabled = false;
        var follow = FindFirstObjectByType<CameraFollow>();
        if (follow != null) follow.enabled = false;
        Transform player = playerMovement.transform;
        Vector3 origin = player.position;
        yield return WaitForReady(spawner, 4);
        Check(spawner.TotalRockCount <= 768 && spawner.LoadedCellCount <= 768,
            "Scene uses bounded object/cell budgets (loaded=" + spawner.LoadedCellCount + ")");
        Check(Get<RockTypeDefinition[]>(spawner, "rockTypes").Length == 1,
            "Scene is connected to the editable default rock catalog");

        var history = new RecentDugCells(50);
        for (int i = 0; i < 51; i++) history.Remember(new Vector2Int(i, -1));
        Check(history.Count == 50 && !history.Contains(new Vector2Int(0, -1)) &&
            history.Contains(new Vector2Int(1, -1)), "History evicts the oldest cell at 51 entries");
        for (int i = 0; i < 200; i++) history.Remember(new Vector2Int(50, -1));
        Check(history.Count == 50 && history.Contains(new Vector2Int(1, -1)), "Repeated digs don't consume history slots");
#if !UNITY_WEBGL || UNITY_EDITOR
        long beforeHistory = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 1000; i < 11000; i++) history.Remember(new Vector2Int(i, -1));
        long historyBytes = GC.GetAllocatedBytesForCurrentThread() - beforeHistory;
        Check(historyBytes == 0 && history.Count == 50, "10,000 history updates allocate " + historyBytes + " managed bytes");
#endif

        Set(spawner, "useCameraBounds", false);
        Set(spawner, "horizontalRadius", 3);
        Set(spawner, "rowsAhead", 6);
        Set(spawner, "rowsBehind", 2);
        Set(spawner, "warmPoolPerType", 0);
        Action tick = Tick(spawner);
        tick();
        for (int i = 1; i <= 60; i++)
        {
            Vector3 destination = Cell(origin, 0, -i);
            spawner.DestroyRockAt(destination);
            player.position = destination;
            tick();
            tick();
            tick();
        }
        Check(spawner.RememberedDugCellCount == 50 && !spawner.IsRememberedDugCell(Cell(origin, 0, -10)) &&
            spawner.IsRememberedDugCell(Cell(origin, 0, -11)), "Scene retains exactly the last 50 underground digs");
        spawner.DestroyRockAt(Cell(origin, 0, 10));
        Check(spawner.RememberedDugCellCount == 50, "Above-ground moves don't occupy excavation history");

        player.position = Cell(origin, 100, 100);
        tick();
        Check(spawner.LoadedCellCount == 0 && spawner.ActiveRockCount == 0,
            "Moving away unloads all cells and returns rocks to the pool");
        player.position = Cell(origin, 0, -2);
        tick(); tick(); tick();
        GameObject regenerated = FindRock(spawner, Cell(origin, 0, -1));
        Check(regenerated != null, "A forgotten old dig regenerates after unloading/revisiting");
        Check(regenerated != null && regenerated.GetComponent<SpriteRenderer>().sprite ==
            Get<GameObject>(spawner, "rockPrefab").GetComponent<SpriteRenderer>().sprite,
            "Pooled rocks share the original sprite asset");
        player.position = Cell(origin, 0, -12);
        tick(); tick(); tick();
        Check(FindRock(spawner, Cell(origin, 0, -11)) == null, "A remembered cell stays empty after revisiting");
        for (int i = 0; i < 51; i++) spawner.DestroyRockAt(Cell(origin, 100, -100 - i));
        player.position = Cell(origin, 1, -12);
        tick(); tick();
        Check(!spawner.IsRememberedDugCell(Cell(origin, 0, -11)) && FindRock(spawner, Cell(origin, 0, -11)) == null,
            "Expired history does not refill a hole that is still loaded");

        player.position = Cell(origin, 0, -1000);
        tick(); tick(); tick();
        int createdBefore = spawner.CreatedRockCount;
        bool bounded = true;
#if !UNITY_WEBGL || UNITY_EDITOR
        long beforeStreaming = GC.GetAllocatedBytesForCurrentThread();
#endif
        for (int i = 1001; i <= 2000; i++)
        {
            Vector3 destination = Cell(origin, 0, -i);
            spawner.DestroyRockAt(destination);
            player.position = destination;
            tick(); tick(); tick();
            bounded &= spawner.TotalRockCount <= spawner.RockObjectLimit && spawner.LoadedCellCount <= spawner.RockObjectLimit;
        }
#if !UNITY_WEBGL || UNITY_EDITOR
        long streamingBytes = GC.GetAllocatedBytesForCurrentThread() - beforeStreaming;
        Check(streamingBytes == 0, "1,000 warmed movement/dig steps allocate " + streamingBytes + " managed bytes in the spawner");
#endif
        Check(bounded && spawner.CreatedRockCount == createdBefore && spawner.PendingCellCount == 0,
            "1,000 steps reuse existing rocks with bounded cells/objects and no new prefab instances");
        Check(spawner.RememberedDugCellCount == 50, "Long travel keeps history at 50 entries");

        var template = new GameObject("Verification rock template");
        template.SetActive(false);
        template.transform.rotation = Quaternion.Euler(0, 0, 35);
        template.AddComponent<SpriteRenderer>().sprite = Get<GameObject>(spawner, "rockPrefab").GetComponent<SpriteRenderer>().sprite;
        template.AddComponent<RockLifecycleProbe>().PrefabTypeId = 100;
        var otherTemplate = new GameObject("Other rock template");
        otherTemplate.SetActive(false);
        otherTemplate.transform.rotation = Quaternion.Euler(0, 0, -20);
        var otherRenderer = otherTemplate.AddComponent<SpriteRenderer>();
        otherRenderer.sprite = template.GetComponent<SpriteRenderer>().sprite;
        otherRenderer.color = Color.blue;
        otherTemplate.AddComponent<RockLifecycleProbe>().PrefabTypeId = 200;
        var typeA = ScriptableObject.CreateInstance<RockTypeDefinition>();
        Set(typeA, "typeId", 100); Set(typeA, "prefab", template); Set(typeA, "spawnWeight", 1f);
        var typeB = ScriptableObject.CreateInstance<RockTypeDefinition>();
        Set(typeB, "typeId", 200); Set(typeB, "prefab", otherTemplate); Set(typeB, "spawnWeight", 2f);
        Set(typeB, "minimumDepth", 5);
        Vector3 typeOrigin = new Vector3(10000, 0, 0);
        var typePlayer = new GameObject("Type verification player").transform;
        typePlayer.position = typeOrigin;
        var typeRoot = new GameObject("Type verification spawner");
        typeRoot.SetActive(false);
        var typed = typeRoot.AddComponent<RockGridSpawner>();
        Configure(typed, typePlayer, new[] { typeB, typeA });
        typeRoot.SetActive(true);
        yield return WaitForReady(typed, 1);
        int rotationMask = 0;
        bool alignedRotations = true;
        foreach (var probe in typed.GetComponentsInChildren<RockLifecycleProbe>())
        {
            Quaternion baseRotation = probe.PrefabTypeId == 100 ? template.transform.rotation : otherTemplate.transform.rotation;
            bool matched = false;
            for (int turn = 0; turn < 4; turn++)
                if (Quaternion.Angle(probe.transform.rotation,
                    Quaternion.AngleAxis(turn * 90f, Vector3.forward) * baseRotation) < 0.1f)
                {
                    matched = true;
                    rotationMask |= 1 << turn;
                }
            alignedRotations &= matched;
        }
        Check(alignedRotations && rotationMask == 15, "Spawned rocks use all four quarter turns and preserve prefab rotation");
        GameObject rotationRock = FindRock(typed, Cell(typeOrigin, 1, -1));
        Quaternion originalRotation = rotationRock.transform.rotation;
        // Simulate a reused object's changed state; the next activation must overwrite it.
        rotationRock.transform.rotation = Quaternion.Euler(0, 0, 17);
        Check(typed.GetRockTypeIdAt(Cell(typeOrigin, 0, -4)) == 100, "Depth restrictions select only eligible types");
        bool foundA = false, foundB = false;
        for (int x = -50; x <= 50; x++)
        {
            int id = typed.GetRockTypeIdAt(Cell(typeOrigin, x, -10));
            foundA |= id == 100; foundB |= id == 200;
        }
        Check(foundA && foundB, "Weighted generation produces both rock types");

        var reorderedPlayer = new GameObject("Reordered player").transform;
        Vector3 reorderedOrigin = new Vector3(20000, 0, 0);
        reorderedPlayer.position = reorderedOrigin;
        var reorderedRoot = new GameObject("Reordered spawner");
        reorderedRoot.SetActive(false);
        var reordered = reorderedRoot.AddComponent<RockGridSpawner>();
        Configure(reordered, reorderedPlayer, new[] { typeA, typeB });
        reorderedRoot.SetActive(true);
        yield return WaitForReady(reordered, 1);
        bool stableTypes = true;
        for (int x = -50; x <= 50; x++)
            stableTypes &= typed.GetRockTypeIdAt(Cell(typeOrigin, x, -10)) ==
                reordered.GetRockTypeIdAt(Cell(reorderedOrigin, x, -10));
        Check(stableTypes, "Seed/coordinates keep types stable independently of catalog ordering");
        Check(Quaternion.Angle(originalRotation,
            FindRock(reordered, Cell(reorderedOrigin, 1, -1)).transform.rotation) < 0.1f,
            "Cell rotation is stable independently of world origin and catalog ordering");

        bool typedBounded = true;
        bool typeObjectsCorrect = true;
        for (int step = 5; step <= 30; step += 5)
        {
            typePlayer.position = Cell(typeOrigin, 0, -step);
            yield return WaitForReady(typed, 1);
            typedBounded &= typed.TotalRockCount <= 30 && typed.LoadedCellCount <= 30;
            foreach (var probe in typed.GetComponentsInChildren<RockLifecycleProbe>())
                typeObjectsCorrect &= probe.Health == 7 && probe.PrefabTypeId == probe.TypeId &&
                    probe.TypeId == typed.GetRockTypeIdAt(probe.transform.position);
        }
        Check(typedBounded && typed.PendingCellCount == 0, "Multiple type pools respect a shared 30-object cap without stalled loading");
        Check(typeObjectsCorrect, "Reused rock lifecycle resets health and preserves the cell's type");
        GameObject toDig = FindRock(typed, Cell(typeOrigin, 1, -30));
        if (toDig != null)
        {
            var probe = toDig.GetComponent<RockLifecycleProbe>();
            typed.DestroyRockAt(toDig.transform.position);
            Check(!toDig.activeInHierarchy && probe.Health == 0, "Dug rock is deactivated and its lifecycle is returned to its type pool");
        }
        else Check(false, "Typed dig cell was loaded");

        typePlayer.position = typeOrigin;
        yield return WaitForReady(typed, 1);
        Check(Quaternion.Angle(originalRotation,
            FindRock(typed, Cell(typeOrigin, 1, -1)).transform.rotation) < 0.1f,
            "Unloading and revisiting restores cell rotation after pooled object state changes");
        Set(typed, "randomizeRockRotation", false);
        typePlayer.position = Cell(typeOrigin, 0, -100);
        yield return WaitForReady(typed, 1);
        bool originalPrefabRotations = true;
        foreach (var probe in typed.GetComponentsInChildren<RockLifecycleProbe>())
            originalPrefabRotations &= Quaternion.Angle(probe.transform.rotation,
                probe.PrefabTypeId == 100 ? template.transform.rotation : otherTemplate.transform.rotation) < 0.1f;
        Check(originalPrefabRotations, "Disabling random rotation restores prefab rotation on pooled activation");

        yield return ChazerVerification.Run(Check);

        report.AppendLine("RESULT: " + (checks - failures) + "/" + checks + " passed");
        Debug.Log(report.ToString());
#if UNITY_EDITOR
        System.IO.File.WriteAllText(Application.dataPath + "/../../RockStreaming-results.txt", report.ToString());
        UnityEditor.EditorApplication.Exit(failures == 0 ? 0 : 1);
#elif UNITY_WEBGL
        Application.ExternalCall("rockStreamingVerificationComplete", report.ToString(), failures == 0);
#endif
    }

    private static void Configure(RockGridSpawner spawner, Transform player, RockTypeDefinition[] types)
    {
        Set(spawner, "player", player);
        Set(spawner, "rockTypes", types);
        Set(spawner, "useCameraBounds", false);
        Set(spawner, "horizontalRadius", 2);
        Set(spawner, "rowsAhead", 4);
        Set(spawner, "rowsBehind", 1);
        Set(spawner, "maxRockObjects", 30);
        Set(spawner, "maxCreationsPerFrame", 1);
        Set(spawner, "maxActivationsPerFrame", 30);
        Set(spawner, "warmPoolPerType", 0);
    }
}

public sealed class RockLifecycleProbe : MonoBehaviour, IRockPoolLifecycle
{
    public int Health;
    public int TypeId;
    public int PrefabTypeId;
    public void OnRockSpawned(Vector2Int cell, int typeId) { Health = 7; TypeId = typeId; }
    public void OnRockDespawned() { Health = 0; }
}
