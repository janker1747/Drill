using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Exercises the actual reskinned UI with isolated in-memory statistics, without saving test data.</summary>
public static class HubReskinPreview
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Fields).GetValue(owner);
    private sealed class MemoryStorage : IRockEconomyStorage
    {
        public string json; public int writes;
        public string Load() => json;
        public void Save(string value) { writes++; json = value; }
    }
    public static string Verify()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode in the prepared hub.");
        var view = Object.FindFirstObjectByType<HubView>(); var economy = Object.FindFirstObjectByType<RockEconomy>();
        var original = economy.Progression; long balance = original.Balance;
        var property = typeof(RockEconomy).GetProperty("Progression", Fields);
        var data = typeof(RockProgression).GetField("data", Fields);
        string before = JsonUtility.ToJson(data.GetValue(original));
        var report = new StringBuilder(); int checks = 0, failures = 0;
        void Check(bool condition, string text) { checks++; if (!condition) failures++; report.AppendLine((condition ? "PASS " : "FAIL ") + text); }
        var ruler = Get<HubDepthRuler>(view, "depthRuler");
        var recordBadge = Get<GameObject>(view, "recordBadge");
        var depth = Get<TMP_Text>(view, "lastDepth"); var coins = Get<TMP_Text>(view, "lastCoins");
        var capture = typeof(MenuLayoutPreview).GetMethod("Capture", BindingFlags.NonPublic | BindingFlags.Static);
        var sources = new[]
        {
            "{\"startingRocksVersion\":1,\"hasLastRun\":false}",
            "{\"startingRocksVersion\":1,\"hasLastRun\":true,\"lastDepth\":729,\"bestDepth\":729,\"lastCoins\":405,\"lastRunWasRecord\":true}",
            "{\"startingRocksVersion\":1,\"hasLastRun\":true,\"lastDepth\":300,\"bestDepth\":1200,\"lastCoins\":45,\"lastRunWasRecord\":false}",
            "{\"startingRocksVersion\":1,\"hasLastRun\":true,\"lastDepth\":9999999,\"bestDepth\":99999999,\"lastCoins\":999999999}"
        };
        var names = new[] { "first-run", "record", "partial-depth", "large-values" };
        try
        {
            for (int i = 0; i < sources.Length; i++)
            {
                var storage = new MemoryStorage { json = sources[i] };
                var fixture = new RockProgression(economy.Catalog, storage);
                property.SetValue(economy, fixture); view.Refresh(); Canvas.ForceUpdateCanvases();
                float expected = fixture.HasLastRun && fixture.BestDepth > 0 ? fixture.LastDepth / fixture.BestDepth : 0;
                Check(Mathf.Abs(ruler.Ratio - expected) < .0001f, names[i] + " ruler reflects last depth divided by best");
                Check(recordBadge.activeSelf == (fixture.HasLastRun && fixture.LastRunWasRecord), names[i] + " record badge visibility follows data");
                Check(depth.text == (fixture.HasLastRun ? Mathf.FloorToInt(fixture.LastDepth) + " М" : "—") && coins.text == "+" + fixture.LastCoins,
                    names[i] + " metric values show real numeric data without duplicated captions");
                capture.Invoke(null, new object[] { "reskin-" + names[i], 540, 960, null, "hub" });
                Check(!depth.isTextOverflowing && !coins.isTextOverflowing, names[i] + " large values remain inside their readouts");
                Check(storage.writes == 0, names[i] + " preview never saves fixture statistics");
            }
        }
        finally { property.SetValue(economy, original); view.Refresh(); Canvas.ForceUpdateCanvases(); }
        var graphics = view.GetComponentsInChildren<Graphic>().Where(g => g is HubPanelGraphic || g is HubDepthRuler).ToArray();
        Check(graphics.All(g => g.GetComponent<CanvasRenderer>() != null && g.canvasRenderer.GetMesh()?.vertexCount > 0),
            "Every active custom panel and ruler has a renderer and nonempty mesh");
        Check(view.GetComponentsInChildren<TMP_Text>(true).All(t => t.font.name == "PixeloidSans-Bold SDF"), "All hub labels use PixeloidSans-Bold SDF");
        var shopButton = Get<RectTransform>(view, "shopRect").GetComponent<Button>();
        var panel = shopButton.GetComponent<HubPanelGraphic>();
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        Canvas.ForceUpdateCanvases(); var normal = panel.canvasRenderer.GetMesh().vertices;
        ExecuteEvents.Execute(shopButton.gameObject, pointer, ExecuteEvents.pointerDownHandler); Canvas.ForceUpdateCanvases();
        var pressed = panel.canvasRenderer.GetMesh().vertices;
        Check(!normal.SequenceEqual(pressed), "Pressing a secondary button visibly depresses its face");
        ExecuteEvents.Execute(shopButton.gameObject, pointer, ExecuteEvents.pointerUpHandler); Canvas.ForceUpdateCanvases();
        Check(normal.SequenceEqual(panel.canvasRenderer.GetMesh().vertices), "Releasing the button restores its geometry");
        shopButton.interactable = false;
        ExecuteEvents.Execute(shopButton.gameObject, pointer, ExecuteEvents.pointerDownHandler); Canvas.ForceUpdateCanvases();
        Check(normal.SequenceEqual(panel.canvasRenderer.GetMesh().vertices), "Disabled controls do not depress or activate");
        ExecuteEvents.Execute(shopButton.gameObject, pointer, ExecuteEvents.pointerUpHandler); shopButton.interactable = true;
        var shop = Object.FindFirstObjectByType<RockShopView>(); shopButton.onClick.Invoke();
        Check(shop.IsOpen, "The actual reskinned Shop button opens the existing shop"); shop.Close();
        var workshop = Object.FindFirstObjectByType<MetaProgressionMenu>();
        Get<RectTransform>(view, "upgradeRect").GetComponent<Button>().onClick.Invoke();
        Get<Tween>(workshop, "slideTween")?.Complete(true);
        Check(workshop.IsOpen && workshop.BlocksMovement, "The actual reskinned Upgrades button opens the workshop with its input guard");
        workshop.CloseMenu(); Get<Tween>(workshop, "slideTween")?.Complete(true);
        Check(Get<HubView.Slot[]>(view, "slots").All(s => s.button.targetGraphic is HubPanelGraphic && s.icon.preserveAspect),
            "All eight rock selectors retain their buttons and undistorted icons");
        Check(original.Balance == balance && before == JsonUtility.ToJson(data.GetValue(original)), "The real profile and wallet remain byte-for-byte unchanged");
        string result = report.AppendLine("RESULT: " + (checks - failures) + "/" + checks + " passed").ToString();
        Directory.CreateDirectory("Tests/HubReskin"); File.WriteAllText("Tests/HubReskin/Interaction-results.txt", result); return result;
    }
}
