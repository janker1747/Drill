using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

// The menu scene stores keys, not texture references, so optional artwork is
// downloaded only when the corresponding window is opened.
public sealed class DeferredWorkstationArt : MonoBehaviour
{
    [Serializable]
    public sealed class Binding
    {
        public Graphic target;
        public string address;
        public string group;
        public bool cutout;
        [NonSerialized] public bool originalEnabled;
    }

    [SerializeField] private Binding[] bindings;
    [SerializeField] private string cutoutAddress;
    private readonly Dictionary<string, AsyncOperationHandle<Texture2D>> handles = new();
    private readonly HashSet<string> loading = new();
    private readonly HashSet<string> ready = new();
    private Material cutoutMaterial;
    private GameObject overlay;
    private TMP_Text statusText;
    private RectTransform pulse;
    private RectTransform cardRect, canvasRect;
    private Button retryButton;
    private Button cancelButton;
    private string pendingGroup;
    private Action pendingAction;
    private PlayerSystem player;
    public bool IsShowing => overlay != null && overlay.activeSelf;
    internal bool ContainsControl(Transform hit) => hit.IsChildOf(cancelButton.transform) ||
        (retryButton.gameObject.activeSelf && hit.IsChildOf(retryButton.transform));
    internal Button DefaultControl => retryButton.gameObject.activeSelf ? retryButton : cancelButton;

    private void Awake()
    {
        player = FindFirstObjectByType<PlayerSystem>();
        if (bindings == null) return;
        foreach (var b in bindings)
            if (b.target != null) { b.originalEnabled = b.target.enabled; b.target.enabled = false; }
    }

    public void RequestShop(Action onReady) => Request("shop", onReady);
    public void RequestWorkshop(Action onReady) => Request("workshop", onReady);

    private void Request(string group, Action onReady)
    {
        if (!isActiveAndEnabled) return;
        if (ready.Contains(group)) { ShowGroup(group); onReady?.Invoke(); return; }
        pendingGroup = group;
        pendingAction = onReady;
        ShowOverlay(false);
        if (loading.Add(group)) StartCoroutine(LoadGroup(group));
    }

    private IEnumerator LoadGroup(string group)
    {
        bool failed = false;
        Texture2D mask = null;
        if (group == "shop" && !string.IsNullOrEmpty(cutoutAddress))
        {
            yield return LoadTexture(cutoutAddress);
            if (TryGetTexture(cutoutAddress, out mask))
            {
                foreach (var b in bindings)
                    if (b.group == group && b.cutout && b.target != null)
                    {
                        if (cutoutMaterial == null) { cutoutMaterial = new Material(b.target.material); cutoutMaterial.SetTexture("_CutoutTex", mask); }
                        b.target.material = cutoutMaterial;
                    }
            }
            else failed = true;
        }

        foreach (var b in bindings)
        {
            if (b.group != group || b.target == null || (b.cutout && mask == null)) continue;
            yield return LoadTexture(b.address);
            if (!TryGetTexture(b.address, out var texture)) { failed = true; continue; }
            if (b.target is RawImage raw) raw.texture = texture;
            else if (b.target is WorkstationArtLayer art) art.SetAtlas(texture);
            else if (b.target is WorkshopRoomSurround surround) surround.SetAtlas(texture);
            b.target.SetAllDirty();
        }
        loading.Remove(group);
        if (!failed) ready.Add(group);
        if (pendingGroup != group) yield break;
        if (failed) { ShowOverlay(true); Debug.LogWarning("Some workstation artwork could not be loaded."); yield break; }
        var action = pendingAction;
        ShowGroup(group);
        Cancel();
        action?.Invoke();
    }

    private void ShowGroup(string group)
    {
        foreach (var b in bindings)
            if (b.group == group && b.target != null) b.target.enabled = b.originalEnabled;
    }

    private void Update()
    {
        if (!IsShowing) return;
        if (player == null || !player.CanUpgrade || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)) { Cancel(); return; }
        if (canvasRect != null && cardRect != null)
        {
            float scale = Mathf.Min(1f, canvasRect.rect.width * .9f / 700f, canvasRect.rect.height * .8f / 300f);
            cardRect.localScale = Vector3.one * Mathf.Max(.01f, scale);
        }
        if (pulse != null && retryButton != null && !retryButton.gameObject.activeSelf)
        {
            float x = Mathf.PingPong(Time.unscaledTime * .38f, .78f);
            pulse.anchorMin = new Vector2(x, 0); pulse.anchorMax = new Vector2(x + .22f, 1);
        }
    }

    private void ShowOverlay(bool failed)
    {
        if (overlay == null) CreateOverlay();
        if (overlay == null) { Debug.LogError("Cannot show workstation loading screen: UI canvas is missing."); return; }
        overlay.SetActive(true); overlay.transform.SetAsLastSibling();
        statusText.text = failed ? DrillLanguage.Choose("НЕ УДАЛОСЬ ЗАГРУЗИТЬ", "COULD NOT LOAD") : DrillLanguage.Choose("ЗАГРУЗКА...", "LOADING...");
        retryButton.gameObject.SetActive(failed);
        // Keep keyboard focus in the loading dialog even with an active workshop underneath.
        var retryNavigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = cancelButton };
        retryButton.navigation = retryNavigation;
        cancelButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = failed ? retryButton : null };
        if (cancelButton != null) ((RectTransform)cancelButton.transform).anchoredPosition = new Vector2(failed ? 135 : 0, -85);
        if (pulse != null) pulse.gameObject.SetActive(!failed);
    }

    private void CreateOverlay()
    {
        var ui = FindFirstObjectByType<UIPlayer>();
        var canvas = ui != null ? ui.GetComponent<Canvas>() : null;
        if (canvas == null) return;
        canvasRect = canvas.transform as RectTransform;
        var reference = canvas.GetComponentInChildren<TMP_Text>(true);
        var font = reference != null ? reference.font : null;
        overlay = new GameObject("Workstation Loading Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        overlay.transform.SetParent(canvas.transform, false);
        var full = (RectTransform)overlay.transform; full.anchorMin = Vector2.zero; full.anchorMax = Vector2.one; full.offsetMin = full.offsetMax = Vector2.zero;
        var shade = overlay.GetComponent<Image>(); shade.color = WorkstationPalette.Scrim; shade.raycastTarget = true;
        var card = MakePanel("Loading panel", overlay.transform, CrusherPixelPanel.PanelStyle.Frame, new Vector2(700, 300));
        cardRect = (RectTransform)card.transform;
        statusText = MakeText("Status", card.transform, font, new Vector2(0, 70), new Vector2(620, 65), 48);
        var track = MakePanel("Activity track", card.transform, CrusherPixelPanel.PanelStyle.Inset, new Vector2(500, 34));
        ((RectTransform)track.transform).anchoredPosition = new Vector2(0, 5);
        var fill = new GameObject("Activity", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fill.transform.SetParent(track.transform, false); fill.GetComponent<Image>().color = WorkstationPalette.Amber; fill.GetComponent<Image>().raycastTarget = false;
        pulse = (RectTransform)fill.transform; pulse.anchorMin = Vector2.zero; pulse.anchorMax = new Vector2(.22f, 1); pulse.offsetMin = new Vector2(6, 6); pulse.offsetMax = new Vector2(-6, -6);
        retryButton = MakeButton("Retry", card.transform, font, new Vector2(-135, -85), DrillLanguage.Choose("ПОВТОРИТЬ", "RETRY"), Retry);
        cancelButton = MakeButton("Cancel", card.transform, font, new Vector2(0, -85), DrillLanguage.Choose("ОТМЕНА", "CANCEL"), Cancel);
        overlay.SetActive(false);
    }

    private static GameObject MakePanel(string name, Transform parent, CrusherPixelPanel.PanelStyle style, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(CrusherPixelPanel));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.sizeDelta = size;
        var panel = go.GetComponent<CrusherPixelPanel>(); panel.Style = style; panel.WorkshopTheme = true; panel.raycastTarget = false;
        return go;
    }

    private static TMP_Text MakeText(string name, Transform parent, TMP_FontAsset font, Vector2 position, Vector2 size, float fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.anchoredPosition = position; rect.sizeDelta = size;
        var text = go.GetComponent<TextMeshProUGUI>(); if (font != null) text.font = font; text.fontSize = fontSize; text.enableAutoSizing = true; text.fontSizeMin = fontSize * .65f; text.fontSizeMax = fontSize; text.alignment = TextAlignmentOptions.Center; text.color = WorkstationPalette.Cream; text.raycastTarget = false;
        return text;
    }

    private static Button MakeButton(string name, Transform parent, TMP_FontAsset font, Vector2 position, string caption, UnityEngine.Events.UnityAction action)
    {
        var go = MakePanel(name, parent, CrusherPixelPanel.PanelStyle.Button, new Vector2(240, 64));
        ((RectTransform)go.transform).anchoredPosition = position;
        var graphic = go.GetComponent<CrusherPixelPanel>(); graphic.raycastTarget = true;
        var button = go.AddComponent<Button>(); button.targetGraphic = graphic; button.onClick.AddListener(action);
        go.AddComponent<WorkshopPanelFeedback>();
        var label = MakeText("Label", go.transform, font, Vector2.zero, new Vector2(210, 55), 30);
        label.text = caption; label.color = WorkstationPalette.Ink;
        return button;
    }

    private void Retry()
    {
        if (string.IsNullOrEmpty(pendingGroup)) return;
        ShowOverlay(false);
        if (loading.Add(pendingGroup)) StartCoroutine(LoadGroup(pendingGroup));
    }

    private void Cancel()
    {
        pendingGroup = null; pendingAction = null;
        if (overlay != null) overlay.SetActive(false);
    }

    private IEnumerator LoadTexture(string address)
    {
        if (string.IsNullOrEmpty(address)) yield break;
        if (!handles.TryGetValue(address, out var handle))
        {
            handle = Addressables.LoadAssetAsync<Texture2D>(address);
            handles.Add(address, handle);
        }
        yield return handle;
        if (handle.Status == AsyncOperationStatus.Failed)
        {
            handles.Remove(address);
            Addressables.Release(handle);
        }
    }

    private bool TryGetTexture(string address, out Texture2D texture)
    {
        texture = null;
        if (!handles.TryGetValue(address, out var handle) || !handle.IsDone || handle.Status != AsyncOperationStatus.Succeeded) return false;
        texture = handle.Result;
        return texture != null;
    }

    private void OnDestroy()
    {
        foreach (var handle in handles.Values) if (handle.IsValid()) Addressables.Release(handle);
        handles.Clear();
        if (cutoutMaterial != null) Destroy(cutoutMaterial);
        if (overlay != null) Destroy(overlay);
    }
}
