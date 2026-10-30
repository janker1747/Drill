using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DG.Tweening;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Checks and renders the actual launch timeline without settling or modifying the wallet.</summary>
public static class HubDeparturePreview
{
    private const BindingFlags Fields = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Fields).GetValue(owner);
    private static StringBuilder report;
    private static int checks, failures;
    private static void Check(bool condition, string label)
    { checks++; if (!condition) failures++; report.AppendLine((condition ? "PASS " : "FAIL ") + label); }

    public static string VerifyAndCapture()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode in the prepared hub.");
        var hub = Object.FindFirstObjectByType<HubController>();
        if (hub == null || !hub.IsDocked) throw new InvalidOperationException("The player must still be docked.");
        report = new StringBuilder(); checks = failures = 0;
        var world = Object.FindFirstObjectByType<HubWorld>();
        var view = Object.FindFirstObjectByType<HubView>();
        var player = Object.FindFirstObjectByType<PlayerSystem>();
        var movement = player.GetComponent<PlayerMovement>();
        var economy = Object.FindFirstObjectByType<RockEconomy>();
        var grid = Object.FindFirstObjectByType<RockGridSpawner>();
        var camera = Camera.main;
        var follow = camera.GetComponent<CameraFollow>();
        var advanceCamera = typeof(CameraFollow).GetMethod("Follow", Fields);
        var renderers = world.GetComponentsInChildren<SpriteRenderer>(true);
        var alphas = renderers.Select(r => r.color.a).ToArray();
        var model = world.transform.Find("Solid carrier");
        Check(model != null && world.transform.childCount == 1, "The complete carrier has one visual assembly");
        // Play Mode objects do not retain Editor prefab-instance handles; compare the saved assembly itself.
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HubDepartureSetup.PrefabPath);
        Check(model != null && prefab != null && prefab.GetComponentsInChildren<SpriteRenderer>(true).Select(r => r.name).OrderBy(n => n)
            .SequenceEqual(renderers.Select(r => r.name).OrderBy(n => n)), "Floor, shell and airlock match the saved carrier prefab");
        var deck = model.Find("Grid-aligned deck"); var shell = model.Find("Carrier shell");
        Vector3 deckLocal = deck.localPosition, shellLocal = shell.localPosition;
        Vector3 origin = world.transform.position;
        int moves = player.CurrentMoves; long balance = economy.Progression.Balance;
        float originalAspect = camera.aspect;
        var snapshots = new[] { "00-prepared", "01-driving", "02-clear-ramp", "03-departing", "04-outside", "05-gameplay" };
        Directory.CreateDirectory("Tests/HubDeparture/Previews");
        Capture(snapshots[0], 960, 540);
        Check(movement.HandleSwipe(Vector2.down * Screen.height), "The real downward swipe starts departure");
        var timeline = Get<Sequence>(hub, "launch"); timeline.Pause();
        float duration = timeline.Duration(false), driveEnd = duration - world.DepartureDuration;
        Check(!movement.TryMove(Vector2Int.left) && !hub.RequestLaunch(), "Manual movement and duplicate starts are blocked during departure");
        bool unchangedOpacity = true, intactAssembly = true, stationaryWhileDriving = true;
        bool movedRight = false, resized = false; int snapshot = 1;
        try
        {
            int frames = Mathf.CeilToInt(duration * 60);
            for (int frame = 0; frame <= frames; frame++)
            {
                float time = Mathf.Min(frame / 60f, duration - .001f);
                if (!resized && time > driveEnd + world.DepartureDuration * .35f)
                { camera.aspect = 2f; resized = true; }
                timeline.Goto(time, false);
                var fade = Get<Tween>(view, "fade");
                if (fade != null && fade.IsActive()) fade.Goto(Mathf.Min(time, fade.Duration(false)), false);
                advanceCamera.Invoke(follow, new object[] { 1f / 60 });
                unchangedOpacity &= renderers.Select((r, i) => Mathf.Abs(r.color.a - alphas[i]) < .0001f).All(v => v);
                intactAssembly &= deck.localPosition == deckLocal && shell.localPosition == shellLocal;
                if (time < driveEnd - .001f) stationaryWhileDriving &= Vector3.Distance(world.transform.position, origin) < .0001f;
                if (time > driveEnd + .05f) movedRight |= world.transform.position.x > origin.x + .01f;
                if (snapshot == 1 && time >= driveEnd * .5f) Capture(snapshots[snapshot++], 960, 540);
                if (snapshot == 2 && time >= driveEnd)
                {
                    Check(Vector3.Distance(player.transform.position, hub.ExitPosition) < .001f, "The player reaches the grid exit before the carrier accelerates");
                    float top = player.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.enabled && r.sprite != null).Max(r => r.bounds.max.y);
                    Check(top < world.VisualBounds.min.y, "The complete player vehicle clears the ramp before the hub moves sideways");
                    Capture(snapshots[snapshot++], 960, 540);
                }
                if (snapshot == 3 && time >= driveEnd + world.DepartureDuration * .5f) Capture(snapshots[snapshot++], 960, 540);
            }
            float depth = Mathf.Abs(world.transform.position.z - camera.transform.position.z);
            float right = camera.ViewportToWorldPoint(new Vector3(1, .5f, depth)).x;
            Check(world.gameObject.activeSelf && world.VisualBounds.min.x > right, "The entire still-opaque carrier is outside the enlarged viewport before cleanup");
            Capture(snapshots[4], 960, 540);
            Check(unchangedOpacity, "No carrier renderer fades at any sampled animation frame");
            Check(intactAssembly, "Deck and shell retain their exact relative positions throughout departure");
            Check(stationaryWhileDriving && movedRight, "The carrier stays intact until the player clears it, then moves right");
            Check(player.CurrentMoves == moves && player.MaximumDepth == 0 && economy.Inventory.TotalRocks == 0, "The complete launch remains free of move cost, depth and loot");
            timeline.Complete(true);
            Check(!world.gameObject.activeSelf && player.IsPlaying && !hub.IsLaunching && !player.IsHubLaunching, "Gameplay begins after the carrier has left the viewport");
            Check(grid.SnapToCell(player.transform.position) == player.transform.position && player.transform.position == hub.ExitPosition, "The player ends exactly at the intended grid cell");
            Check(player.CurrentMoves == moves && player.MaximumDepth == 0 && economy.Progression.Balance == balance, "Finalizing departure preserves moves, the fresh depth origin and wallet");
            var pursuer = Object.FindFirstObjectByType<ChazerController>();
            Check(pursuer.DrilledCellCount == 0 && !pursuer.IsChasing, "The launch never advances the pursuer threshold");
            Capture(snapshots[5], 960, 540);
        }
        finally { camera.aspect = originalAspect; }
        string result = report.AppendLine("RESULT: " + (checks - failures) + "/" + checks + " passed").ToString();
        File.WriteAllText("Tests/HubDeparture/PlayMode-results.txt", result);
        return result;
    }

    private static void Capture(string name, int width, int height)
    {
        var camera = Camera.main; var ui = Object.FindFirstObjectByType<UIPlayer>(); var canvas = ui.GetComponent<Canvas>();
        var mode = canvas.renderMode; var oldCamera = canvas.worldCamera; float plane = canvas.planeDistance, aspect = camera.aspect;
        var previous = camera.targetTexture; var active = RenderTexture.active;
        var target = new RenderTexture(width, height, 24); target.Create();
        try
        {
            camera.targetTexture = target; camera.aspect = (float)width / height;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            typeof(CanvasScaler).GetMethod("Handle", Fields).Invoke(ui.GetComponent<CanvasScaler>(), null);
            Canvas.ForceUpdateCanvases(); Object.FindFirstObjectByType<HubView>()?.Layout(); Canvas.ForceUpdateCanvases();
            Object.FindFirstObjectByType<BackgroundScroll>()?.RefreshBackground();
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target; var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try { pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply(); File.WriteAllBytes("Tests/HubDeparture/Previews/" + name + ".png", pixels.EncodeToPNG()); }
            finally { Object.DestroyImmediate(pixels); }
        }
        finally
        {
            camera.targetTexture = previous; camera.aspect = aspect; canvas.renderMode = mode; canvas.worldCamera = oldCamera; canvas.planeDistance = plane;
            RenderTexture.active = active; target.Release(); Object.DestroyImmediate(target);
            typeof(CanvasScaler).GetMethod("Handle", Fields).Invoke(ui.GetComponent<CanvasScaler>(), null);
            Canvas.ForceUpdateCanvases(); Object.FindFirstObjectByType<HubView>()?.Layout();
            Object.FindFirstObjectByType<BackgroundScroll>()?.RefreshBackground();
        }
    }
}
