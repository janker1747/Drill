using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>Pre-run workshop for permanent player upgrades; preserves legacy scene bindings.</summary>
public sealed class MetaProgressionMenu : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private PlayerSystem playerSystem;
    [SerializeField] private PlayerMovement playerMovement;
    [Header("Workshop")]
    [SerializeField] private RockEconomy economy;
    [SerializeField] private MetaUpgradeRow[] upgradeRows;
    [SerializeField] private TMP_Text walletLabel,statusLabel;
    [SerializeField] private Button openButton,closeButton;
    [SerializeField] private MetaUpgradeWindowLayout windowLayout;
    [SerializeField] private WorkshopUpgradePresentation presentation;
    [SerializeField] private HubRockSelector scanSelection;
    private RockShopView rockShop;
    [Header("Panel Animation")]
    [SerializeField, Min(0f)] private float slideDuration = 0.25f;
    [SerializeField, Min(0f)] private float offscreenPadding = 24f;
    [Header("Buttons")]
    [SerializeField] private Button movesButton;
    [SerializeField] private Button damageButton;
    [SerializeField] private Button healthButton;
    [SerializeField] private Button speedButton;
    [Header("Value Labels")]
    [SerializeField] private TMP_Text movesValue;
    [SerializeField] private TMP_Text damageValue;
    [SerializeField] private TMP_Text healthValue;
    [SerializeField] private TMP_Text speedValue;
    [Header("Upgrade Amounts")]
    [SerializeField, Min(1)] private int movesPerUpgrade = 1;
    [SerializeField, Min(1)] private int damagePerUpgrade = 1;
    [SerializeField, Min(1)] private int healthPerUpgrade = 1;
    [SerializeField, Min(0.1f)] private float speedPerUpgrade = 1f;

    public bool IsOpen { get; private set; }
    public RectTransform TutorialOpenTarget => openButton != null ? openButton.transform as RectTransform : null;
    public RectTransform TutorialCloseTarget => closeButton != null ? closeButton.transform as RectTransform : null;
    internal WorkshopUpgradePresentation TutorialPresentation=>presentation;
    internal Button TutorialPurchaseButton
    {
        get
        {
            if (presentation != null) return presentation.PurchaseButton;
            if (upgradeRows != null)
                foreach (var row in upgradeRows)
                    if (row != null && row.Stat == PlayerUpgradeStat.Moves) return row.PurchaseButton;
            return movesButton;
        }
    }
    internal int PurchaseRevision { get; private set; }
    public bool IsTransitioning { get; private set; }
    public bool BlocksMovement => isActiveAndEnabled && (IsOpen || IsTransitioning);

    private RectTransform menuRect;
    private CanvasGroup canvasGroup;
    private Vector2 shownPosition;
    private Vector2 hiddenPosition;
    private Tween slideTween;
    private bool swipeHandled;
    private bool launchAfterClose;
    private bool recommendedPurchaseInstalled;

    internal bool CanBeginNextDescent => recommendedPurchaseInstalled;

    private bool CanUseMenu => isActiveAndEnabled && IsOpen && !IsTransitioning &&
        playerSystem != null && playerSystem.CanUpgrade;

    private void Awake()
    {
        if (playerSystem == null) playerSystem = FindFirstObjectByType<PlayerSystem>();
        if (playerMovement == null && playerSystem != null)
            playerMovement = playerSystem.GetComponent<PlayerMovement>();
        if(economy==null)economy=FindFirstObjectByType<RockEconomy>();
        if(walletLabel!=null)
        {
            var walletPanel=walletLabel.transform.parent;
            DepthTokenIcon.Apply(walletPanel.Find("Header/Wallet Coin")??walletPanel.Find("Wallet Coin"));
            walletLabel.fontSizeMin=9;
            walletLabel.fontSizeMax=Mathf.Max(9,walletLabel.fontSize);
            walletLabel.enableAutoSizing=true;
        }
        var superMenu=GetComponent<SuperUpgradeMenu>();if(superMenu!=null)superMenu.Initialize(this,playerSystem,economy);
        rockShop=FindFirstObjectByType<RockShopView>();
        if(presentation!=null)presentation.Initialize(this);
        if(upgradeRows!=null)foreach(var row in upgradeRows)if(row!=null)row.Bind(this);
        menuRect = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        shownPosition = menuRect.anchoredPosition;
        RecalculateHiddenPosition();
        HideImmediately();
    }

    private void OnEnable()
    {
        if(openButton!=null)openButton.onClick.AddListener(OpenMenu);
        if(closeButton!=null)closeButton.onClick.AddListener(CloseMenu);
        if (movesButton != null) movesButton.onClick.AddListener(UpgradeMoves);
        if (damageButton != null) damageButton.onClick.AddListener(UpgradeDamage);
        if (healthButton != null) healthButton.onClick.AddListener(UpgradeHealth);
        if (speedButton != null) speedButton.onClick.AddListener(UpgradeSpeed);
        if (playerSystem != null)
        {
            playerSystem.MovesChanged += OnResourceChanged;
            playerSystem.HealthChanged += OnResourceChanged;
            playerSystem.MovementSpeedChanged += OnSpeedChanged;
            playerSystem.Died += Refresh;
            playerSystem.RunPhaseChanged += OnRunPhaseChanged;
            playerSystem.UpgradesChanged+=Refresh;
        }
        if(economy?.Progression!=null)economy.Progression.Changed+=Refresh;
        Refresh();
    }

    private void Start()
    {
        Canvas.ForceUpdateCanvases();
        RecalculateHiddenPosition();
        if (!IsOpen) HideImmediately();
        Refresh();
    }

    private void OnDisable()
    {
        if(openButton!=null)openButton.onClick.RemoveListener(OpenMenu);
        if(closeButton!=null)closeButton.onClick.RemoveListener(CloseMenu);
        if (movesButton != null) movesButton.onClick.RemoveListener(UpgradeMoves);
        if (damageButton != null) damageButton.onClick.RemoveListener(UpgradeDamage);
        if (healthButton != null) healthButton.onClick.RemoveListener(UpgradeHealth);
        if (speedButton != null) speedButton.onClick.RemoveListener(UpgradeSpeed);
        if (playerSystem != null)
        {
            playerSystem.MovesChanged -= OnResourceChanged;
            playerSystem.HealthChanged -= OnResourceChanged;
            playerSystem.MovementSpeedChanged -= OnSpeedChanged;
            playerSystem.Died -= Refresh;
            playerSystem.RunPhaseChanged -= OnRunPhaseChanged;
            playerSystem.UpgradesChanged-=Refresh;
        }
        if(economy?.Progression!=null)economy.Progression.Changed-=Refresh;
        HideImmediately();
    }

    public void OpenMenu()
    {
        if (!isActiveAndEnabled || playerSystem == null || !playerSystem.CanUpgrade || IsOpen) return;
        var loader=FindFirstObjectByType<DeferredWorkstationArt>();
        if(loader!=null){loader.RequestWorkshop(OpenLoaded);return;}
        OpenLoaded();
    }
    private void OpenLoaded()
    {
        if (!isActiveAndEnabled || playerSystem == null || !playerSystem.CanUpgrade || IsOpen) return;
        if(rockShop!=null)rockShop.Close();
        if(scanSelection!=null)scanSelection.Close();
        if(economy?.Progression is { TutorialAfterFirstRun: true, DepthTokenBalance: > 0 } profile&&
            profile.UpgradeLevel(PlayerUpgradeStat.Damage)==0)
            presentation?.RecommendDamage();
        transform.SetAsLastSibling();if(windowLayout!=null)windowLayout.Refresh();
        if(statusLabel!=null)statusLabel.text="Улучшения сохраняются между забегами.";
        AnimatePanel(true);
    }
    private void Update()
    {
        if(!IsOpen||Keyboard.current==null||!Keyboard.current.escapeKey.wasPressedThisFrame)return;
        var superMenu=GetComponent<SuperUpgradeMenu>();
        if(superMenu!=null&&superMenu.IsOpen)superMenu.Close();
        else if(FirstRunTutorial.AllowsShortcut(TutorialCloseTarget))CloseMenu();
    }
    public void Purchase(PlayerUpgradeStat stat)
    {
        if(!CanUseMenu)return;
        float before = playerSystem.UpgradeValue(stat);
        bool bought=playerSystem.TryPurchaseUpgrade(stat);
        if(bought)
        {
            PurchaseRevision++;
            if(FirstRunTutorial.IsGuidingDock)
            {
                FirstRunTutorial.ShowInstalledUpgrade(stat, before, playerSystem.UpgradeValue(stat));
                economy?.Progression?.MarkTutorialWorkshopFinished();
            }
            recommendedPurchaseInstalled=economy?.Progression?.TutorialAfterFirstRun==true&&presentation!=null&&
                !FirstRunTutorial.IsGuidingDock;
        }
        if(bought&&presentation!=null)presentation.Installed(stat);
        if(statusLabel!=null)statusLabel.text=bought
            ?DrillLanguage.Choose("Улучшение установлено навсегда.","Permanent upgrade installed.")
            :DrillLanguage.Choose("Нужен жетон или достигнут предел.","Token required or upgrade maxed.");
        Refresh();
    }

    internal void BeginNextDescent()
    {
        if(!CanUseMenu||!CanBeginNextDescent)return;
        launchAfterClose=true;
        CloseMenu();
    }

    /// <summary>Closes the panel safely; can be assigned to a Unity UI OnClick event.</summary>
    public void CloseMenu()
    {
        if (!IsOpen) return;
        if (!launchAfterClose) recommendedPurchaseInstalled = false;
        AnimatePanel(false);
    }

    private void AnimatePanel(bool open)
    {
        slideTween?.Kill();
        IsOpen = open;
        IsTransitioning = true;
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = open;
        Refresh();
        Vector2 target = open ? shownPosition : hiddenPosition;
        if (slideDuration <= 0f)
        {
            menuRect.anchoredPosition = target;
            FinishAnimation();
            return;
        }
        slideTween = menuRect.DOAnchorPos(target, slideDuration).SetEase(Ease.OutCubic)
            .SetUpdate(true).OnComplete(FinishAnimation);
    }

    private void FinishAnimation()
    {
        slideTween = null;
        IsTransitioning = false;
        canvasGroup.alpha = IsOpen ? 1f : 0f;
        canvasGroup.interactable = CanUseMenu;
        canvasGroup.blocksRaycasts = IsOpen;
        Refresh();
        if(!IsOpen&&launchAfterClose)
        {
            launchAfterClose=false;
            recommendedPurchaseInstalled=false;
            playerSystem?.GetComponent<HubController>()?.RequestLaunch();
        }
    }

    private void HideImmediately()
    {
        slideTween?.Kill();
        slideTween = null;
        launchAfterClose = false;
        IsOpen = false;
        IsTransitioning = false;
        if (menuRect != null) menuRect.anchoredPosition = hiddenPosition;
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
        Refresh();
    }

    private void RecalculateHiddenPosition()
    {
        if (menuRect == null) return;
        var parent = menuRect.parent as RectTransform;
        if (parent == null) return;
        // Include oversized child graphics so the entire panel clears the screen.
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, menuRect);
        hiddenPosition = menuRect.anchoredPosition + Vector2.right *
            (parent.rect.xMax + offscreenPadding - bounds.min.x);
    }

    private void OnRectTransformDimensionsChange()
    {
        if (menuRect == null || canvasGroup == null) return;
        RecalculateHiddenPosition();
        slideTween?.Kill();
        menuRect.anchoredPosition = IsOpen ? shownPosition : hiddenPosition;
        FinishAnimation();
    }

    private void OnRunPhaseChanged(RunPhase phase)
    {
        if (phase != RunPhase.WaitingForStart) CloseMenu();
        Refresh();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        eventData.eligibleForClick = false;
        swipeHandled = false;
        TryHandleSwipe(eventData);
    }

    public void OnDrag(PointerEventData eventData) => TryHandleSwipe(eventData);

    public void OnEndDrag(PointerEventData eventData)
    {
        TryHandleSwipe(eventData);
        swipeHandled = false;
    }

    private void TryHandleSwipe(PointerEventData eventData)
    {
        if (!swipeHandled && playerMovement != null && BlocksMovement)
            swipeHandled = playerMovement.HandleSwipe(eventData.position - eventData.pressPosition);
    }

    public void UpgradeMoves()
    {
        if (CanUseMenu) playerSystem.TryUpgradeMaxMoves(movesPerUpgrade);
        Refresh();
    }

    public void UpgradeDamage()
    {
        if (CanUseMenu) playerSystem.TryUpgradeDrillDamage(damagePerUpgrade);
        Refresh();
    }

    public void UpgradeHealth()
    {
        if (CanUseMenu) playerSystem.TryUpgradeMaxHealth(healthPerUpgrade);
        Refresh();
    }

    public void UpgradeSpeed()
    {
        if (CanUseMenu) playerSystem.TryUpgradeMovementSpeed(speedPerUpgrade);
        Refresh();
    }

    private void OnResourceChanged(int current, int maximum) => Refresh();
    private void OnSpeedChanged(float speed) => Refresh();

    private void Refresh()
    {
        bool available = CanUseMenu;
        if(openButton!=null)openButton.gameObject.SetActive(playerSystem!=null&&playerSystem.CanUpgrade);
        if(IsOpen&&walletLabel!=null&&economy?.Progression!=null)
            walletLabel.text=DrillLanguage.Choose("ЖЕТОНЫ ","TOKENS ")+economy.Progression.DepthTokenBalance;
        if(upgradeRows!=null)
            foreach(var row in upgradeRows)
                if(row!=null)
                {
                    if(IsOpen&&playerSystem!=null&&playerSystem.UpgradeCatalog!=null&&economy?.Progression!=null)row.Refresh(playerSystem,economy.Progression,available);
                    else row.PurchaseButton.interactable=false;
                }
        if (movesButton != null) movesButton.interactable = available && playerSystem.MaxMoves < int.MaxValue;
        if (damageButton != null) damageButton.interactable = available && playerSystem.DrillDamage < PlayerSystem.MaxDrillDamage;
        if (healthButton != null) healthButton.interactable = available && playerSystem.MaxHealth < PlayerSystem.MaxHealthValue;
        if (speedButton != null) speedButton.interactable = available;
        if (playerSystem == null) return;
        if(presentation!=null){if(IsOpen)presentation.Refresh(available);else presentation.DisableInteraction();}
        if (movesValue != null) movesValue.text = $"MoveCount: {playerSystem.MaxMoves}";
        if (damageValue != null) damageValue.text = playerSystem.DrillDamage >= PlayerSystem.MaxDrillDamage
            ? $"Damage: {playerSystem.DrillDamage} (MAX)" : $"Damage: {playerSystem.DrillDamage}";
        if (healthValue != null) healthValue.text = playerSystem.MaxHealth >= PlayerSystem.MaxHealthValue
            ? $"Health: {playerSystem.MaxHealth} (MAX)" : $"Health: {playerSystem.MaxHealth}";
        if (speedValue != null) speedValue.text = $"Speed: {playerSystem.MovementSpeed:0.##}";
    }
}
