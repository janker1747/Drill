using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Runs only in a separate verification project, including the WebGL player.
public sealed class ExperienceCollectionVerification : MonoBehaviour
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly StringBuilder report = new();
    private int checks, failures;
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Flags).SetValue(target, value);
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Flags).GetValue(target);
    private static Action<T> Bind<T>(UIPlayer ui, string name) => (Action<T>)Delegate.CreateDelegate(typeof(Action<T>), ui, typeof(UIPlayer).GetMethod(name, Flags));
    private void Check(bool value, string label)
    {
        checks++;
        if (!value) failures++;
        report.AppendLine((value ? "PASS " : "FAIL ") + label);
    }

    private IEnumerator Start()
    {
        yield return null;
        try { Verify(); }
        catch (Exception e) { Check(false, "Unhandled exception: " + e); }
        report.AppendLine("RESULT: " + (checks - failures) + "/" + checks + " passed");
        string result = report.ToString();
        Debug.Log("EXPERIENCE_REPORT_BEGIN\n" + result + "EXPERIENCE_REPORT_END");
#if UNITY_EDITOR
        string output = Path.GetFullPath("../../Tests/ExperienceCollection/PlayMode-results.txt");
        File.WriteAllText(output, result);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
#else
        // Allows the browser harness to read the result without relying on timing.
        gameObject.name = failures == 0 ? "EXPERIENCE_TESTS_PASSED" : "EXPERIENCE_TESTS_FAILED";
#endif
    }

    private void Verify()
    {
        var cameraObject = new GameObject("Test camera");
        var camera = cameraObject.AddComponent<Camera>();
        cameraObject.tag = "MainCamera";
        camera.orthographic = true;
        camera.orthographicSize = 5f;
        camera.transform.position = new Vector3(0f, 0f, -10f);
        camera.backgroundColor = new Color32(34, 32, 52, 255);
        var state = new GameObject("Test Player").AddComponent<PlayerSystem>();
        state.enabled = false;
        Set(state, "startingExperienceRequirement", 3);
        Set(state, "experienceRequirementGrowth", 2);

        var texture = new Texture2D(16, 16);
        var pixels = new Color32[256];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 215, 70, 255);
        texture.SetPixels32(pixels); texture.Apply(); texture.filterMode = FilterMode.Point;
        var sprite = Sprite.Create(texture, new Rect(0, 0, 16, 16), Vector2.one * 0.5f, 16f);
        var root = new GameObject("Test HUD", typeof(RectTransform), typeof(Canvas));
        root.SetActive(false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var targetObject = new GameObject("PlayerLvlImage", typeof(RectTransform));
        var target = targetObject.GetComponent<RectTransform>();
        target.SetParent(root.transform, false);
        target.sizeDelta = new Vector2(200f, 40f);
        target.anchoredPosition = new Vector2(0f, 180f);
        var fillObject = new GameObject("FillingSprite", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillObject.transform.SetParent(target, false);
        var fill = fillObject.GetComponent<Image>();
        fill.sprite = sprite; fill.fillAmount = 0f; fill.raycastTarget = false;
        var ui = root.AddComponent<UIPlayer>();
        Set(ui, "playerSystem", state);
        root.SetActive(true);
        typeof(UIPlayer).GetMethod("Start", Flags).Invoke(ui, null);
        var show = Bind<ExperienceGainInfo>(ui, "ShowExperienceGain");
        var advance = Bind<float>(ui, "AdvanceExperience");
        Canvas.ForceUpdateCanvases();
        Check(ui.ExperienceIconCapacity == 16 && ui.ActiveExperienceIconCount == 0, "All 16 icon slots prewarm before the first pickup");
        Transform effectRoot = root.transform.Find("Experience Effects");
        var images = effectRoot.GetComponentsInChildren<Image>(true);
        int transformCount = root.GetComponentsInChildren<Transform>(true).Length;
        var ids = new int[images.Length];
        for (int i = 0; i < images.Length; i++) ids[i] = images[i].GetInstanceID();
        Check(images.Length == 16 && effectRoot.GetComponent<Canvas>() != canvas && effectRoot.GetComponent<GraphicRaycaster>() == null,
            "Fly icons use a separate nested canvas without a raycaster");
        bool raycasts = false;
        foreach (Image image in images) raycasts |= image.raycastTarget;
        Check(!raycasts, "Pooled visuals cannot intercept swipes or clicks");

        var random = UnityEngine.Random.state;
        state.AddExperience(1, new Vector3(-2f, -2f), sprite);
        Check(state.CurrentExperience == 1 && ui.ActiveExperienceIconCount == 1 && fill.fillAmount == 0f,
            "Real pickup awards XP immediately and defers bar feedback until arrival");
        Check(random.Equals(UnityEngine.Random.state), "Visual paths do not consume gameplay random numbers");
        Image active = null;
        foreach (Image image in images) if (image.gameObject.activeSelf) active = image;
        var rect = active.rectTransform;
        Vector2 beforePosition = rect.anchoredPosition;
        advance(0f);
        Check(rect.anchoredPosition == beforePosition, "Zero elapsed time leaves flight unchanged");
        advance(0.02f);
        Check(rect.anchoredPosition != beforePosition && rect.localRotation != Quaternion.identity,
            "Flight still moves, rotates and scales along the arc");
        advance(100f);
        Check(ui.ActiveExperienceIconCount == 0 && Mathf.Abs(fill.fillAmount - state.ExperienceProgress) < 0.0001f,
            "Arrival returns the icon to the pool and finishes at authoritative XP progress");
        Check(!active.gameObject.activeSelf && active.sprite == null, "Returned icon hides and releases its previous sprite reference");

        // A later pickup can have a much shorter path than an earlier one.
        Vector3 near = camera.ScreenToWorldPoint(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f + 180f, 10f));
        show(new ExperienceGainInfo(1, 2, 10, 0, new Vector3(-3f, -3f), sprite));
        show(new ExperienceGainInfo(1, 8, 10, 0, near, sprite));
        advance(0.06f);
        Check(ui.ActiveExperienceIconCount == 1, "Shorter second flight can arrive before the first");
        advance(0.2f);
        Check(Mathf.Abs(fill.fillAmount - 0.8f) < 0.0001f, "Newer arrival shows the latest progress");
        advance(100f);
        Check(Mathf.Abs(fill.fillAmount - 0.8f) < 0.0001f, "Late older arrival never rolls the XP bar back");

        show(new ExperienceGainInfo(1, 1, 10, 2, near, sprite));
        advance(0.06f);
        advance(0.05f);
        float inLevelEnd = fill.fillAmount;
        show(new ExperienceGainInfo(1, 4, 10, 0, near, sprite));
        advance(0.06f);
        Check(fill.fillAmount > inLevelEnd, "Frequent arrivals do not restart or stall the level-completion phase");
        advance(100f);
        Check(Mathf.Abs(fill.fillAmount - 0.4f) < 0.0001f, "Multi-level gain finishes at the newest remainder");

        for (int i = 0; i < 1000; i++) state.AddExperience(1, new Vector3(-2f, -2f), sprite);
        Check(ui.ActiveExperienceIconCount == 16 && effectRoot.childCount == 16 && root.GetComponentsInChildren<Transform>(true).Length == transformCount,
            "1000 simultaneous pickups stay within the same 16 prewarmed objects");
        Check(state.Level == 31 && state.CurrentExperience == 41 && state.ExperienceToNextLevel == 63,
            "Pool saturation loses no gameplay XP or level-ups (1001 total XP)");
        advance(100f);
        Check(ui.ActiveExperienceIconCount == 0 && Mathf.Abs(fill.fillAmount - state.ExperienceProgress) < 0.0001f,
            "Saturated pool drains and displays the latest actual player progress");
        bool same = true;
        var reused = effectRoot.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < ids.Length; i++) same &= ids[i] == reused[i].GetInstanceID();
        Check(same, "No pickup replaced or recreated any pooled icon");

        Time.timeScale = 0f;
        state.AddExperience(1, Vector3.zero, sprite);
        // Call the actual frame callback while scaled time is paused.
        var lateUpdate = (Action)Delegate.CreateDelegate(typeof(Action), ui, typeof(UIPlayer).GetMethod("LateUpdate", Flags));
        lateUpdate();
        advance(100f);
        Check(ui.ActiveExperienceIconCount == 0 && Mathf.Abs(fill.fillAmount - state.ExperienceProgress) < 0.0001f,
            "UI animation advances independently of gameplay time scale");
        Time.timeScale = 1f;

        state.AddExperience(1, Vector3.zero, sprite);
        ui.enabled = false;
        Check(ui.ActiveExperienceIconCount == 0, "Disabling UI cancels all active visuals");
        state.AddExperience(3, Vector3.zero, sprite);
        ui.enabled = true;
        Check(ui.ActiveExperienceIconCount == 0 && Mathf.Abs(fill.fillAmount - state.ExperienceProgress) < 0.0001f,
            "Re-enabled UI resynchronizes to actual XP without resurrecting old flights");
        int currentXP = state.CurrentExperience;
        state.AddExperience(1, Vector3.zero, sprite);
        Check(state.CurrentExperience == currentXP + 1 && ui.ActiveExperienceIconCount == 1,
            "Re-enable subscribes once and reuses the same pool");
        advance(100f);
        state.AddExperience(1, Vector3.zero, null);
        Check(ui.ActiveExperienceIconCount == 0, "Missing sprite safely updates the bar without an icon");
        advance(100f);
        Check(Mathf.Abs(fill.fillAmount - state.ExperienceProgress) < 0.0001f, "Sprite-free pickup still shows correct progress");
        Set(ui, "experienceWorldCamera", null);
        camera.enabled = false;
        cameraObject.tag = "Untagged";
        state.AddExperience(1, Vector3.zero, sprite);
        advance(100f);
        Check(ui.ActiveExperienceIconCount == 0 && Mathf.Abs(fill.fillAmount - state.ExperienceProgress) < 0.0001f,
            "Missing world camera safely falls back to the XP bar");
        camera.enabled = true; cameraObject.tag = "MainCamera";
        Set(ui, "experienceWorldCamera", camera);

        // Detached delegates keep reflection and test strings outside the measured region.
        var info = new ExperienceGainInfo(1, 7, 10, 0, Vector3.zero, sprite);
        for (int i = 0; i < 100; i++) { show(info); advance(100f); }
#if UNITY_EDITOR
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) { show(info); advance(100f); }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Check(allocated == 0, "1000 warmed pickup/flight/fill cycles allocate " + allocated + " managed bytes (UI methods only)");
#endif
        for (int i = 0; i < 100; i++) show(info);
        advance(100f);
        Check(effectRoot.childCount == 16 && ui.ActiveExperienceIconCount == 0,
            "Repeated cycles keep the pool bounded and reusable");

        // Camera canvas and resizing use the same coordinate conversion as overlay mode.
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;
        Canvas.ForceUpdateCanvases();
        show(info);
        Check(ui.ActiveExperienceIconCount == 1, "Screen-space camera canvas supports flight conversion");
        advance(100f);
        Check(Mathf.Abs(fill.fillAmount - 0.7f) < 0.0001f, "Camera canvas flight reaches the expected XP value");
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        Canvas.ForceUpdateCanvases();
        show(info);
        Check(ui.ActiveExperienceIconCount == 1, "Returning to overlay mode keeps the pool operational");
        advance(100f);

        // A HUD with no XP bindings should be safe and should not allocate a useless pool.
        root.SetActive(false);
        var missingRoot = new GameObject("HUD without XP", typeof(RectTransform), typeof(Canvas));
        missingRoot.SetActive(false);
        var missingUi = missingRoot.AddComponent<UIPlayer>();
        Set(missingUi, "playerSystem", state);
        missingRoot.SetActive(true);
        state.AddExperience(1, Vector3.zero, sprite);
        Check(missingUi.ExperienceIconCapacity == 0, "Unconfigured HUD skips icon allocation and accepts gameplay events safely");
    }
}
