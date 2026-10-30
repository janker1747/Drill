using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public sealed class CameraStreamingVerification : MonoBehaviour
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly StringBuilder report = new();
    private int checks, failures;
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Flags).SetValue(target, value);
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Flags).GetValue(target);
    private void Check(bool value, string name) { checks++; if (!value) failures++; report.AppendLine((value ? "PASS " : "FAIL ") + name); }

    private sealed class Fixture
    {
        public RockGridSpawner Grid;
        public Transform Player;
        public Camera Camera;
        public Action Tick;
    }

    private Fixture Create(int budget, float aspect)
    {
        var camera = new GameObject("Streaming camera").AddComponent<Camera>();
        camera.orthographic = true; camera.orthographicSize = 17.77f; camera.aspect = aspect;
        camera.transform.position = new Vector3(0f, 5.77f, -10f);
        var player = new GameObject("Streaming player").transform;
        var prototype = new GameObject("Rock prototype", typeof(SpriteRenderer));
        prototype.SetActive(false);
        var texture = new Texture2D(1, 1); texture.SetPixel(0, 0, Color.gray); texture.Apply();
        prototype.GetComponent<SpriteRenderer>().sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f, 1f);
        prototype.transform.localScale = Vector3.one * 3f;
        var type = ScriptableObject.CreateInstance<RockTypeDefinition>();
        Set(type, "typeId", 1); Set(type, "prefab", prototype); Set(type, "spawnWeight", 1f); Set(type, "maxHealth", 5);
        var root = new GameObject("Streaming fixture"); root.SetActive(false);
        var grid = root.AddComponent<RockGridSpawner>();
        Set(grid, "player", player); Set(grid, "worldCamera", camera); Set(grid, "rockTypes", new[] { type });
        Set(grid, "maxRockObjects", budget); Set(grid, "randomizeRockRotation", false);
        root.SetActive(true);
        typeof(RockGridSpawner).GetMethod("Start", Flags).Invoke(grid, null);
        grid.enabled = false;
        var tick = (Action)Delegate.CreateDelegate(typeof(Action), grid, typeof(RockGridSpawner).GetMethod("LateUpdate", Flags));
        return new Fixture { Grid = grid, Player = player, Camera = camera, Tick = tick };
    }

    private bool Drain(Fixture f)
    {
        bool budgets = true;
        for (int i = 0; i < 1000; i++)
        {
            int created = f.Grid.CreatedRockCount;
            int active = f.Grid.ActiveRockCount;
            f.Tick();
            budgets &= f.Grid.CreatedRockCount - created <= 4 && f.Grid.ActiveRockCount - active <= 32;
            budgets &= f.Grid.TotalRockCount <= f.Grid.RockObjectLimit && f.Grid.LoadedCellCount <= f.Grid.RockObjectLimit;
            if (f.Grid.PendingCellCount == 0) return budgets;
        }
        return false;
    }

    private Dictionary<Vector2Int, GameObject> Rocks(Fixture f)
    {
        var result = new Dictionary<Vector2Int, GameObject>();
        foreach (Transform child in f.Grid.transform)
            if (child.gameObject.activeSelf && child.TryGetComponent<SpriteRenderer>(out _))
                result[new Vector2Int(Mathf.RoundToInt(child.position.x / 3f), Mathf.RoundToInt(child.position.y / 3f))] = child.gameObject;
        return result;
    }

    private bool VisibleCovered(Fixture f)
    {
        var rocks = Rocks(f);
        Vector3 camera = f.Camera.transform.position;
        float halfY = f.Camera.orthographicSize, halfX = halfY * f.Camera.aspect;
        int x0 = Mathf.FloorToInt((camera.x - halfX - 1.5f) / 3f);
        int x1 = Mathf.CeilToInt((camera.x + halfX + 1.5f) / 3f);
        int y0 = Mathf.FloorToInt((camera.y - halfY - 1.5f) / 3f);
        int y1 = Mathf.CeilToInt((camera.y + halfY + 1.5f) / 3f);
        int visible = 0;
        for (int x = x0; x <= x1; x++)
        for (int y = y0; y <= Mathf.Min(-1, y1); y++)
        {
            var world = new Vector3(x * 3f, y * 3f, 0f);
            if (Mathf.Abs(world.x - camera.x) > halfX + 1.5f || Mathf.Abs(world.y - camera.y) > halfY + 1.5f) continue;
            visible++;
            if (!f.Grid.IsCellOpen(world) && !rocks.ContainsKey(new Vector2Int(x, y))) return false;
        }
        return visible > 0;
    }

    private IEnumerator Start()
    {
        yield return null;
        try { Verify(); }
        catch (Exception e) { Check(false, "Unhandled exception: " + e); }
        report.AppendLine("RESULT: " + (checks - failures) + "/" + checks + " passed");
        string result = report.ToString();
        Debug.Log("CAMERA_STREAMING_REPORT_BEGIN\n" + result + "CAMERA_STREAMING_REPORT_END");
#if UNITY_EDITOR
        File.WriteAllText(Path.GetFullPath("../../Tests/CameraStreaming/PlayMode-results.txt"), result);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
#endif
    }

    private void Verify()
    {
        var f = Create(768, 9f / 16f);
        Check(Drain(f) && VisibleCovered(f), "Surface viewport fills within creation, activation and object budgets");
        f.Player.position = new Vector3(0, -90f, 0);
        f.Camera.transform.position = new Vector3(0, -84.23f, -10f);
        Check(Drain(f), "Underground window fills within the existing 768-object cap");
        Check(VisibleCovered(f), "Camera top remains populated beyond the old five-row cutoff behind the player");
        var before = Rocks(f);
        var behind = new Vector2Int(0, -23);
        Check(before.ContainsKey(behind), "Previously disappearing rock at camera top is active");
        GameObject behindRock = before.ContainsKey(behind) ? before[behind] : null;
        f.Player.position += Vector3.down * 9f;
        f.Tick();
        var after = Rocks(f);
        Check(VisibleCovered(f) && after.TryGetValue(behind, out var retained) && retained == behindRock && behindRock.activeInHierarchy,
            "Three-cell dash with a lagging stationary camera retains the same visible rock instance");
        f.Player.position += Vector3.left * 9f;
        f.Tick();
        Check(VisibleCovered(f), "Horizontal dash cannot unload visible rocks on the opposite camera edge");
        Check(f.Grid.HitRockAt(new Vector3(0, -69f), 1).RemainingHealth == 4, "Visible rock can retain partial damage");
        f.Player.position += Vector3.down * 15f;
        f.Tick();
        Check(VisibleCovered(f) && f.Grid.GetRockHealthAt(new Vector3(0, -69f)) == 4,
            "Additional camera lag keeps visible terrain and its HP loaded");
        f.Camera.transform.position += Vector3.down * 9f;
        f.Tick();
        Check(VisibleCovered(f), "Buffered terrain covers the next camera step before the load queue drains");
        Check(Drain(f), "Moving camera replenishes its buffer within frame budgets");
        f.Camera.transform.position += Vector3.down * 60f;
        Check(Drain(f) && !Rocks(f).ContainsKey(behind),
            "Old terrain is released after it moves outside the camera buffer");
        Check(VisibleCovered(f) && f.Grid.TotalRockCount <= 768, "Later viewport remains covered without accumulating the old world");

        foreach (float aspect in new[] { 9f / 16f, 1f, 16f / 9f, 32f / 9f })
        {
            f.Camera.aspect = aspect;
            f.Camera.transform.position = new Vector3(0, -180f, -10f);
            f.Player.position = new Vector3(0, -198f, 0);
            Check(Drain(f) && VisibleCovered(f), "Viewport remains covered after resize, aspect " + aspect.ToString("F3"));
            Check(f.Grid.TotalRockCount <= 768 && f.Grid.LoadedCellCount <= 768, "Resize respects the shared object cap, aspect " + aspect.ToString("F3"));
        }
        // The conservative visible rectangle fits, but the complete off-screen buffer does not.
        var tight = Create(512, 16f / 9f);
        tight.Player.position = new Vector3(0, -90f, 0);
        tight.Camera.transform.position = new Vector3(0, -84.23f, -10f);
        Check(Drain(tight) && VisibleCovered(tight), "Tight budget trims off-screen reserves before touching visible terrain");
        Check(tight.Grid.LoadedCellCount <= 512 && tight.Grid.TotalRockCount <= 512, "Tight camera window respects its 512-object cap");
        Set(tight.Grid, "rowsBehind", 0); Set(tight.Grid, "rowsAhead", 1); Set(tight.Grid, "horizontalRadius", 1);
        tight.Tick();
        Check(VisibleCovered(tight), "Small fallback grid radii cannot clip an enabled camera viewport");
        Set(tight.Grid, "useCameraBounds", false);
        tight.Tick();
        RectInt fallback = Get<RectInt>(tight.Grid, "window");
        Check(fallback.width == 3 && fallback.height == 2, "Disabling camera bounds preserves the explicit player-relative grid settings");
        Set(tight.Grid, "useCameraBounds", true); tight.Camera.orthographic = false;
        tight.Tick();
        Check(Get<RectInt>(tight.Grid, "window") == fallback, "Perspective camera safely uses the player-relative fallback");
        tight.Camera.orthographic = true;
        Set(tight.Grid, "worldCamera", null); tight.Tick();
        Check(Get<RectInt>(tight.Grid, "window") == fallback, "Missing camera safely uses the player-relative fallback");

        var tiny = Create(9, 16f / 9f);
        tiny.Player.position = new Vector3(0, -900f, 0);
        tiny.Camera.transform.position = new Vector3(0, -90f, -10f);
        Check(Drain(tiny) && tiny.Grid.TotalRockCount <= 9 && tiny.Grid.LoadedCellCount <= 9,
            "Viewport larger than the budget remains bounded even when the player is far outside it");
        Check(Get<RectInt>(tiny.Grid, "window").Contains(new Vector2Int(0, -30)), "Insufficient budget prioritizes the camera over a distant off-screen player");

        tiny.Player.position = Vector3.zero;
        tiny.Camera.transform.position = new Vector3(0, 60f, -10f);
        Check(Drain(tiny) && tiny.Grid.LoadedCellCount <= 9 && tiny.Grid.TotalRockCount <= 9,
            "Camera entirely above ground still respects a tiny budget without pinning an empty viewport");

        f.Camera.aspect = 9f / 16f;
        f.Camera.transform.position = new Vector3(0, -300f, -10f);
        f.Player.position = new Vector3(0, -306f, 0);
        Drain(f);
        for (int i = 0; i < 32; i++) { f.Player.position += Vector3.down * 3f; f.Camera.transform.position += Vector3.down * 3f; Drain(f); }
#if UNITY_EDITOR
        long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
#endif
        int created = f.Grid.CreatedRockCount;
        bool bounds = true;
        for (int i = 0; i < 1000; i++)
        {
            f.Player.position += Vector3.down * 3f;
            f.Camera.transform.position += Vector3.down * 3f;
            f.Tick();
            bounds &= f.Grid.TotalRockCount <= 768 && f.Grid.LoadedCellCount <= 768;
        }
#if UNITY_EDITOR
        long allocated = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
        Check(allocated == 0, "1000 warmed camera streaming steps allocate " + allocated + " managed bytes (spawner only)");
#endif
        Check(bounds && f.Grid.CreatedRockCount == created, "1000 camera steps reuse the same bounded rock pool");
        Check(VisibleCovered(f), "Camera viewport stays covered after the long streaming route");
    }
}
