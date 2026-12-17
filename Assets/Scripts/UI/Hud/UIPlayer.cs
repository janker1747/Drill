using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Displays PlayerSystem data without owning any gameplay state.
/// </summary>
public sealed class UIPlayer : MonoBehaviour
{
    [SerializeField] private PlayerSystem playerSystem;
    [FormerlySerializedAs("moveTimerFill")] [SerializeField] private Image _moveTimerFill;
    [SerializeField] private TMP_Text _moveCountText;
    [Header("Health and Depth")]
    [SerializeField] private Image[] healthIcons;
    [SerializeField] private Sprite fullHeart;
    [SerializeField] private Sprite emptyHeart;
    [SerializeField] private TMP_Text depthText;
    [Header("Experience")]
    [SerializeField] private Image levelFillImage;
    [SerializeField] private RectTransform experienceTarget;
    [SerializeField] private Canvas uiCanvas;
    [Header("Experience Fly Animation")]
    [SerializeField, Tooltip("Sprite shown while experience flies to the drill. Empty uses the destroyed ExpRock sprite.")]
    private Sprite experienceFlySprite;
    [SerializeField, Min(1f), Tooltip("Movement speed in Canvas units per second.")]
    private float experienceFlySpeed = 1200f;
    [SerializeField, Range(1, 32), Tooltip("Preallocated fly icons. Extra pickups reuse the oldest visual; experience is always awarded immediately.")]
    private int maxExperienceIcons = 16;
    [SerializeField, Min(1f), Tooltip("Width and height of the flying sprite in Canvas units.")]
    private float experienceIconSize = 28f;
    [SerializeField, Min(0f)] private float experienceArcHeight = 90f;
    [SerializeField, Min(0.01f)] private float fillAnimationDuration = 0.18f;
    [SerializeField] private RockCrusherView crusherView;
    [Header("Game Over")]
    [SerializeField] private GameObject gameOverRoot;
    [SerializeField] private TMP_Text finalDepthText;
    [SerializeField] private TMP_Text finalBlocksText;
    [SerializeField] private TMP_Text finalLevelText;
    [SerializeField] private Button restartButton;

    private int displayedDepth = -1;
    private Rect lastDepthArea;
    private RectTransform depthPlate, movePlate;
    private DrillTachometer tachometer;
    private bool started;
    private bool restarting;
    private RockEconomy economy;
    private GameAudio runAudio;
    private RunEncounterDirector encounters;
    private TMP_Text tokenPickup;
    private TMP_Text tokenResult;
    private RectTransform tokenPickupIcon;
    private RectTransform tokenResultIcon;
    private float tokenPickupRemaining;
    private const float TokenPickupSeconds = 1.8f;
    private sealed class ExperienceIcon
    {
        public GameObject Object;
        public RectTransform Rect;
        public Image Image;
        public Vector2 Start, Control, Finish;
        public float Elapsed, Duration, Progress;
        public ulong Sequence;
        public int Levels;
        public bool Active;
    }

    private ExperienceIcon[] experienceIcons;
    private RectTransform experienceCanvasRect;
    private Camera experienceWorldCamera;
    private int nextExperienceIcon;
    private ulong experienceSequence, appliedExperienceSequence;
    private int collectedLevels, appliedLevels;
    private bool fillActive, fillToLevelEnd;
    private float fillFrom, fillTarget, fillElapsed;
    private float displayedExperienceFill;
    private PlayerExperienceContour experienceContour;
    private bool HasExperienceDisplay => experienceContour != null || levelFillImage != null;

    public int ExperienceIconCapacity => experienceIcons?.Length ?? 0;
    public RectTransform TutorialRestartTarget => restartButton != null ? restartButton.transform as RectTransform : null;
    public RectTransform TutorialLevelTarget => experienceContour != null ? null : experienceTarget;
    public int ActiveExperienceIconCount { get; private set; }

    public int DisplayedMoves => playerSystem != null ? playerSystem.CurrentMoves : 0;

    private void Awake()
    {
        if (playerSystem == null)
            playerSystem = FindFirstObjectByType<PlayerSystem>();
        economy = FindFirstObjectByType<RockEconomy>();
        runAudio = FindFirstObjectByType<GameAudio>();
        encounters = FindFirstObjectByType<RunEncounterDirector>();
        depthPlate = MakeReadout(depthText);
        if (depthPlate != null)
        {
            tachometer = new GameObject("Drill RPM", typeof(RectTransform), typeof(DrillTachometer))
                .GetComponent<DrillTachometer>();
            tachometer.rectTransform.SetParent(depthPlate, false);
            tachometer.raycastTarget = false;
            tachometer.rectTransform.anchorMin = new Vector2(.055f, 0);
            tachometer.rectTransform.anchorMax = new Vector2(.945f, 0);
            tachometer.rectTransform.sizeDelta = new Vector2(0, 10);
            tachometer.rectTransform.anchoredPosition = new Vector2(0, 10);
        }
        movePlate = MakeReadout(_moveCountText);
        if (movePlate != null)
            MenuViewport.Pin(movePlate, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(76, 57));
        CreateTokenLabels();
        ResolveExperienceUi();
        CreateExperienceContour();
        InitializeExperiencePool();
        if (crusherView != null) crusherView.Prewarm();
    }

    private void OnEnable()
    {
        if (playerSystem != null)
        {
            playerSystem.MovesChanged += TextUpdate;
            playerSystem.HealthChanged += UpdateHealth;
            playerSystem.DepthChanged += UpdateDepth;
            playerSystem.ExperienceCollected += ShowExperienceGain;
            playerSystem.Died += ShowGameOver;
        }
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        if (economy != null) economy.DepthTokensEarned += ShowDepthTokenPickup;
        DrillLanguage.Changed += RefreshResultToken;
        if (started) RefreshDisplay();
    }

    private void Start()
    {
        started = true;
        RefreshDisplay();
    }

    private void OnDisable()
    {
        if (playerSystem != null)
        {
            playerSystem.MovesChanged -= TextUpdate;
            playerSystem.HealthChanged -= UpdateHealth;
            playerSystem.DepthChanged -= UpdateDepth;
            playerSystem.ExperienceCollected -= ShowExperienceGain;
            playerSystem.Died -= ShowGameOver;
        }
        if (restartButton != null) restartButton.onClick.RemoveListener(Restart);
        if (economy != null) economy.DepthTokensEarned -= ShowDepthTokenPickup;
        DrillLanguage.Changed -= RefreshResultToken;
        if (tokenPickup != null) tokenPickup.gameObject.SetActive(false);
        tokenPickupRemaining = 0f;
        if (experienceContour != null) experienceContour.gameObject.SetActive(false);
        ResetExperienceVisuals();
    }

    private void OnDestroy()
    {
        if (experienceContour != null) Destroy(experienceContour.gameObject);
    }

    public void RefreshDisplay()
    {
        if (playerSystem == null) return;
        TextUpdate(Application.isPlaying ? playerSystem.CurrentMoves : playerSystem.MaxMoves, playerSystem.MaxMoves);
        UpdateHealth(Application.isPlaying ? playerSystem.CurrentHealth : playerSystem.MaxHealth, playerSystem.MaxHealth);
        displayedDepth = -1;
        UpdateDepth(Application.isPlaying ? playerSystem.MaximumDepth : 0f);
        ResetExperienceVisuals();
        SetExperienceFill(Application.isPlaying ? playerSystem.ExperienceProgress : 0f);
        if (gameOverRoot != null) gameOverRoot.SetActive(Application.isPlaying && playerSystem.IsDead);
        if (Application.isPlaying && playerSystem.IsDead) ShowGameOver();
    }

    private void UpdateHealth(int current, int maximum)
    {
        if (healthIcons == null) return;
        int visible=Mathf.Min(maximum,healthIcons.Length);
        if(healthIcons.Length>PlayerSystem.MaxHealthValue&&visible>0&&healthIcons[0]!=null)
        {
            var parent=healthIcons[0].transform.parent as RectTransform;
            float width=parent!=null?parent.rect.width:190;
            float side=Mathf.Min(76,Mathf.Max(12,(width-8*(visible-1))/visible));
            for(int i=0;i<visible;i++)if(healthIcons[i]!=null)
            {
                var r=healthIcons[i].rectTransform;r.anchorMin=r.anchorMax=Vector2.one;r.pivot=new Vector2(.5f,.5f);
                r.sizeDelta=Vector2.one*side;r.anchoredPosition=new Vector2(-side*.5f-i*(side+8),-40);
            }
        }
        for (int i = 0; i < healthIcons.Length; i++)
        {
            if (healthIcons[i] == null) continue;
            healthIcons[i].gameObject.SetActive(i < maximum);
            healthIcons[i].sprite = i < current
                ? playerSystem!=null && playerSystem.Items!=null && playerSystem.Items.IsStoneHeart(i)
                    ? RigActionFeedback.StoneHeart ?? fullHeart : fullHeart
                : emptyHeart;
        }
    }

    private void UpdateDepth(float depth)
    {
        int meters = Mathf.FloorToInt(depth);
        if (meters == displayedDepth) return;
        displayedDepth = meters;
        if (depthText != null) depthText.text = $"Глубина: {meters} м";
    }

    // All objects and UI references are prepared once, before the first pickup.
    private void InitializeExperiencePool()
    {
        experienceWorldCamera = Camera.main;
        experienceCanvasRect = uiCanvas != null ? uiCanvas.transform as RectTransform : null;
        if (experienceCanvasRect == null || (experienceContour == null && (experienceTarget == null || levelFillImage == null))) return;

        var root = new GameObject("Experience Effects", typeof(RectTransform), typeof(Canvas));
        var rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(experienceCanvasRect, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
        // A nested canvas keeps animated icons out of the HUD's batching rebuilds.
        // It inherits sorting from the parent and needs no GraphicRaycaster.
        root.GetComponent<Canvas>().overrideSorting = false;
        experienceIcons = new ExperienceIcon[Mathf.Clamp(maxExperienceIcons, 1, 32)];
        for (int i = 0; i < experienceIcons.Length; i++)
        {
            var iconObject = new GameObject("Experience Fly Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObject.SetActive(false);
            var rect = iconObject.GetComponent<RectTransform>();
            rect.SetParent(rootRect, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.one * experienceIconSize;
            var image = iconObject.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            experienceIcons[i] = new ExperienceIcon { Object = iconObject, Rect = rect, Image = image };
        }
    }

    private void ShowExperienceGain(ExperienceGainInfo info)
    {
        if (!isActiveAndEnabled || !HasExperienceDisplay) return;
        ulong sequence = ++experienceSequence;
        collectedLevels += info.LevelsGained;
        Sprite flyingSprite = experienceFlySprite != null ? experienceFlySprite : info.Sprite;
        if (flyingSprite == null || experienceIcons == null ||
            !TryGetExperiencePath(info.WorldPosition, out Vector2 start, out Vector2 finish))
        {
            ApplyExperienceArrival(sequence, collectedLevels, info.Progress);
            return;
        }

        ExperienceIcon slot = null;
        // Prefer a free slot. Only replace the oldest flight when the entire pool is busy.
        for (int i = 0; i < experienceIcons.Length; i++)
        {
            int index = (nextExperienceIcon + i) % experienceIcons.Length;
            if (experienceIcons[index].Active) continue;
            slot = experienceIcons[index];
            nextExperienceIcon = (index + 1) % experienceIcons.Length;
            break;
        }
        if (slot == null)
        {
            slot = experienceIcons[0];
            for (int i = 1; i < experienceIcons.Length; i++)
                if (experienceIcons[i].Sequence < slot.Sequence) slot = experienceIcons[i];
            ApplyExperienceArrival(slot.Sequence, slot.Levels, slot.Progress);
        }
        else ActiveExperienceIconCount++;

        slot.Sequence = sequence;
        slot.Levels = collectedLevels;
        slot.Progress = info.Progress;
        slot.Start = start;
        slot.Finish = finish;
        // Deterministic visual variation does not consume the gameplay random stream.
        float side = ((sequence * 2654435761UL) & 65535UL) / 65535f * 2f - 1f;
        float arcHeight = experienceContour != null
            ? Mathf.Min(experienceArcHeight, Vector2.Distance(start, finish) * .45f) : experienceArcHeight;
        slot.Control = (start + finish) * 0.5f + new Vector2(side * arcHeight * 0.45f, arcHeight);
        slot.Elapsed = 0f;
        slot.Duration = Mathf.Max(0.05f, Vector2.Distance(start, finish) / Mathf.Max(1f, experienceFlySpeed));
        slot.Active = true;
        slot.Image.sprite = flyingSprite;
        slot.Rect.anchoredPosition = start;
        slot.Rect.localScale = Vector3.one * 0.85f;
        slot.Rect.localRotation = Quaternion.identity;
        slot.Object.SetActive(true);
    }

    private bool TryGetExperiencePath(Vector3 worldPosition, out Vector2 start, out Vector2 finish)
    {
        start = finish = default;
        if (experienceCanvasRect == null || uiCanvas == null) return false;
        if (experienceWorldCamera == null) experienceWorldCamera = Camera.main;
        if (experienceWorldCamera == null) return false;
        Camera uiCamera = uiCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : uiCanvas.worldCamera;
        Vector2 screen = experienceWorldCamera.WorldToScreenPoint(worldPosition);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(experienceCanvasRect, screen, uiCamera, out start)
            && TryGetExperienceDestination(uiCamera, out finish);
    }

    private bool TryGetExperienceDestination(Camera uiCamera, out Vector2 finish)
    {
        finish = default;
        if (experienceContour == null && experienceTarget == null) return false;
        Vector2 screen = experienceContour != null
            ? experienceWorldCamera.WorldToScreenPoint(experienceContour.WorldTarget)
            : RectTransformUtility.WorldToScreenPoint(uiCamera, experienceTarget.position);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(experienceCanvasRect, screen, uiCamera, out finish);
    }

    private void AdvanceExperience(float deltaTime)
    {
        if (experienceIcons != null)
        {
            Vector2 movingTarget = default;
            bool followDrill = ActiveExperienceIconCount > 0 && experienceContour != null && experienceWorldCamera != null &&
                TryGetExperienceDestination(uiCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : uiCanvas.worldCamera, out movingTarget);
            foreach (ExperienceIcon slot in experienceIcons)
            {
                if (!slot.Active) continue;
                slot.Elapsed += deltaTime;
                float time = Mathf.Clamp01(slot.Elapsed / slot.Duration);
                if (time >= 1f)
                {
                    slot.Active = false;
                    slot.Object.SetActive(false);
                    slot.Image.sprite = null;
                    ActiveExperienceIconCount--;
                    ApplyExperienceArrival(slot.Sequence, slot.Levels, slot.Progress);
                    continue;
                }
                float smooth = time * time * (3f - 2f * time);
                float inverse = 1f - smooth;
                Vector2 drift = followDrill ? movingTarget - slot.Finish : Vector2.zero;
                slot.Rect.anchoredPosition = inverse * inverse * slot.Start
                    + 2f * inverse * smooth * slot.Control + smooth * smooth * slot.Finish + smooth * drift;
                float scale = Mathf.Lerp(0.85f, 0.35f, smooth) + Mathf.Sin(smooth * Mathf.PI) * 0.35f;
                slot.Rect.localScale = Vector3.one * scale;
                slot.Rect.localRotation = Quaternion.Euler(0f, 0f, smooth * 270f);
            }
        }
        AdvanceExperienceFill(deltaTime);
    }

    private void ApplyExperienceArrival(ulong sequence, int levels, float progress)
    {
        // Flights have different lengths: an older arrival must never roll the bar back.
        if (sequence <= appliedExperienceSequence) return;
        appliedExperienceSequence = sequence;
        StartFillAnimation(progress, levels > appliedLevels);
        appliedLevels = levels;
    }

    private void StartFillAnimation(float target, bool completedLevel)
    {
        if (!HasExperienceDisplay) return;
        fillTarget = Mathf.Clamp01(target);
        // Frequent arrivals update the destination without restarting the level-end phase.
        if (fillActive && fillToLevelEnd) return;
        fillFrom = displayedExperienceFill;
        fillElapsed = 0f;
        fillToLevelEnd = completedLevel;
        fillActive = true;
    }

    private void AdvanceExperienceFill(float deltaTime)
    {
        if (!fillActive || !HasExperienceDisplay) return;
        fillElapsed += deltaTime;
        float duration = Mathf.Max(0.01f, fillAnimationDuration);
        // At most two phases: fill the completed level, then show its remainder.
        for (int phase = 0; phase < 2 && fillActive; phase++)
        {
            float time = Mathf.Clamp01(fillElapsed / duration);
            SetExperienceFill(Mathf.Lerp(fillFrom, fillToLevelEnd ? 1f : fillTarget, time * time * (3f - 2f * time)));
            if (time < 1f) break;
            if (!fillToLevelEnd) { fillActive = false; break; }
            fillToLevelEnd = false;
            fillElapsed -= duration;
            fillFrom = 0f;
            SetExperienceFill(0f);
        }
    }

    private void ResetExperienceVisuals()
    {
        if (experienceIcons != null)
        {
            foreach (ExperienceIcon slot in experienceIcons)
            {
                slot.Active = false;
                slot.Object.SetActive(false);
                slot.Image.sprite = null;
            }
        }
        ActiveExperienceIconCount = 0;
        fillActive = fillToLevelEnd = false;
        appliedExperienceSequence = experienceSequence;
        appliedLevels = collectedLevels;
    }

    private void SetExperienceFill(float value)
    {
        displayedExperienceFill = Mathf.Clamp01(value);
        if (experienceContour != null) experienceContour.SetProgress(displayedExperienceFill);
        else if (levelFillImage != null) levelFillImage.fillAmount = displayedExperienceFill;
    }

    private void CreateExperienceContour()
    {
        if (playerSystem == null) return;
        var body = playerSystem.transform.Find("body")?.GetComponent<SpriteRenderer>();
        if (body == null || body.sprite == null || body.sharedMaterial == null) return;
        var contour = new GameObject("Rear experience contour");
        contour.transform.SetParent(body.transform, false);
        experienceContour = contour.AddComponent<PlayerExperienceContour>();
        experienceContour.Initialize(body);
        contour.SetActive(false);
        if (experienceTarget != null) experienceTarget.gameObject.SetActive(false);
    }

    private void ResolveExperienceUi()
    {
        if (uiCanvas == null) uiCanvas = GetComponentInParent<Canvas>();

        Transform levelRoot = experienceTarget == null || levelFillImage == null
            ? FindChildByName(transform, "PlayerLvlImage") : null;
        if (levelFillImage == null)
        {
            Transform fill = FindChildByName(levelRoot != null ? levelRoot : transform, "FillingSprite");
            if (fill != null) levelFillImage = fill.GetComponent<Image>();
        }

        if (experienceTarget == null)
        {
            experienceTarget = levelRoot as RectTransform;
            if (experienceTarget == null && levelFillImage != null)
                experienceTarget = levelFillImage.rectTransform;
        }

        if (levelFillImage != null && levelFillImage.type != Image.Type.Filled)
        {
            levelFillImage.type = Image.Type.Filled;
            levelFillImage.fillMethod = Image.FillMethod.Horizontal;
            levelFillImage.fillOrigin = 0;
        }
    }

    private static Transform FindChildByName(Transform root, string objectName)
    {
        if (root == null) return null;
        if (root.name == objectName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByName(root.GetChild(i), objectName);
            if (found != null) return found;
        }
        return null;
    }

    private void OnValidate()
    {
        maxExperienceIcons = Mathf.Clamp(maxExperienceIcons, 1, 32);
        experienceFlySpeed = Mathf.Max(1f, experienceFlySpeed);
        experienceIconSize = Mathf.Max(1f, experienceIconSize);
        experienceArcHeight = Mathf.Max(0f, experienceArcHeight);
        fillAnimationDuration = Mathf.Max(0.01f, fillAnimationDuration);
    }

    private void ShowGameOver()
    {
        if (playerSystem == null || gameOverRoot == null) return;
        if (finalDepthText != null) finalDepthText.text = Mathf.FloorToInt(playerSystem.MaximumDepth)+DrillLanguage.Choose(" м"," m");
        if (tokenPickup != null) tokenPickup.gameObject.SetActive(false);
        tokenPickupRemaining = 0f;
        RefreshResultToken();
        if (finalBlocksText != null) finalBlocksText.text = playerSystem.DestroyedBlocks.ToString();
        if (finalLevelText != null) finalLevelText.text = playerSystem.FinalLevel.ToString();
        gameOverRoot.SetActive(true);
        gameOverRoot.transform.SetAsLastSibling();
        if (restartButton != null)
        {
            restartButton.interactable = true;
            restartButton.Select();
        }
    }

    public void Restart()
    {
        if (restarting) return;
        restarting = true;
        if (crusherView != null) crusherView.Complete();
        if (restartButton != null) restartButton.interactable = false;
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(gameObject.scene.path);
    }

    private void LateUpdate()
    {
        LayoutDepth();
        TickDepthTokenPickup();
        if (experienceContour != null)
        {
            bool visible = playerSystem != null && playerSystem.IsPlaying && !playerSystem.IsDead;
            if (experienceContour.gameObject.activeSelf != visible) experienceContour.gameObject.SetActive(visible);
        }
        else if (experienceTarget != null && experienceTarget.parent is RectTransform footer &&
            experienceTarget.anchorMin.Equals(new Vector2(.5f, 0f)) &&
            experienceTarget.anchorMax.Equals(experienceTarget.anchorMin))
        {
            var safe = GameplayHudLayout.FooterArea(footer);
            experienceTarget.anchoredPosition = new Vector2(
                safe.center.x - footer.rect.center.x,
                safe.yMin - footer.rect.yMin + experienceTarget.rect.height * experienceTarget.pivot.y);
        }
        AdvanceExperience(Time.unscaledDeltaTime);
        if (playerSystem != null && _moveTimerFill != null)
            _moveTimerFill.fillAmount = playerSystem.RecoveryProgress;
    }

    private static RectTransform MakeReadout(TMP_Text number)
    {
        if (number == null) return null;
        var plate = new GameObject(number.name + " backplate", typeof(RectTransform), typeof(HubPanelGraphic))
            .GetComponent<HubPanelGraphic>();
        plate.rectTransform.SetParent(number.transform.parent, false);
        plate.rectTransform.SetSiblingIndex(number.transform.GetSiblingIndex());
        plate.raycastTarget = false;
        plate.WorkstationTheme = true;
        plate.Style = HubPanelGraphic.PanelStyle.Inset;
        return plate.rectTransform;
    }

    private void CreateTokenLabels()
    {
        if (depthText != null)
            tokenPickup = AddTokenLabel(depthText, depthText.rectTransform, "Depth token pickup",
                new Vector2(.5f, 0), new Vector2(0, -13), new Vector2(250, 32),
                Mathf.Max(17f, depthText.fontSize * .56f), out tokenPickupIcon);

        if (finalDepthText != null && finalDepthText.transform.parent is RectTransform summary)
            tokenResult = AddTokenLabel(finalDepthText, summary, "Depth tokens earned",
                Vector2.one * .5f, new Vector2(0, -17), new Vector2(180, 15),
                finalDepthText.fontSize, out tokenResultIcon);
    }

    private static TMP_Text AddTokenLabel(TMP_Text reference, RectTransform parent, string name,
        Vector2 anchor, Vector2 position, Vector2 size, float fontSize, out RectTransform icon)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        var label = root.GetComponent<TextMeshProUGUI>();
        var rect = label.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        label.font = reference.font;
        label.fontSharedMaterial = reference.fontSharedMaterial;
        label.fontSize = fontSize;
        label.color = WorkstationPalette.Cream;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        var glyph = new GameObject("Depth token", typeof(RectTransform), typeof(Image));
        icon = (RectTransform)glyph.transform;
        icon.SetParent(rect, false);
        icon.sizeDelta = new Vector2(fontSize * 1.12f, fontSize);
        glyph.GetComponent<Image>().raycastTarget = false;
        DepthTokenIcon.Apply(icon);
        root.SetActive(false);
        return label;
    }

    private static void SetTokenLabel(TMP_Text label, RectTransform icon, int count)
    {
        label.text = count == 1 ? DrillLanguage.Choose("ЖЕТОН +1", "TOKEN +1") :
            DrillLanguage.Choose("ЖЕТОНЫ +", "TOKENS +") + count;
        float width = label.GetPreferredValues(label.text).x;
        icon.anchoredPosition = new Vector2(-width * .5f - icon.rect.width * .72f, 0);
    }

    private void ShowDepthTokenPickup(int count)
    {
        if (tokenPickup == null || playerSystem == null || playerSystem.IsDead || count <= 0) return;
        SetTokenLabel(tokenPickup, tokenPickupIcon, count);
        tokenPickupRemaining = TokenPickupSeconds;
        tokenPickup.gameObject.SetActive(true);
        runAudio?.PlayDepthToken();
        TickDepthTokenPickup();
    }

    private void TickDepthTokenPickup()
    {
        if (tokenPickupRemaining <= 0f || tokenPickup == null) return;
        tokenPickupRemaining = Mathf.Max(0, tokenPickupRemaining - Time.unscaledDeltaTime);
        float alpha = Mathf.Clamp01(tokenPickupRemaining / .28f);
        var color = (Color)WorkstationPalette.Cream;
        color.a = alpha;
        tokenPickup.color = color;
        tokenPickupIcon.GetComponent<Image>().color = new Color(1f, 1f, 1f, alpha);
        float pulse = Mathf.Sin(Mathf.Clamp01((TokenPickupSeconds - tokenPickupRemaining) / .20f) * Mathf.PI);
        tokenPickup.rectTransform.localScale = Vector3.one * (1f + pulse * .12f);
        if (tokenPickupRemaining == 0f) tokenPickup.gameObject.SetActive(false);
    }

    private void RefreshResultToken()
    {
        if (tokenResult == null) return;
        int count = economy != null ? economy.RunDepthTokensEarned : 0;
        tokenResultIcon.gameObject.SetActive(count > 0);
        if (count > 0)
        {
            tokenResult.gameObject.SetActive(true);
            SetTokenLabel(tokenResult, tokenResultIcon, count);
        }
        else if (encounters != null && economy != null &&
                 encounters.TryGetNextEncounterGoal(economy.Progression, out string name, out int depth))
        {
            tokenResult.gameObject.SetActive(true);
            tokenResult.text = name + DrillLanguage.Choose(" · ОТ ", " · FROM ") + depth + DrillLanguage.Choose(" м", " m");
        }
        else tokenResult.gameObject.SetActive(false);
    }
    
    private void LayoutDepth()
    {
        if (depthText == null || depthText.rectTransform.parent is not RectTransform header) return;
        bool show = playerSystem != null && playerSystem.IsPlaying && !playerSystem.IsDead;
        if (movePlate != null && movePlate.gameObject.activeSelf != show) movePlate.gameObject.SetActive(show);
        if (depthPlate != null && depthPlate.gameObject.activeSelf != show) depthPlate.gameObject.SetActive(show);
        if (show && tachometer != null) tachometer.Read(playerSystem);
        Rect safe = MenuViewport.SafeRect(header);
        bool pickup = tokenPickupRemaining > 0;
        if (safe == lastDepthArea && pickup == plateExpanded) return;
        plateExpanded = pickup;
        lastDepthArea = safe;
        float bandHeight = Mathf.Min(safe.height * .09f, safe.width * .17f);
        var center = new Vector2(safe.center.x, safe.yMax - bandHeight * .5f);
        var size = new Vector2(Mathf.Min(safe.width * .48f, 440f), Mathf.Min(bandHeight, 82f));
        float extension = (pickup ? 36 : 0) + 12;
        if (depthPlate != null)
            MenuViewport.Pin(depthPlate, Vector2.one * .5f, Vector2.one * .5f,
                center - Vector2.up * extension * .5f, size + new Vector2(32, extension));
        MenuViewport.Pin(depthText.rectTransform, Vector2.one * .5f, Vector2.one * .5f,
            center, size);
    }

    private bool plateExpanded;

    private void TextUpdate(int CurentMoves, int MaxMoves)
    {
        if (_moveCountText != null) _moveCountText.text = $"{CurentMoves}";
    }
}
