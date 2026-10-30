using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MetaProgressionVerification : MonoBehaviour
{
    private readonly StringBuilder report = new();
    private int checks;
    private int failures;
    private static T Get<T>(object target, string name) => (T)target.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Set(object target, string name, object value) => target.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Tick(object target, string name) => target.GetType()
        .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static float SwipeLength => Mathf.Max(100f, Mathf.Min(Screen.width, Screen.height) * 0.5f);
    private static void FinishSlide(MetaProgressionMenu menu) => Get<Tween>(menu, "slideTween")?.Complete(true);
    private static void FinishStep(PlayerMovement movement) => Get<Sequence>(movement, "moveSequence")?.Complete(true);
    private static bool IsOffscreen(MetaProgressionMenu menu)
    {
        Canvas.ForceUpdateCanvases();
        var rect = menu.GetComponent<RectTransform>();
        var parent = (RectTransform)rect.parent;
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, rect);
        var group = menu.GetComponent<CanvasGroup>();
        return bounds.min.x >= parent.rect.xMax && group.alpha == 0f &&
            !group.interactable && !group.blocksRaycasts && !menu.BlocksMovement;
    }
    private void Check(bool condition, string label)
    {
        checks++;
        if (!condition) failures++;
        report.AppendLine((condition ? "PASS " : "FAIL ") + label);
    }

    private IEnumerator Start()
    {
        DontDestroyOnLoad(gameObject);
        yield return null;
        yield return null;
        try { VerifyButtons(); }
        catch (Exception exception) { Check(false, exception.ToString()); }
        FindFirstObjectByType<UIPlayer>().Restart();
        yield return WaitForReload();
        yield return null;
        try { VerifyReloadAndDeath(); }
        catch (Exception exception) { Check(false, exception.ToString()); }
        foreach (string suffix in new[] { "Moves", "Damage", "Health", "Speed" })
            PlayerPrefs.DeleteKey("Drill.MetaProgression." + suffix);
        PlayerPrefs.Save();
        FindFirstObjectByType<UIPlayer>().Restart();
        yield return WaitForReload();
        yield return null;
        try { VerifyFreshRunUpgradeLock(); }
        catch (Exception exception) { Check(false, exception.ToString()); }
        report.AppendLine($"Checks: {checks}; failures: {failures}");
        File.WriteAllText(Path.GetFullPath("../MetaProgression-results.txt"), report.ToString());
        UnityEditor.EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    private IEnumerator WaitForReload()
    {
        var previous = FindFirstObjectByType<PlayerSystem>();
        for (int frame = 0; frame < 600 && previous != null; frame++) yield return null;
        Check(previous == null, "Restart finishes loading a new scene");
    }

    private void VerifyButtons()
    {
        var state = FindFirstObjectByType<PlayerSystem>();
        var menu = FindFirstObjectByType<MetaProgressionMenu>();
        var movement = FindFirstObjectByType<PlayerMovement>();
        var ui = FindFirstObjectByType<UIPlayer>();
        var camera = FindFirstObjectByType<CameraFollow>();
        FindFirstObjectByType<ChazerController>().enabled = false;
        state.enabled = false;
        movement.enabled = false;
        var moves = Get<Button>(menu, "movesButton");
        var damage = Get<Button>(menu, "damageButton");
        var health = Get<Button>(menu, "healthButton");
        var speed = Get<Button>(menu, "speedButton");
        Check(menu.gameObject.name == "MetaProgressionMenu" && moves != null && damage != null &&
            health != null && speed != null, "Scene menu references all four existing upgrade buttons");
        Check(state.MaxMoves == 10 && state.CurrentMoves == 10 && state.DrillDamage == 1 &&
            state.MaxHealth == 1 && state.CurrentHealth == 1, "Clean save uses Inspector starting characteristics");
        Check(state.Phase == RunPhase.WaitingForStart && IsOffscreen(menu),
            "Fresh run waits for the first step with the entire menu outside the screen");
        Vector3 playerPosition = movement.transform.position;
        Check(!movement.TryMove(Vector2Int.left) && !movement.TryMove(Vector2Int.right) &&
            !movement.TryMove(Vector2Int.up) && state.CurrentMoves == 10 && movement.transform.position == playerPosition,
            "First movement rejects left, right and up without spending moves");
        Check(!movement.HandleSwipe(Vector2.left * 0.001f) && !menu.IsOpen,
            "Small gestures do not open the menu");
        moves.onClick.Invoke();
        Check(state.MaxMoves == 10, "Hidden menu buttons cannot buy upgrades");
        Set(camera, "smoothTime", 0f);
        Vector2 offset = Get<Vector2>(camera, "offset");
        camera.transform.position = new Vector3(playerPosition.x + offset.x, playerPosition.y + offset.y + 5f,
            camera.transform.position.z);
        Vector3 waitingCamera = camera.transform.position;
        Tick(camera, "LateUpdate");
        Check(camera.transform.position == waitingCamera, "Camera stays still before the run starts");

        Check(movement.HandleSwipe(Vector2.left * SwipeLength) && menu.IsOpen && menu.IsTransitioning &&
            state.CurrentMoves == 10 && movement.transform.position == playerPosition,
            "Left swipe opens the menu without moving or spending a move");
        moves.onClick.Invoke();
        Check(state.MaxMoves == 10 && !moves.interactable, "Buttons remain disabled during the opening animation");
        FinishSlide(menu);
        Check(menu.IsOpen && !menu.IsTransitioning && menu.GetComponent<CanvasGroup>().interactable &&
            menu.GetComponent<CanvasGroup>().blocksRaycasts, "Opening animation enables the panel and its buttons");
        Check(!movement.TryMove(Vector2Int.down) && !movement.HandleSwipe(Vector2.down * SwipeLength) &&
            state.CurrentMoves == 10, "Open menu blocks the first downward movement");
        int events = 0;
        state.MovesChanged += (_, _) => events++;
        moves.onClick.Invoke();
        Check(state.MaxMoves == 11 && state.CurrentMoves == 11 && events == 1 && ui.DisplayedMoves == 11 &&
            Get<TMP_Text>(ui, "_moveCountText").text == "11", "Pre-run move upgrade increases capacity, current moves and HUD once");
        menu.gameObject.SetActive(false);
        menu.gameObject.SetActive(true);
        Check(IsOffscreen(menu), "Re-enabling the menu keeps it hidden and non-interactive");
        menu.OpenMenu();
        FinishSlide(menu);
        int otherClicks = 0;
        moves.onClick.AddListener(() => otherClicks++);
        moves.onClick.Invoke();
        Check(state.MaxMoves == 12 && state.CurrentMoves == 12 && events == 2 && otherClicks == 1,
            "Reopening menu does not duplicate listeners or remove unrelated listeners");

        health.onClick.Invoke();
        var icons = Get<Image[]>(ui, "healthIcons");
        Check(state.MaxHealth == 2 && state.CurrentHealth == 2 && !health.interactable &&
            icons[1].gameObject.activeSelf && icons[1].sprite == Get<Sprite>(ui, "fullHeart"),
            "Health upgrade grants a second full heart and disables the capped button");
        health.onClick.Invoke();
        Check(state.MaxHealth == 2 && state.CurrentHealth == 2, "Repeated health upgrade cannot exceed the existing cap");
        for (int i = 0; i < 8; i++) damage.onClick.Invoke();
        Check(state.DrillDamage == 5 && !damage.interactable && Get<TMP_Text>(menu, "damageValue").text.Contains("MAX"),
            "Damage stops at five and menu displays MAX");

        float previousSpeed = state.MovementSpeed;
        speed.onClick.Invoke();
        Check(Mathf.Abs(state.MovementSpeed - previousSpeed - 1f) < 0.0001f,
            "Speed button increases movement speed by one cell per second");
        Check(Get<TMP_Text>(menu, "movesValue").text.Contains("12") &&
            Get<TMP_Text>(menu, "speedValue").text.Contains(state.MovementSpeed.ToString("0.##")),
            "Menu labels display upgraded characteristic values using the current locale");
        Check(!state.TryUpgradeMaxMoves(0) && !state.TryUpgradeDrillDamage(-1) &&
            !state.TryUpgradeMaxHealth(0) && !state.TryUpgradeMovementSpeed(float.NaN),
            "Invalid upgrade amounts are rejected");
        var drag = new PointerEventData(EventSystem.current)
        {
            pressPosition = Vector2.zero, position = Vector2.right * SwipeLength, eligibleForClick = true
        };
        ExecuteEvents.Execute(menu.gameObject, drag, ExecuteEvents.beginDragHandler);
        ExecuteEvents.Execute(menu.gameObject, drag, ExecuteEvents.endDragHandler);
        Check(!drag.eligibleForClick && !menu.IsOpen && menu.IsTransitioning && !moves.interactable &&
            !menu.GetComponent<CanvasGroup>().interactable && !movement.TryMove(Vector2Int.down),
            "UI swipe right cancels button clicking and disables interaction immediately while closing");
        Tween closingTween = Get<Tween>(menu, "slideTween");
        menu.CloseMenu();
        Check(Get<Tween>(menu, "slideTween") == closingTween, "Repeated CloseMenu does not restart the closing animation");
        FinishSlide(menu);
        menu.CloseMenu();
        Check(IsOffscreen(menu) && state.CurrentMoves == 12, "CloseMenu hides every child graphic without spending moves");

        menu.OpenMenu();
        menu.CloseMenu();
        menu.OpenMenu();
        FinishSlide(menu);
        Check(menu.IsOpen && moves.interactable, "Rapid open-close-open safely reverses the animation");
        menu.CloseMenu();
        FinishSlide(menu);
        moves.onClick.Invoke();
        Check(state.MaxMoves == 12, "Closed menu buttons remain blocked after buying upgrades");

        Check(movement.TryMove(Vector2Int.down) && state.Phase == RunPhase.Starting && state.CurrentMoves == 11,
            "First accepted downward step spends one move and enters Starting");
        menu.OpenMenu();
        Check(!menu.IsOpen && !movement.TryMove(Vector2Int.right) && !state.TryUpgradeMaxMoves() &&
            !state.TryUpgradeMovementSpeed(), "First step locks menu, upgrades and other moves immediately");
        Set(state, "recoveryElapsed", state.MoveRecoveryTime * 100f);
        Tick(state, "Update");
        Tick(camera, "LateUpdate");
        Check(state.CurrentMoves == 11 && camera.transform.position == waitingCamera,
            "Recovery and camera remain paused until the first step completes");
        Sequence sequence = Get<Sequence>(movement, "moveSequence");
        Check(sequence.Duration() < 1f / previousSpeed && Mathf.Abs(sequence.Duration() - 1f / state.MovementSpeed) < 0.0001f,
            "Upgraded speed shortens the actual first grid movement tween");
        FinishStep(movement);
        Tick(camera, "LateUpdate");
        Check(state.IsPlaying && camera.transform.position != waitingCamera,
            "Completing the first downward step starts the game and camera following");
        Check(movement.HandleSwipe(Vector2.left * SwipeLength) && !menu.IsOpen && state.CurrentMoves == 10,
            "During the run, left swipe moves the player instead of opening the menu");
        FinishStep(movement);
        Check(movement.TryMove(Vector2Int.up), "Upward movement becomes available after the first step");
        FinishStep(movement);
        Check(movement.TryMove(Vector2Int.right), "Rightward movement becomes available after the first step");
        FinishStep(movement);
        Set(state, "recoveryElapsed", state.MoveRecoveryTime * 100f);
        Tick(state, "Update");
        Check(state.CurrentMoves == 12 && state.RecoveryProgress == 1f,
            "Move recovery fills the upgraded capacity");
    }

    private void VerifyReloadAndDeath()
    {
        var state = FindFirstObjectByType<PlayerSystem>();
        var menu = FindFirstObjectByType<MetaProgressionMenu>();
        var movement = FindFirstObjectByType<PlayerMovement>();
        FindFirstObjectByType<ChazerController>().enabled = false;
        movement.enabled = false;
        Check(state.MaxMoves == 12 && state.CurrentMoves == 12 && state.DrillDamage == 5 &&
            state.MaxHealth == 2 && state.CurrentHealth == 2 && Mathf.Abs(state.MovementSpeed - 7.666667f) < 0.0001f,
            "Scene reload restores each saved upgrade exactly once with full resources");
        Check(state.Phase == RunPhase.WaitingForStart && IsOffscreen(menu),
            "Restart resets the run phase and hides the menu while keeping upgrades");
        menu.OpenMenu();
        FinishSlide(menu);
        Check(menu.IsOpen && !Get<Button>(menu, "healthButton").interactable &&
            !Get<Button>(menu, "damageButton").interactable && Get<Button>(menu, "movesButton").interactable,
            "Restarted menu opens again and reflects saved upgrade caps");
        menu.CloseMenu();
        FinishSlide(menu);
        Check(movement.TryMove(Vector2Int.down), "Restarted run requires another first downward step");
        FinishStep(movement);
        state.TakeDamage(1);
        Check(state.CurrentHealth == 1 && !state.IsDead, "Upgraded health survives one hit");
        state.TakeDamage(1);
        Get<Button>(menu, "movesButton").onClick.Invoke();
        Get<Button>(menu, "speedButton").onClick.Invoke();
        Get<Button>(menu, "healthButton").onClick.Invoke();
        Check(state.IsDead && state.CurrentHealth == 0 && state.MaxMoves == 12 &&
            Mathf.Abs(state.MovementSpeed - 7.666667f) < 0.0001f &&
            !Get<Button>(menu, "movesButton").interactable && !Get<Button>(menu, "speedButton").interactable,
            "Death disables upgrades and button invocation cannot resurrect or change the player");
        menu.OpenMenu();
        Check(state.Phase == RunPhase.Finished && !menu.IsOpen, "Finished run cannot reopen the menu before Restart");
    }

    private void VerifyFreshRunUpgradeLock()
    {
        var state = FindFirstObjectByType<PlayerSystem>();
        var menu = FindFirstObjectByType<MetaProgressionMenu>();
        var movement = FindFirstObjectByType<PlayerMovement>();
        FindFirstObjectByType<ChazerController>().enabled = false;
        movement.enabled = false;
        Check(state.Phase == RunPhase.WaitingForStart && state.DrillDamage == 1 && state.MaxHealth == 1 && IsOffscreen(menu),
            "Restart after death restores the waiting state and hidden menu");
        movement.TryMove(Vector2Int.down);
        Check(!state.TryUpgradeMaxMoves() && !state.TryUpgradeDrillDamage() && !state.TryUpgradeMaxHealth() &&
            !state.TryUpgradeMovementSpeed(), "All four upgrade APIs reject purchases during the first step, below their caps");
        FinishStep(movement);
        menu.OpenMenu();
        menu.UpgradeMoves();
        menu.UpgradeDamage();
        menu.UpgradeHealth();
        menu.UpgradeSpeed();
        Check(state.IsPlaying && !menu.IsOpen && !state.TryUpgradeMaxMoves() && !state.TryUpgradeDrillDamage() &&
            !state.TryUpgradeMaxHealth() && !state.TryUpgradeMovementSpeed() && state.MaxMoves == 10 &&
            state.DrillDamage == 1 && state.MaxHealth == 1 && Mathf.Abs(state.MovementSpeed - 6.666667f) < 0.0001f,
            "All four upgrades stay locked during active gameplay even through direct public methods");
    }
}
