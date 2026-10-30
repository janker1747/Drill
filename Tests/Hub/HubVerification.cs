#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class HubVerification : MonoBehaviour
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private readonly StringBuilder report = new();
    private int count, failures;
    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Flags).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Flags).SetValue(target, value);
    private sealed class Memory : IRockEconomyStorage
    { public string Json = ""; public int Saves; public string Load() => Json; public void Save(string value) { Json = value; Saves++; } }
    private void Check(bool condition, string name)
    { count++; if (!condition) failures++; report.AppendLine((condition ? "PASS " : "FAIL ") + name); }
    private static RunRockInventory PaidRun(RockProgression profile, int coins)
    {
        var run = profile.BeginRun();
        for (int i = 0; i < coins; i++) run.Record(1, i % 3, 1);
        run.Freeze(); return run;
    }
    private void Model(RockCatalog catalog)
    {
        var memory = new Memory { Json = "{\"balance\":123,\"artifacts\":[\"tip\"],\"upgrades\":[{\"id\":\"Moves\",\"level\":2}]}" };
        var profile = new RockProgression(catalog, memory);
        Check(!profile.HasLastRun && profile.Balance == 123 && profile.BestDepth == 0, "Legacy saves retain money and start with no invented run history");
        var first = PaidRun(profile, 17); int saves = memory.Saves;
        Check(profile.Settle(first, 248.75f) && memory.Saves == saves + 1 && profile.Balance == 140, "Coins and run statistics commit in the same single save");
        Check(profile.HasLastRun && profile.LastCoins == 17 && profile.LastDepth == 248.75f && profile.BestDepth == 248.75f && profile.LastRunWasRecord, "First deep run populates the last run and its record badge");
        Check(!profile.Settle(first, 999) && profile.BestDepth == 248.75f && profile.Balance == 140, "Duplicate callbacks cannot pay or overwrite history");
        var second = PaidRun(profile, 5); profile.Settle(second, 12);
        Check(profile.LastCoins == 5 && profile.LastDepth == 12 && profile.BestDepth == 248.75f && !profile.LastRunWasRecord, "A shorter run updates last statistics while retaining the best depth");
        var restored = new RockProgression(catalog, memory);
        Check(restored.LastDepth == 12 && restored.LastCoins == 5 && restored.BestDepth == 248.75f && restored.IsArtifactOwned("tip") && restored.UpgradeLevel(PlayerUpgradeStat.Moves) == 2, "History survives reload without losing artifacts or permanent upgrades");
        var third = PaidRun(restored, 0); restored.Settle(third, float.NaN);
        Check(restored.LastDepth == 0 && restored.BestDepth == 248.75f && restored.LastCoins == 0, "Empty runs and invalid depth cannot corrupt the record");
    }
    private void BeforeLaunch()
    {
        var hub = FindFirstObjectByType<HubController>(); var view = FindFirstObjectByType<HubView>();
        var player = FindFirstObjectByType<PlayerSystem>(); var grid = FindFirstObjectByType<RockGridSpawner>();
        var economy = FindFirstObjectByType<RockEconomy>(); var movement = player.GetComponent<PlayerMovement>();
        var shop = FindFirstObjectByType<RockShopView>(); var menu = FindFirstObjectByType<MetaProgressionMenu>();
        Model(economy.Catalog);
        Check(hub.IsDocked && player.CanUpgrade && !hub.IsLaunching, "The real scene starts in the dock, not in an active run");
        Check(Vector3.Distance(player.transform.position, grid.SnapToCell(player.transform.position)) < .0001f, "The player starts exactly at a shared grid cell center");
        for (int i = 0; i <= grid.HubExitCells; i++)
        {
            var position = hub.DockPosition + Vector3.down * grid.CellSize.y * i;
            Check(grid.IsCellOpen(position) && grid.GetRockHealthAt(position) == 0, "Launch cell " + i + " is open without excavating a rock");
        }
        Check(grid.GetRockTypeIdAt(hub.ExitPosition + Vector3.down * grid.CellSize.y) > 0, "The first underground row begins exactly one cell beyond the launch exit");
        Check(grid.TotalRockCount <= grid.RockObjectLimit, "Preloaded underground rocks retain the fixed object budget");
        var shade = Get<RectTransform>(view, "shade"); var cover = shade.GetComponent<Image>();
        Check(cover.color.a == 1 && shade.anchorMin.x == 0 && shade.anchorMax.x == 1 && shade.anchorMax.y >= .6f, "An opaque full-width overlay covers the entire preloaded rock area");
        var slots = Get<HubView.Slot[]>(view, "slots");
        Check(slots.Length == 8 && slots.Take(4).Select(s => s.type.TypeId).SequenceEqual(new[] { 1, 2, 3, 9 }), "The hub exposes all four required families and exactly four optional slots");
        var portrait = Get<Image>(view, "pilotImage").sprite;
        Check(portrait != null && portrait.texture != null && portrait.texture.name == "PilotEngineer-v1" && Get<PilotDefinition>(view, "pilot") != null, "The smooth pilot uses a separate replaceable definition and its real texture");
        Check(Get<Button>(view, "launchButton").GetComponent<Image>().sprite.texture.name == "00" && slots[0].button.GetComponent<Image>().sprite.texture.name == "00", "Buttons and slots reference the real Pixel UI Pack 3 atlas");
        Check(view.GetComponentsInChildren<TMP_Text>(true).All(t => t.font.name == "PixeloidSans-Bold SDF"), "Every hub label uses the requested SDF font");
        int moves = player.CurrentMoves; var positionBefore = player.transform.position;
        Check(!movement.HandleSwipe(Vector2.left * Screen.width) && player.CurrentMoves == moves && positionBefore == player.transform.position && !menu.IsOpen, "Left swipe neither drives the docked vehicle nor opens upgrades");
        slots[0].button.onClick.Invoke();
        Check(shop.IsOpen && shop.Selected.Rock.TypeId == 1 && !movement.HandleSwipe(Vector2.down * Screen.height), "A hub stone slot opens its real research card and blocks launching behind the shop");
        shop.Close();
        Get<Button>(menu, "openButton").onClick.Invoke(); Get<Tween>(menu, "slideTween")?.Complete(true);
        Check(menu.IsOpen && !hub.RequestLaunch(), "The hub upgrade button opens the existing workshop and blocks departure");
        menu.CloseMenu(); Get<Tween>(menu, "slideTween")?.Complete(true);
        Capture("hub-portrait", 540, 960);
        Capture("hub-landscape", 960, 540);
        var original = economy.Progression;
        var preview = new RockProgression(economy.Catalog, new Memory { Json = "{\"balance\":1240,\"hasLastRun\":true,\"lastDepth\":248,\"bestDepth\":248,\"lastCoins\":86,\"lastRunWasRecord\":true,\"rocks\":[{\"id\":7,\"owned\":true,\"enabled\":true},{\"id\":11,\"owned\":true,\"enabled\":true}]}" });
        Set(economy, "<Progression>k__BackingField", preview); view.Refresh(); Capture("hub-populated", 540, 960);
        Check(slots[4].type.TypeId == 7 && slots[5].type.TypeId == 11 && slots[6].type == null && Get<TMP_Text>(view, "wallet").text == "1240", "Hub slots and wallet display the actual selected profile values");
        Set(economy, "<Progression>k__BackingField", original); view.Refresh();
        Check(movement.HandleSwipe(Vector2.down * Screen.height) && hub.IsLaunching && player.Phase == RunPhase.Starting, "A real downward swipe begins the scripted departure");
        Check(player.CurrentMoves == moves && economy.Inventory.TotalRocks == 0 && player.MaximumDepth == 0 && !hub.RequestLaunch() && !movement.TryMove(Vector2Int.right), "Departure is free, gives no loot or depth, and rejects duplicate or manual input");
        Get<Sequence>(hub, "launch").Complete(true);
        Check(player.IsPlaying && !hub.IsLaunching && !player.IsHubLaunching && player.CurrentMoves == moves && player.MaximumDepth == 0, "Departure ends in Playing with every move and a fresh depth origin");
        Check(Vector3.Distance(player.transform.position, hub.ExitPosition) < .0001f && grid.SnapToCell(player.transform.position) == player.transform.position, "The exit lands on the center of its intended grid cell");
        Check(!view.gameObject.activeSelf && FindFirstObjectByType<HubWorld>() == null, "Preparation UI and carrier leave the active run after launch");
        var chase = FindFirstObjectByType<ChazerController>();
        Check(chase.DrilledCellCount == 0 && !chase.IsChasing && chase.GetComponentsInChildren<Renderer>().All(r => !r.enabled), "The free launch does not start the pursuer or advance its ten-rock threshold");
        Check(movement.TryMove(Vector2Int.down), "Normal digging accepts input after the hub has gone");
        for (int i = 0; i < 40; i++) { var step = Get<Sequence>(movement, "moveSequence"); if (step == null) break; step.Complete(true); }
        typeof(PlayerSystem).GetMethod("UpdateDepth", Flags).Invoke(player, null);
        Check(player.CurrentMoves == moves - 1 && grid.SnapToCell(player.transform.position) == player.transform.position, "The first gameplay step spends one move and retains grid alignment");
        player.TakeDamage(999);
        Check(economy.Inventory.Frozen && economy.Progression.HasLastRun && economy.Progression.LastCoins == economy.Inventory.Coins && economy.Progression.LastDepth == player.MaximumDepth, "Actual death saves the earned coins and depth for the next hub");
    }
    private IEnumerator Start()
    {
        DontDestroyOnLoad(gameObject); yield return null; yield return null;
        try { BeforeLaunch(); } catch (Exception error) { Check(false, error.ToString()); }
        var reload = SceneManager.LoadSceneAsync("DrillGame"); while (!reload.isDone) yield return null;
        yield return null; yield return null;
        try
        {
            var hub = FindFirstObjectByType<HubController>(); var economy = FindFirstObjectByType<RockEconomy>(); var view = FindFirstObjectByType<HubView>();
            Check(hub.IsDocked && economy.Progression.HasLastRun && !hub.IsLaunching, "Reload returns to a docked hub with persisted last-run statistics");
            Check(Get<TMP_Text>(view, "lastCoins").text.Contains(economy.Progression.LastCoins.ToString()), "The reloaded hub displays the saved payout without settling it again");
            Capture("hub-after-run", 540, 960);
        }
        catch (Exception error) { Check(false, error.ToString()); }
        var result = report.AppendLine("RESULT: " + (count - failures) + "/" + count + " passed").ToString();
        Directory.CreateDirectory("../../Tests/Hub"); File.WriteAllText("../../Tests/Hub/PlayMode-results.txt", result); Debug.Log(result);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
    private void Capture(string name, int width, int height)
    {
        var camera = Camera.main; var ui = FindFirstObjectByType<UIPlayer>(); var canvas = ui.GetComponent<Canvas>();
        var mode = canvas.renderMode; var oldCamera = canvas.worldCamera; var distance = canvas.planeDistance; var aspect = camera.aspect;
        var previous = camera.targetTexture; var active = RenderTexture.active;
        var texture = new RenderTexture(width, height, 24); texture.Create(); camera.targetTexture = texture; camera.aspect = (float)width / height;
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
        typeof(CanvasScaler).GetMethod("Handle", Flags).Invoke(ui.GetComponent<CanvasScaler>(), null); Canvas.ForceUpdateCanvases();
        FindFirstObjectByType<HubView>()?.Layout(); Canvas.ForceUpdateCanvases();
        var view = FindFirstObjectByType<HubView>();
        Check(view != null && view.GetComponentsInChildren<TMP_Text>().All(t => !t.isTextOverflowing), name + " text fits in its labels");
        FindFirstObjectByType<BackgroundScroll>()?.RefreshBackground();
        RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = texture });
        RenderTexture.active = texture; var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply(); Directory.CreateDirectory("../../Tests/Hub/Previews");
        File.WriteAllBytes("../../Tests/Hub/Previews/" + name + ".png", pixels.EncodeToPNG()); DestroyImmediate(pixels);
        camera.targetTexture = previous; camera.aspect = aspect; canvas.renderMode = mode; canvas.worldCamera = oldCamera; canvas.planeDistance = distance;
        RenderTexture.active = active; texture.Release(); DestroyImmediate(texture);
    }
}
#endif
