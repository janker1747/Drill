using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class HubView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Serializable] public sealed class Slot
    {
        public RectTransform rect;
        public Button button;
        public Image icon;
        public TMP_Text empty;
        [NonSerialized] public RockTypeDefinition type;
        [NonSerialized] public HubScanSlotState lockState;
    }
    [SerializeField] private PlayerSystem player;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private RockEconomy economy;
    [SerializeField] private HubController hub;
    [SerializeField] private RockShopView shop;
    [SerializeField] private HubRockSelector scanSelection;
    [SerializeField] private PilotDefinition pilot;
    [SerializeField] private PilotDefinition[] pilots;
    [SerializeField] private Image pilotImage;
    [SerializeField] private RectTransform pilotRect, badge, shade, design;
    [SerializeField] private Image monitorFrame;
    [SerializeField] private RectTransform header, walletRect, shopRect, upgradeRect, rocksTitle, baseTitle, optionalTitle, statsRect, startRect, instruction;
    [SerializeField] private TMP_Text wallet, optionalCount, lastDepth, lastCoins, bestDepth, record, statsTitle;
    [SerializeField] private Button launchButton;
    [SerializeField] private Slot[] slots;
    [SerializeField] private GameObject[] runHud;
    [SerializeField] private bool telemetryLayout;
    [SerializeField] private HubDepthRuler depthRuler;
    [SerializeField] private GameObject recordBadge;
    private CanvasGroup group;
    private Tween fade;
    private bool handled;
    private Vector2 lastSize;
    private Rect lastSafe;
    private HubSceneLayout sceneLayout;
    private HubPilotSelector pilotSelector;
    private FieldJournalView journal;
    private RockTurrets turrets;
    private RectTransform turretForecast;
    private TMP_Text turretForecastHeading, turretForecastName;
    private Image turretForecastIcon;
    private TMP_Text seamName;
    private Image seamSample;
    public bool PilotSelectionOpen => pilotSelector != null && pilotSelector.IsOpen;
    internal bool DockWindowOpen => PilotSelectionOpen || (journal!=null&&journal.IsOpen);
    public RectTransform TutorialLaunchTarget => launchButton != null ? launchButton.transform as RectTransform : null;
    internal RectTransform TutorialScanTarget=>slots.Length>4?(RectTransform)slots[4].button.transform:null;
    private static readonly int[] BaseIds = { 1, 2, 3, 9 };
    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        pilotImage.sprite = pilot != null ? pilot.Portrait : null;
        if (pilots != null && pilots.Length > 0)
        {
            pilotSelector = gameObject.AddComponent<HubPilotSelector>();
            pilotSelector.Initialize(this, pilotImage, badge, pilots, player, economy, hub);
        }
        StyleConsole();
        if (header != null)
        {
            seamName = header.GetComponentInChildren<TMP_Text>(true);
            if (seamName != null)
            {
                seamSample = new GameObject("Core sample", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                seamSample.rectTransform.SetParent(header, false);
                seamSample.preserveAspect = true;
                seamSample.raycastTarget = false;
                MenuViewport.Pin(seamSample.rectTransform, new Vector2(0, .5f), Vector2.one * .5f,
                    new Vector2(17, 0), new Vector2(22, 22));
                seamName.margin = new Vector4(23, 0, 0, 0);
                seamName.enableAutoSizing = true;
                seamName.fontSizeMin = 10;
                seamName.fontSizeMax = 18;
            }
        }
        if (depthRuler != null) depthRuler.ConfigureLegend(bestDepth);
        launchButton.onClick.AddListener(Launch);
        journal=gameObject.AddComponent<FieldJournalView>();
        journal.Initialize(economy,hub,wallet.font);
        turrets=FindFirstObjectByType<RockTurrets>();
        if(turrets!=null)BuildTurretForecast();
        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            slots[i].lockState=slots[i].rect.GetComponentInChildren<HubScanSlotState>(true);
            slots[i].button.onClick.AddListener(() => OpenSlot(index));
        }
    }
    private void BuildTurretForecast()
    {
        const float width=226;
        var journalButton=journal.DockButton;
        turretForecast=ChildRect(journalButton,"Next run turret",
            new Vector2(journalButton.rect.xMin+width*.5f,-56),new Vector2(width,54));
        var face=turretForecast.gameObject.AddComponent<HubPanelGraphic>();
        face.WorkstationTheme=true;
        face.Style=HubPanelGraphic.PanelStyle.Inset;
        face.raycastTarget=false;
        turretForecastIcon=ChildRect(turretForecast,"Turret",new Vector2(-85,0),new Vector2(42,40)).gameObject.AddComponent<Image>();
        turretForecastIcon.preserveAspect=true;
        turretForecastIcon.raycastTarget=false;
        turretForecastHeading=ForecastLabel("Depth",new Vector2(23,11),12,10);
        turretForecastName=ForecastLabel("Turret name",new Vector2(23,-10),16,12);

        TMP_Text ForecastLabel(string name,Vector2 position,float size,float minimum)
        {
            var label=ChildRect(turretForecast,name,position,new Vector2(163,20)).gameObject.AddComponent<TextMeshProUGUI>();
            label.font=wallet.font;
            label.fontSize=size;
            label.enableAutoSizing=true;
            label.fontSizeMin=minimum;
            label.fontSizeMax=size;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            label.alignment=TextAlignmentOptions.Left;
            label.color=WorkstationPalette.Cream;
            label.raycastTarget=false;
            return label;
        }
    }

    private void RefreshTurretForecast()
    {
        if(turretForecast==null)return;
        var profile=economy?.Progression;
        if(profile==null||turrets==null||!turrets.TryForecast(profile,out var kind,out int depth,out var art))
        {
            turretForecast.gameObject.SetActive(false);
            return;
        }
        bool newTurret=!profile.HasEncounteredTurret(kind);
        turretForecastHeading.text = newTurret
            ? DrillLanguage.Choose($"НОВАЯ · С {depth} М",$"NEW · FROM {depth} M")
            : DrillLanguage.Choose($"ТУРЕЛЬ · С {depth} М",$"TURRET · FROM {depth} M");
        turretForecastHeading.color=newTurret?WorkstationPalette.Amber:WorkstationPalette.Olive;
        turretForecastName.text=RockTurrets.DisplayName(kind);
        turretForecastIcon.sprite=art;
        turretForecast.gameObject.SetActive(true);
    }

    private static RectTransform ChildRect(Transform parent,string name,Vector2 position,Vector2 size)
    {
        var rect=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        rect.SetParent(parent,false);
        MenuViewport.Pin(rect,Vector2.one*.5f,Vector2.one*.5f,position,size);
        return rect;
    }

    private void StyleConsole()
    {
        if (shade == null) return;
        WorkstationPalette.ApplyHubPanels(transform);
        WorkstationPalette.ApplyText(design);
        wallet.color = WorkstationPalette.Amber;
        lastCoins.color = WorkstationPalette.Amber;
        record.color = WorkstationPalette.Amber;
        var launchLabel = launchButton.GetComponentInChildren<TMP_Text>();
        if (launchLabel != null) launchLabel.color = WorkstationPalette.Ink;
        foreach (var layer in shade.GetComponentsInChildren<Image>(true))
            if (layer.name.StartsWith("Monitor bezel", StringComparison.Ordinal))
                layer.enabled = false;
        var face = new GameObject("Preparation console frame", typeof(RectTransform), typeof(HubPanelGraphic));
        var rect = (RectTransform)face.transform;
        rect.SetParent(shade, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var frame = face.GetComponent<HubPanelGraphic>();
        frame.Style = HubPanelGraphic.PanelStyle.Frame;
        frame.WorkstationTheme = true;
        frame.raycastTarget = false;
        var backing = transform.Find("Grid occlusion backing");
        if (backing != null && backing.TryGetComponent<Image>(out var backingImage))
            backingImage.color = WorkstationPalette.Ink;
    }
    private void OnEnable()
    {
        Canvas.willRenderCanvases+=Layout;
        DrillLanguage.Changed+=Refresh;
        if (economy?.Progression != null) economy.Progression.Changed += Refresh;
        if (player != null) player.RunPhaseChanged += OnPhase;
        foreach (var item in runHud) if (item != null) item.SetActive(false);
        Refresh();
    }
    private void OnDisable()
    {
        Canvas.willRenderCanvases-=Layout;
        DrillLanguage.Changed-=Refresh;
        if (economy?.Progression != null) economy.Progression.Changed -= Refresh;
        if (player != null) player.RunPhaseChanged -= OnPhase;
        fade?.Kill();
    }
    private void Start() { economy?.Progression?.NoteJournalReturn(); Refresh(); Layout(); }
    private void OnPhase(RunPhase phase)
    {
        if (phase == RunPhase.Playing || phase == RunPhase.Finished) EndDeparture();
    }
    private void LateUpdate() => Layout();
    private void Launch() => hub.RequestLaunch();
    private void OpenSlot(int index)
    {
        if (!player.CanUpgrade||hub.IsLaunching||index<4||scanSelection==null) return;
        scanSelection.Open(index-4);
    }
    public void Refresh()
    {
        var profile = economy?.Progression;
        if (profile == null) return;
        journal?.RefreshDock();
        RefreshTurretForecast();
        if (seamName != null && economy.Inventory != null)
        {
            var formation = MineForecast.ForRun(economy.Inventory.RunNumber);
            var type = economy.Catalog.Find(MineForecast.RockId(formation));
            seamName.text = MineForecast.Title(formation);
            seamSample.sprite = type?.RockSprites != null && type.RockSprites.Length > 0 ? type.RockSprites[0] : null;
            seamSample.enabled = seamSample.sprite != null;
        }
        if (pilotSelector != null) pilotSelector.RefreshSelected();
        wallet.text = profile.Balance.ToString();
        if (optionalCount != null) optionalCount.text = "ДОПОЛНИТЕЛЬНЫЕ " + profile.EnabledOptionalCount + "/"+profile.UnlockedScanSlots;
        for (int i = 0; i < 4; i++) SetSlot(i, economy.Catalog.Find(BaseIds[i]));
        for(int i=0;i<4;i++)SetSlot(i+4,economy.Catalog.Find(profile.GetScanSlot(i)));
        statsTitle.text = profile.HasLastRun ? "ПОСЛЕДНИЙ ЗАБЕГ" : "ПЕРВЫЙ СПУСК ВПЕРЕДИ";
        lastDepth.text = (telemetryLayout ? "" : "ГЛУБИНА\n") + (profile.HasLastRun ? Mathf.FloorToInt(profile.LastDepth) + " М" : "—");
        lastCoins.text = (telemetryLayout ? "+" : "ЗАРАБОТАНО\n+") + profile.LastCoins;
        int best = Mathf.FloorToInt(profile.BestDepth);
        bestDepth.text = DrillLanguage.Choose($"РЕКОРД {best} М", $"BEST {best} M");
        record.text = profile.LastRunWasRecord ? "НОВЫЙ РЕКОРД" : "";
        if (recordBadge != null) recordBadge.SetActive(profile.HasLastRun && profile.LastRunWasRecord);
        if (depthRuler != null) depthRuler.ShowProgress(profile);
        launchButton.interactable = player.CanUpgrade && !hub.IsLaunching;
    }
    private void SetSlot(int index, RockTypeDefinition type)
    {
        var slot = slots[index]; slot.type = type;
        slot.icon.sprite = type != null && type.RockSprites.Length > 0 ? type.RockSprites[0] : null;
        slot.icon.enabled = slot.icon.sprite != null;
        bool locked=index>=4&&index-4>=economy.Progression.UnlockedScanSlots;
        slot.empty.gameObject.SetActive(type == null&&!locked);
        slot.button.interactable=index>=4&&player.CanUpgrade&&!hub.IsLaunching;
        if(slot.lockState!=null)slot.lockState.Show(locked,index-4==economy.Progression.UnlockedScanSlots,index<4?0:economy.Progression.ScanSlotPrice(index-4));
        slot.rect.GetComponent<HubPanelGraphic>()?.SetPopulated(type != null);
    }
    public void BeginDeparture()
    {
        group.blocksRaycasts = false; group.interactable = false;
        fade = group.DOFade(0, .25f);
    }
    public void EndDeparture()
    {
        foreach (var item in runHud) if (item != null) item.SetActive(true);
        gameObject.SetActive(false);
    }
    public void OnBeginDrag(PointerEventData data) { handled = false; data.eligibleForClick = false; Swipe(data); }
    public void OnDrag(PointerEventData data) => Swipe(data);
    public void OnEndDrag(PointerEventData data) { Swipe(data); handled = false; }
    private void Swipe(PointerEventData data)
    {
        if (!handled && group.interactable && player.CanUpgrade && !DockWindowOpen)
            handled = movement.HandleSwipe(data.position - data.pressPosition);
    }
    public void Layout()
    {
        var root = (RectTransform)transform;
        LayoutWithin(MenuViewport.SafeRect(root));
    }

    /// <summary>Also used by the editor preview for screens with asymmetric safe-area insets.</summary>
    public void LayoutWithin(Rect safe)
    {
        var root = (RectTransform)transform;
        var size = root.rect.size;
        if (design == null || size == lastSize && safe == lastSafe) return;
        lastSize = size; lastSafe = safe;
        if (sceneLayout == null) sceneLayout = GetComponent<HubSceneLayout>();
        if (sceneLayout != null && sceneLayout.IsConfigured)
        {
            sceneLayout.Apply(safe);
            return;
        }
        bool wide = safe.width > safe.height * 1.15f;
        var canvas = GetComponentInParent<Canvas>();
        float shortPixels = Mathf.Min(size.x, size.y) * (canvas != null ? canvas.scaleFactor : 1);
        float cover = wide && shortPixels < 480 ? .72f : .62f;
        shade.anchorMin = Vector2.zero; shade.anchorMax = new Vector2(1, cover);
        shade.pivot = new Vector2(.5f, .5f); shade.localScale = Vector3.one;
        shade.offsetMin = shade.offsetMax = Vector2.zero;
        float divider = root.rect.yMin + size.y * cover;
        Rect menuArea = Rect.MinMaxRect(safe.xMin, safe.yMin, safe.xMax, Mathf.Min(safe.yMax, divider));
        if (monitorFrame != null)
        {
            // Keep the sliced bezel inside the safe area; the opaque backing still covers the entire grid.
            var frame = monitorFrame.rectTransform;
            frame.anchorMin = Vector2.zero; frame.anchorMax = Vector2.one;
            frame.pivot = new Vector2(.5f, .5f); frame.localScale = Vector3.one;
            frame.offsetMin = new Vector2(menuArea.xMin - root.rect.xMin + 4, menuArea.yMin - root.rect.yMin + 4);
            frame.offsetMax = new Vector2(menuArea.xMax - root.rect.xMax - 4, menuArea.yMax - divider - 4);
        }
        MenuViewport.Fit(design, MenuViewport.Inset(menuArea, monitorFrame != null ? 56 : 16),
            wide ? new Vector2(800, 320) : new Vector2(480, 528));

        Place(header, wide ? -82 : -62, wide ? 133 : 225, wide ? 588 : 328, 32);
        Place(walletRect, wide ? 324 : 170, wide ? 133 : 225, 112, 32);
        Place(shopRect, wide ? 126 : -117, wide ? 82 : 177, wide ? 162 : 218, 42);
        Place(upgradeRect, wide ? 302 : 117, wide ? 82 : 177, wide ? 162 : 218, 42);
        Place(rocksTitle, wide ? -184 : 0, wide ? 82 : 140, wide ? 380 : 452, 24);
        Place(baseTitle, wide ? -184 : 0, wide ? 53 : 114, wide ? 380 : 452, 20);
        Place(optionalTitle, wide ? -184 : 0, wide ? -45 : 8, wide ? 380 : 452, 20);
        var gridParent = slots[0].rect.parent as RectTransform;
        var rockGrid = gridParent != null ? gridParent.GetComponent<GridLayoutGroup>() : null;
        bool grouped = rockGrid != null;
        for (int i = 0; i < slots.Length; i++) grouped &= slots[i].rect.parent == gridParent;
        if (grouped)
        {
            // A scene-authored GridLayoutGroup owns its children, so position the group as a unit.
            float side = wide ? 68 : 76;
            var fitter = gridParent.GetComponent<ContentSizeFitter>();
            if (fitter != null) fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            rockGrid.padding = new RectOffset(); rockGrid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            rockGrid.startAxis = GridLayoutGroup.Axis.Horizontal; rockGrid.childAlignment = TextAnchor.MiddleCenter;
            rockGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; rockGrid.constraintCount = 4;
            rockGrid.cellSize = Vector2.one * side; rockGrid.spacing = wide ? new Vector2(32, 34) : new Vector2(40, 28);
            Place(gridParent, wide ? -188 : 0, wide ? -48 : 10, wide ? 368 : 424, wide ? 170 : 180);
        }
        for (int i = 0; i < 8; i++)
        {
            float side = wide ? 68 : 76;
            if (!grouped) Place(slots[i].rect, (wide ? -338 : -174) + (i % 4) * (wide ? 100 : 116),
                i < 4 ? (wide ? 3 : 62) : (wide ? -99 : -42), side, side);
            Place(slots[i].icon.rectTransform, 0, 0, side - 14, side - 14);
        }
        Place(statsRect, wide ? 214 : 0, wide ? -25 : -134, wide ? 344 : 452, 96);
        Place(startRect, wide ? 214 : 0, wide ? -109 : -216, wide ? 344 : 452, 44);
        Place(instruction, wide ? 214 : 0, wide ? -146 : -252, wide ? 344 : 452, 16);

        // Both the portrait and its badge are kept inside the upper safe area.
        float top = safe.yMax - 8;
        float badgeHeight = Mathf.Max(18 / Mathf.Max(.01f, canvas != null ? canvas.scaleFactor : 1), safe.height * .028f);
        float portraitHeight = Mathf.Max(1, top - badgeHeight - 8 - (divider + 4));
        float aspect = pilotImage.sprite != null ? pilotImage.sprite.rect.width / pilotImage.sprite.rect.height : .42f;
        float portraitWidth = Mathf.Min(safe.width * .30f, portraitHeight * aspect);
        portraitHeight = Mathf.Min(portraitHeight, portraitWidth / Mathf.Max(.01f, aspect));
        Vector2 topRight = new Vector2(safe.xMax - root.rect.xMax - 8, top - root.rect.yMax);
        MenuViewport.Pin(badge, Vector2.one, Vector2.one, topRight, new Vector2(Mathf.Min(safe.width - 16, Mathf.Max(portraitWidth, safe.width * .22f)), badgeHeight));
        var caption = badge.GetComponentInChildren<TMP_Text>();
        caption.fontSize = caption.fontSizeMax = badgeHeight * .6f;
        caption.fontSizeMin = badgeHeight * .4f;
        MenuViewport.Pin(pilotRect, Vector2.one, Vector2.one, topRight - Vector2.up * (badgeHeight + 6), new Vector2(portraitWidth, portraitHeight));
    }
    private static void Place(RectTransform rect, float x, float y, float w, float h)
        => MenuViewport.Pin(rect, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(x, y), new Vector2(w, h));
}
