#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DG.Tweening;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class StartFlowVerification : MonoBehaviour
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly StringBuilder report = new();
    private int checks, failures;
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Flags).GetValue(target);
    private void Check(bool condition, string name)
    {
        checks++;
        if (!condition) failures++;
        report.AppendLine((condition ? "PASS " : "FAIL ") + name);
    }
    private static void FinishMenu(MetaProgressionMenu menu) => Get<Tween>(menu, "slideTween")?.Complete(true);
    private static void FinishStep(PlayerMovement movement)
    {
        for (int i = 0; i < 40; i++)
        {
            var tween = Get<Sequence>(movement, "moveSequence");
            if (tween == null) return;
            tween.Complete(true);
        }
        throw new InvalidOperationException("Step chain did not finish.");
    }

    private void Verify()
    {
        var player = FindFirstObjectByType<PlayerSystem>();
        var movement = FindFirstObjectByType<PlayerMovement>();
        var menu = FindFirstObjectByType<MetaProgressionMenu>();
        var shop = FindFirstObjectByType<RockShopView>();
        var chazer = FindFirstObjectByType<ChazerController>();
        var renderers = chazer.GetComponentsInChildren<Renderer>(true);
        Check(player.CanUpgrade && !menu.IsOpen && !shop.IsOpen, "A fresh run waits with both menus closed");
        Check(chazer.gameObject.activeInHierarchy && chazer.enabled && renderers.Length > 0 && renderers.All(r => !r.enabled), "Chazer is hidden while its controller stays active to collect the trail");
        int moves = player.CurrentMoves;
        Vector3 position = movement.transform.position;
        Check(!movement.HandleSwipe(Vector2.left * Screen.width) && !menu.IsOpen && !menu.BlocksMovement, "Left swipe does not open the workshop before the first step");
        Check(!movement.TryMove(Vector2Int.left) && !movement.HandleSwipe(Vector2.up * Screen.height) && !movement.HandleSwipe(Vector2.right * Screen.width), "Sideways and upward commands do not start the run");
        Check(player.Phase == RunPhase.WaitingForStart && player.CurrentMoves == moves && movement.transform.position == position, "Ignored startup gestures spend no moves and do not move the player");

        Get<Button>(menu, "openButton").onClick.Invoke();
        FinishMenu(menu);
        Check(menu.IsOpen && menu.BlocksMovement, "The workshop button still opens the upgrade window");
        Check(!movement.HandleSwipe(Vector2.left * Screen.width) && menu.IsOpen, "A left swipe does not toggle the already open workshop");
        Check(!movement.HandleSwipe(Vector2.down * Screen.height) && player.CurrentMoves == moves, "An open workshop blocks the start gesture without spending a move");
        Check(movement.HandleSwipe(Vector2.right * Screen.width), "A right swipe can still close the open workshop");
        FinishMenu(menu);
        Check(!menu.IsOpen && !menu.BlocksMovement && player.CanUpgrade, "Closing the workshop returns to the waiting state");
        shop.Open();
        Check(shop.IsOpen && !movement.HandleSwipe(Vector2.down * Screen.height) && player.CurrentMoves == moves, "The rock shop also blocks a downward start swipe");
        shop.Close();

        Check(movement.HandleSwipe(Vector2.down * Screen.height) && player.Phase == RunPhase.Starting, "The first downward swipe starts the run");
        var hub = player.GetComponent<HubController>();
        if (hub != null) Get<Sequence>(hub, "launch")?.Complete(true); else FinishStep(movement);
        Check(player.IsPlaying && player.CurrentMoves == moves - (hub == null ? 1 : 0), "The starting animation completes with a free departure from the hub");
        Check(!Get<Button>(menu, "openButton").gameObject.activeSelf && !Get<Button>(shop, "openButton").gameObject.activeSelf, "Shop and upgrade entry buttons disappear during the run");
        Check(chazer.DrilledCellCount < Get<int>(chazer, "drilledCellsToStart") && renderers.All(r => !r.enabled), "Chazer remains hidden during the head start");

        chazer.enabled = false;
        int drilled = chazer.DrilledCellCount;
        var record = typeof(ChazerController).GetMethod("RecordStep", Flags);
        record.Invoke(chazer, new object[] { Vector3.zero, Vector3.down * 3, false });
        Check(chazer.DrilledCellCount == drilled && !chazer.IsChasing, "An empty-cell step does not advance chase activation");
        int threshold = Get<int>(chazer, "drilledCellsToStart");
        while (chazer.DrilledCellCount < threshold - 1)
            record.Invoke(chazer, new object[] { Vector3.zero, Vector3.down * 3, true });
        Check(!chazer.IsChasing && renderers.All(r => !r.enabled), "Chazer is still hidden one destruction before its configured threshold");
        int objects = chazer.GetComponentsInChildren<Transform>(true).Length;
        record.Invoke(chazer, new object[] { Vector3.zero, Vector3.down * 3, true });
        var authoredStates = Get<bool[]>(chazer, "originalRendererStates");
        Check(chazer.IsChasing && renderers.Where((r, i) => authoredStates[i]).All(r => r.enabled), "Reaching the chase threshold reveals the originally visible renderers");
        Check(renderers.Where((r, i) => !authoredStates[i]).All(r => !r.enabled), "Authored disabled visual parts remain disabled");
        Check(chazer.GetComponentsInChildren<Transform>(true).Length == objects, "Revealing Chazer creates no additional objects");
        chazer.enabled = true;
        Check(chazer.IsChasing && renderers.Any(r => r.enabled), "Re-enabling the controller preserves an already active chase");
        chazer.enabled = false;
    }

    private IEnumerator Start()
    {
        DontDestroyOnLoad(gameObject);
        yield return null;
        yield return null;
        try { Verify(); }
        catch (Exception error) { Check(false, error.ToString()); }
        var reload = SceneManager.LoadSceneAsync("DrillGame");
        while (!reload.isDone) yield return null;
        yield return null;
        yield return null;
        var player = FindFirstObjectByType<PlayerSystem>();
        var chazer = FindFirstObjectByType<ChazerController>();
        Check(player.Phase == RunPhase.WaitingForStart && !chazer.IsChasing && chazer.GetComponentsInChildren<Renderer>(true).All(r => !r.enabled), "Reloading the scene resets the head start and hides Chazer again");
        Check(!FindFirstObjectByType<MetaProgressionMenu>().IsOpen && !FindFirstObjectByType<RockShopView>().IsOpen, "Reloading starts with menus closed again");
        string result = report.AppendLine("RESULT: " + (checks - failures) + "/" + checks + " passed").ToString();
        Directory.CreateDirectory("../../Tests/StartFlow");
        File.WriteAllText("../../Tests/StartFlow/PlayMode-results.txt", result);
        Debug.Log(result);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}
#endif
