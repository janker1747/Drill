using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering;

public sealed class RunUIVerification : MonoBehaviour
{
    private readonly StringBuilder report = new();
    private int checks, failures;
    private static FieldInfo Field(object target, string name) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
    private static void Set(object target, string name, object value) => Field(target, name).SetValue(target, value);
    private static T Get<T>(object target, string name) => (T)Field(target, name).GetValue(target);
    private static void Tick(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private void Check(bool condition, string label)
    {
        checks++;
        if (!condition) failures++;
        report.AppendLine((condition ? "PASS " : "FAIL ") + label);
    }

    private static void Capture(UIPlayer ui, string name, int width, int height)
    {
        var camera = Camera.main;
        var canvas = ui.GetComponent<Canvas>();
        RenderMode mode = canvas.renderMode;
        Camera oldCamera = canvas.worldCamera;
        float oldDistance = canvas.planeDistance;
        float aspect = camera.aspect;
        RenderTexture oldTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        var target = new RenderTexture(width, height, 24);
        target.Create();
        camera.targetTexture = target;
        camera.aspect = (float)width / height;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;
        Tick(ui.GetComponent<CanvasScaler>(), "Handle");
        Canvas.ForceUpdateCanvases();
        RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
        RenderTexture.active = target;
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        pixels.Apply();
        File.WriteAllBytes(Path.GetFullPath("../RunUI-previews/" + name + ".png"), pixels.EncodeToPNG());
        Destroy(pixels);
        RenderTexture.active = previousActive;
        camera.targetTexture = oldTarget;
        camera.aspect = aspect;
        canvas.renderMode = mode;
        canvas.worldCamera = oldCamera;
        canvas.planeDistance = oldDistance;
        Tick(ui.GetComponent<CanvasScaler>(), "Handle");
        Canvas.ForceUpdateCanvases();
        target.Release();
        Destroy(target);
    }

    private IEnumerator Start()
    {
        DontDestroyOnLoad(gameObject);
        yield return null;
        yield return null;
        var state = FindFirstObjectByType<PlayerSystem>();
        var movement = FindFirstObjectByType<PlayerMovement>();
        var spawner = FindFirstObjectByType<RockGridSpawner>();
        var ui = FindFirstObjectByType<UIPlayer>();
        movement.enabled = false;
        state.enabled = false;
        FindFirstObjectByType<ChazerController>().enabled = false;
        Set(movement, "limitToCameraTop", false);
        Set(state, "maxHealth", 2);
        Set(state, "maxMoves", 30);
        Tick(state, "Awake");
        ui.RefreshDisplay();
        var icons = Get<Image[]>(ui, "healthIcons");
        var full = Get<Sprite>(ui, "fullHeart");
        var empty = Get<Sprite>(ui, "emptyHeart");
        var panel = Get<GameObject>(ui, "gameOverRoot");
        Check(icons.Length == 2 && icons[0].gameObject.activeSelf && icons[1].gameObject.activeSelf &&
            icons[0].sprite == full && icons[1].sprite == full, "HUD shows two full heart images for two HP");
        Check(!panel.activeSelf && Get<TMP_Text>(ui, "depthText").text == "Глубина: 0 м", "Fresh run starts at zero depth with death screen hidden");
        Check(FindFirstObjectByType<EventSystem>() != null && ui.GetComponent<GraphicRaycaster>() != null,
            "Scene has event system and raycaster for the restart button");
        Check(ui.transform.Find("Run HUD/Health").GetComponent<RectTransform>().anchorMax == Vector2.one,
            "Heart images are anchored to the upper right");

        void Step(Vector2Int direction)
        {
            Check(movement.TryMove(direction), "Grid step accepted: " + direction);
            Set(movement, "stepElapsed", 1f);
            Tick(movement, "UpdateStep");
            Tick(state, "LateUpdate");
        }
        for (int i = 0; i < 4; i++) Step(Vector2Int.down);
        Check(Mathf.Abs(state.MaximumDepth - 24f) < 0.001f && Get<TMP_Text>(ui, "depthText").text == "Глубина: 24 м",
            "Depth tracks 6 meters per cell and updates the HUD");
        Check(state.DestroyedBlocks == 4 && spawner.DestroyedRockCount == 4, "Only four actual rock destructions count");
        Step(Vector2Int.up);
        Step(Vector2Int.up);
        Check(state.MaximumDepth == 24f && state.DestroyedBlocks == 4, "Climbing and revisiting empty cells preserve maximum depth and block count");
        state.IncreaseLevel();
        state.IncreaseLevel();
        state.TakeDamage(1);
        Check(state.CurrentHealth == 1 && icons[0].sprite == full && icons[1].sprite == empty && !panel.activeSelf,
            "Nonfatal damage empties exactly one heart and keeps the run active");
        state.TakeDamage(0);
        state.TakeDamage(-1);
        Check(state.CurrentHealth == 1, "Zero and negative damage do not change HP");
        Directory.CreateDirectory(Path.GetFullPath("../RunUI-previews"));
        yield return null;
        Capture(ui, "hud", 540, 960);
        yield return null;

        Check(movement.TryMove(Vector2Int.down), "Start a step for a fatal hit during interpolation");
        Set(movement, "stepElapsed", 0.075f);
        Tick(movement, "UpdateStep");
        int deaths = 0;
        state.Died += () => deaths++;
        state.TakeDamage(5);
        Vector3 stopped = movement.transform.position;
        int moves = state.CurrentMoves;
        Check(state.IsDead && state.CurrentHealth == 0 && panel.activeSelf && icons[0].sprite == empty && icons[1].sprite == empty,
            "Fatal damage opens the death screen immediately and empties hearts");
        Check(Get<TMP_Text>(ui, "finalDepthText").text == "24 м" && Get<TMP_Text>(ui, "finalBlocksText").text == "4" &&
            Get<TMP_Text>(ui, "finalLevelText").text == "3", "Death screen displays actual depth, destroyed blocks and final level");
        Check(!movement.TryMove(Vector2Int.up) && !movement.TryMove(Vector2Int.down) &&
            !movement.TryMove(Vector2Int.left) && !movement.TryMove(Vector2Int.right), "Death blocks every movement direction");
        Tick(movement, "UpdateStep");
        Check(movement.transform.position == stopped && !Get<bool>(movement, "isMoving") && state.CurrentMoves == moves,
            "Death stops an unfinished step without spending more moves");
        state.TakeDamage(1);
        Check(deaths == 1, "Repeated damage emits the death event only once");
        Tick(state, "Update");
        Check(state.CurrentMoves == moves, "Moves do not regenerate after death");
        movement.transform.position -= Vector3.up * 30f;
        Tick(state, "LateUpdate");
        Check(state.MaximumDepth == 24f, "Final depth freezes after death");
        movement.transform.position = stopped;
        var restart = Get<Button>(ui, "restartButton");
        Check(restart.interactable && EventSystem.current.currentSelectedGameObject == restart.gameObject,
            "Restart is interactable and selected for keyboard navigation");
        yield return null;
        yield return null;
        Capture(ui, "game-over", 540, 960);
        Capture(ui, "game-over-landscape", 960, 540);
        for (int i = 0; i < 5; i++) yield return null;

        restart.onClick.Invoke();
        for (int i = 0; i < 300 && (state != null || FindFirstObjectByType<PlayerSystem>() == null); i++) yield return null;
        yield return null;
        var newState = FindFirstObjectByType<PlayerSystem>();
        var newSpawner = FindFirstObjectByType<RockGridSpawner>();
        var newUi = FindFirstObjectByType<UIPlayer>();
        Check(newState != null && newState.CurrentHealth == newState.MaxHealth && !newState.IsDead && newState.Level == 1 &&
            newState.MaximumDepth == 0f && newState.DestroyedBlocks == 0 && newSpawner.DestroyedRockCount == 0,
            "Actual restart reloads the scene with full HP, level one, zero depth and zero blocks");
        Check(newUi != null && !Get<GameObject>(newUi, "gameOverRoot").activeSelf && newState.CurrentMoves == newState.MaxMoves,
            "Restart hides death screen and restores the move budget");
        report.AppendLine($"RESULT: {checks - failures}/{checks} passed");
        File.WriteAllText(Path.GetFullPath("../RunUI-results.txt"), report.ToString());
        Debug.Log(report.ToString());
        UnityEditor.EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}
