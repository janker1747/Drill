using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Moves the player one grid cell at a time from keyboard or touch input.
/// </summary>
public sealed class PlayerMovement : MonoBehaviour
{
    [Header("Grid Movement")]
    [SerializeField] private Vector2 cellSize = new(3f, 3f);
    [Tooltip("Fallback duration used only when PlayerSystem is not assigned.")]
    [SerializeField, Min(0.01f)] private float stepDuration = 0.10f;
    [SerializeField, Min(0f), Tooltip("How long the latest command entered during a step remains buffered.")]
    private float inputBufferTime = 0.22f;
    [SerializeField, Min(0.01f)] private float dashStepDuration = 0.06f;
    [SerializeField, Min(0.04f)] private float reboundDuration = 0.16f;

    [Header("Movement Animation")]
    [SerializeField] private Ease movementEase = Ease.OutQuad;
    [SerializeField, Tooltip("Optional common parent for the player's sprites. Empty animates the Player transform.")]
    private Transform visualRoot;
    [SerializeField, Range(0f, 0.35f)] private float stretchAmount = 0.12f;
    [SerializeField, Range(0f, 0.35f)] private float squashAmount = 0.08f;

    [Header("Camera Boundary")]
    [SerializeField] private Camera boundsCamera;
    [SerializeField] private bool limitToCameraTop = true;
    [SerializeField, Min(0f), Tooltip("World-space clearance above the player's center. Use half the player height to keep its sprite visible.")]
    private float topBoundaryPadding = 1.5f;

    [Header("Swipe")]
    [Tooltip("Minimum swipe length as a part of the shorter screen side.")]
    [SerializeField, Range(0.01f, 0.3f)] private float minSwipeDistance = 0.035f;

    [Header("Rocks")]
    [SerializeField] private RockGridSpawner rockSpawner;

    [Header("Player State")]
    [SerializeField] private PlayerSystem playerSystem;
    [SerializeField] private MetaProgressionMenu metaProgressionMenu;

    private RockShopView rockShop;
    private HubController hub;
    private FirstRunTutorial tutorial;
    private RunItemController items;
    private RunItemDraft itemDraft;
    private PlayerPursuitStatus pursuitStatus;
    private SuperUpgrades supers;
    private bool lastStepPaid,freeRepeat,waitingForItemChoice;
    private bool waitingForRicochet;
    private int movesBeforePayment;

    private int activeFingerId = -1;
    private Vector2 swipeStart;
    private bool swipeConsumed;
    private const float HoldDelay = .2f;
    private Vector2Int keyboardHold, screenHold, swipeHold;
    private float keyboardRepeatAt, screenRepeatAt, swipeRepeatAt;
    private static readonly (Vector2Int Direction, KeyCode Arrow, KeyCode Letter)[] DirectionKeys =
    {
        (Vector2Int.left, KeyCode.LeftArrow, KeyCode.A),
        (Vector2Int.right, KeyCode.RightArrow, KeyCode.D),
        (Vector2Int.down, KeyCode.DownArrow, KeyCode.S),
        (Vector2Int.up, KeyCode.UpArrow, KeyCode.W)
    };
    private Vector2Int bufferedDirection;
    private float bufferedAt;
    private Vector2Int lastTravelDirection;
    private float lastTravelAt=float.NegativeInfinity;
    private float lastCompletedAt=float.NegativeInfinity,observedStepRate;
    private Vector3 stepStart;
    private Vector3 stepTarget;
    private Vector2Int turretPush;
    private bool isMoving;
    private bool stepDrilledRock;
    private bool stepHitRock;
    private bool stepBlocked;
    private bool automaticStep;
    private int dashStepsRemaining;
    private int pilotCharge;
    private bool piercingDash;
    public int PilotCharge => pilotCharge;
    public bool IsPiercingDash => piercingDash && IsDashing;
    private Vector2Int dashDirection;
    private readonly System.Collections.Generic.List<Vector3> activatedPanels = new(8);
    private Vector3 baseVisualScale;
    private Sequence moveSequence;

    public event Action<Vector3, Vector3, bool> StepCompleted;
    public event Action<bool> StepStarted;
    internal ChazerController TrailFollower { get; set; }
    public Vector2 CellSize => cellSize;

    public bool IsMovingUp => isMoving && !stepBlocked && stepTarget.y > stepStart.y;
    // A drill impact should not advance the depth record or pull the camera into a wall.
    public Vector3 ProgressPosition => isMoving && stepBlocked ? stepStart : transform.position;
    internal Vector3 DestinationPosition => isMoving && !stepBlocked ? stepTarget : ProgressPosition;
    public float HorizontalStepProgress=>isMoving&&!stepBlocked?Mathf.Min(Mathf.Abs(transform.position.x-stepStart.x),Mathf.Abs(stepTarget.x-stepStart.x)):0;
    public bool IsDashing => isMoving && automaticStep;
    public bool IsMoving => isMoving || waitingForRicochet;
    public bool IsDrilling => isMoving && stepHitRock;
    private RockTarget hydroTarget;
    private Vector2Int hydroDirection;
    internal bool Tethered => hydroTarget.IsValid && items!=null && items.CanRepeat(hydroTarget);
    internal Vector3 TetherPoint => stepTarget;
    public Vector2Int PredictionDirection=>stepBlocked||(pursuitStatus!=null&&pursuitStatus.IsFrozen)?Vector2Int.zero:
        isMoving||Time.time-lastTravelAt<=.3f?lastTravelDirection:Vector2Int.zero;
    // Estimate the actual cadence of completed steps, including pauses between
    // swipes. Inspector movement speed alone exaggerates sustained travel.
    public float PredictionStepRate
    {
        get
        {
            float speed=playerSystem!=null?playerSystem.MovementSpeed:1/Mathf.Max(.01f,stepDuration);
            float limit=IsDashing?Mathf.Max(speed,1/Mathf.Max(.01f,dashStepDuration)):speed;
            return Mathf.Clamp(observedStepRate>0?observedStepRate:4,.1f,Mathf.Max(.1f,limit));
        }
    }
    public Vector3 SnapToCell(Vector3 position)=>rockSpawner!=null?rockSpawner.SnapToCell(position):position;

#if UNITY_EDITOR || UNITY_STANDALONE
    private bool mouseSwipeActive;
#endif

    private void Awake()
    {
        if (rockSpawner == null)
            rockSpawner = FindFirstObjectByType<RockGridSpawner>();

        if (playerSystem == null)
            playerSystem = GetComponent<PlayerSystem>();
        if (metaProgressionMenu == null)
            metaProgressionMenu = FindFirstObjectByType<MetaProgressionMenu>();
        if (boundsCamera == null)
            boundsCamera = Camera.main;
        if (visualRoot == null)
            visualRoot = transform;
        baseVisualScale = visualRoot.localScale;
        rockShop = FindFirstObjectByType<RockShopView>();
        hub = GetComponent<HubController>();
        tutorial = GetComponent<FirstRunTutorial>();
        items=GetComponent<RunItemController>();itemDraft=GetComponent<RunItemDraft>();
        pursuitStatus=GetComponent<PlayerPursuitStatus>();
        supers=GetComponent<SuperUpgrades>();
    }

    private void Update()
    {
        if(discardedInputFrame==Time.frameCount){ResetInput();return;}
        if (playerSystem != null && playerSystem.IsDead)
        {
            CancelActiveStep();
            ResetInput();
            return;
        }
        if (Time.timeScale <= 0f || (pursuitStatus!=null&&pursuitStatus.IsFrozen))
        {
            ResetInput();
            return;
        }
        if (waitingForRicochet && (supers == null || !supers.RicochetInFlight))
        {
            waitingForRicochet = false;
            FinishStepActions();
        }

        // Track every gesture phase even while a step is animating.
        Vector2Int swipeDirection = ReadSwipeStep();
        Vector2Int keyboardDirection = ReadKeyboardStep();
        if (keyboardDirection != Vector2Int.zero)
        {
            keyboardHold = keyboardDirection;
            keyboardRepeatAt = Time.unscaledTime + HoldDelay;
            RequestStep(keyboardDirection);
        }
        else if (swipeDirection != Vector2Int.zero) HandleSwipeDirection(swipeDirection);
        else RepeatHeldDirection();
    }

    private void RepeatHeldDirection()
    {
        if (IsMoving || playerSystem == null || !playerSystem.IsPlaying || playerSystem.IsHubLaunching ||
            supers == null || !supers.Enabled(RockProgression.ContinuousDriveId)) return;

        if (keyboardHold != Vector2Int.zero)
            keyboardHold = ReadKeyboardStep(held: true, preferred: keyboardHold);
        float now = Time.unscaledTime;
        if (keyboardHold != Vector2Int.zero && now >= keyboardRepeatAt) TryMove(keyboardHold);
        else if (screenHold != Vector2Int.zero && now >= screenRepeatAt) TryMove(screenHold);
        else if (swipeHold != Vector2Int.zero && now >= swipeRepeatAt) TryMove(swipeHold);
    }

    /// <summary>Routes a swipe to movement; a right swipe may close the open workshop.</summary>
    public bool HandleSwipe(Vector2 screenDelta) => HandleSwipeDirection(GetSwipeDirection(screenDelta));

    /// <summary>Screen buttons share the same movement buffer and rules as swipes.</summary>
    public bool RequestScreenStep(Vector2Int direction)
    {
        if (direction != Vector2Int.left && direction != Vector2Int.right && direction != Vector2Int.down) return false;
        return RequestStep(direction);
    }

    internal void SetScreenDirectionHeld(Vector2Int direction, bool held)
    {
        if (!held)
        {
            if (screenHold == direction) screenHold = Vector2Int.zero;
            return;
        }
        screenHold = direction;
        screenRepeatAt = Time.unscaledTime + HoldDelay;
    }

    private bool HandleSwipeDirection(Vector2Int direction)
    {
        if (rockShop != null && rockShop.IsOpen) return false;
        if (direction == Vector2Int.zero || !isActiveAndEnabled || Time.timeScale <= 0f ||
            (playerSystem != null && playerSystem.IsDead)) return false;
        if (playerSystem != null && playerSystem.CanUpgrade &&
            metaProgressionMenu != null && metaProgressionMenu.isActiveAndEnabled)
        {
            if (direction == Vector2Int.right && metaProgressionMenu.BlocksMovement &&
                FirstRunTutorial.AllowsShortcut(metaProgressionMenu.TutorialCloseTarget))
            {
                ClearBufferedStep();
                metaProgressionMenu.CloseMenu();
                return true;
            }
        }
        return RequestStep(direction);
    }

    private bool RequestStep(Vector2Int direction)
    {
        if (tutorial != null && !tutorial.AllowsStep(direction)) return false;
        if(pursuitStatus!=null&&pursuitStatus.IsFrozen){ClearBufferedStep();return false;}
        if (rockShop != null && rockShop.IsOpen) { ClearBufferedStep(); return false; }
        if (!isActiveAndEnabled || Time.timeScale <= 0f ||
            (playerSystem != null && playerSystem.IsDead) ||
            (metaProgressionMenu != null && metaProgressionMenu.BlocksMovement))
        {
            ClearBufferedStep();
            return false;
        }
        if (!IsMoving) return TryMove(direction);
        if (inputBufferTime <= 0f) return false;

        // Keep only the latest intent: rapid input must never create a long auto-run.
        bufferedDirection = direction;
        // Match the movement tween's game clock. A real-time buffer could expire
        // before a slowed step finished, silently dropping the next command.
        bufferedAt = Time.time;
        return true;
    }

    private void ConsumeBufferedStep()
    {
        Vector2Int direction = bufferedDirection;
        bool isFresh = Time.time - bufferedAt <= inputBufferTime;
        ClearBufferedStep();
        if (direction != Vector2Int.zero && isFresh && isActiveAndEnabled && Time.timeScale > 0f)
            TryMove(direction);
    }

    private void ClearBufferedStep() => bufferedDirection = Vector2Int.zero;

    /// <summary>Starts a cardinal grid step only if the camera boundary and move budget allow it.</summary>
    public bool TryMove(Vector2Int direction)
    {
        if (tutorial != null && !tutorial.AllowsStep(direction)) return false;
        if(pursuitStatus!=null&&pursuitStatus.IsFrozen)return false;
        if(Time.timeScale<=0||waitingForItemChoice)return false;
        if (rockShop != null && rockShop.IsOpen) return false;
        if (playerSystem != null && playerSystem.IsDead) return false;
        if (metaProgressionMenu != null && metaProgressionMenu.BlocksMovement) return false;
        if (hub != null && hub.BlocksManualInput)
            return direction == Vector2Int.down && hub.RequestLaunch();
        if (playerSystem != null && (playerSystem.Phase == RunPhase.Starting || playerSystem.Phase == RunPhase.Finished ||
            (playerSystem.Phase == RunPhase.WaitingForStart && direction != Vector2Int.down))) return false;
        if (IsMoving || (direction != Vector2Int.up && direction != Vector2Int.down &&
            direction != Vector2Int.left && direction != Vector2Int.right)) return false;

        if (!WithinCameraBoundary(direction)) return false;
        // Rejected steps must not spend a move, rotate the drill, or dig a rock.
        movesBeforePayment=playerSystem!=null?playerSystem.CurrentMoves:0;
        freeRepeat=false;lastStepPaid=false;
        Vector3 requestedTarget=transform.position+new Vector3(direction.x*cellSize.x,direction.y*cellSize.y,0);
        if(rockSpawner==null||!rockSpawner.IsCellOpen(requestedTarget))
        {
            if(items!=null){if(!items.TryPayStep(requestedTarget,out lastStepPaid,out freeRepeat))return false;}
            else if(playerSystem!=null){if(!playerSystem.TrySpendMove())return false;lastStepPaid=!playerSystem.IsOverdriving;}
        }
        if (playerSystem != null) playerSystem.BeginRun();
        BeginStep(direction);
        return true;
    }

    private bool WithinCameraBoundary(Vector2Int direction)
    {
        if (direction != Vector2Int.up || !limitToCameraTop || boundsCamera == null) return true;
        Vector3 upperPoint = transform.position + Vector3.up * (cellSize.y + topBoundaryPadding);
        Vector3 viewport = boundsCamera.WorldToViewportPoint(upperPoint);
        return viewport.z > 0f && viewport.y <= 1f;
    }

    internal void PushFromTurret(Vector2Int direction)
    {
        if (turretPush != Vector2Int.zero || waitingForItemChoice) return;
        turretPush = direction;
        if (!IsMoving) ConsumeTurretPush();
    }

    private bool ConsumeTurretPush()
    {
        if (turretPush == Vector2Int.zero) return false;
        var direction = turretPush;
        turretPush = Vector2Int.zero;
        if (!isActiveAndEnabled || Time.timeScale <= 0f || playerSystem == null || !playerSystem.IsPlaying ||
            playerSystem.IsDead || !WithinCameraBoundary(direction) || rockSpawner == null)
            return false;
        Vector3 next = transform.position + (Vector3)Vector2.Scale(direction, cellSize);
        if (!rockSpawner.IsCellOpen(next)) return false;
        StopDash();
        ClearBufferedStep();
        movesBeforePayment = playerSystem.CurrentMoves;
        freeRepeat = lastStepPaid = false;
        BeginStep(direction);
        return true;
    }

    private static Vector2Int ReadKeyboardStep(bool held = false, Vector2Int preferred = default)
    {
        Vector2Int first = Vector2Int.zero;
        foreach (var binding in DirectionKeys)
        {
            bool pressed = held ? Input.GetKey(binding.Arrow) || Input.GetKey(binding.Letter)
                : Input.GetKeyDown(binding.Arrow) || Input.GetKeyDown(binding.Letter);
            if (!pressed) continue;
            if (!held || binding.Direction == preferred) return binding.Direction;
            if (first == Vector2Int.zero) first = binding.Direction;
        }
        return first;
    }

    private Vector2Int ReadSwipeStep()
    {
        bool activeFingerFound = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);

            if (activeFingerId < 0 && touch.phase == TouchPhase.Began)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId))
                    continue;
                activeFingerId = touch.fingerId;
                BeginSwipe(touch.position);
#if UNITY_EDITOR || UNITY_STANDALONE
                mouseSwipeActive = false;
#endif
            }

            if (touch.fingerId != activeFingerId)
                continue;
            activeFingerFound = true;

            if (touch.phase == TouchPhase.Canceled)
            {
                ResetSwipe();
                return Vector2Int.zero;
            }

            Vector2Int direction = ReadSwipePosition(touch.position);
            if (touch.phase == TouchPhase.Ended)
                ResetSwipe();
            return direction;
        }

        // A lost/canceled OS touch must not leave the next finger locked out.
        if (activeFingerId >= 0 && !activeFingerFound) ResetSwipe();

#if UNITY_EDITOR || UNITY_STANDALONE
        if (Input.touchCount == 0)
            return ReadMouseSwipeStep();
#endif

        return Vector2Int.zero;
    }

#if UNITY_EDITOR || UNITY_STANDALONE
    private Vector2Int ReadMouseSwipeStep()
    {
        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return Vector2Int.zero;
            mouseSwipeActive = true;
            BeginSwipe(Input.mousePosition);
        }

        if (!mouseSwipeActive)
            return Vector2Int.zero;

        bool released = Input.GetMouseButtonUp(0);
        if (!Input.GetMouseButton(0) && !released)
        {
            ResetSwipe();
            return Vector2Int.zero;
        }
        Vector2Int direction = ReadSwipePosition(Input.mousePosition);
        if (released) ResetSwipe();
        return direction;
    }
#endif

    private void BeginSwipe(Vector2 position)
    {
        swipeStart = position;
        swipeConsumed = false;
        swipeHold = Vector2Int.zero;
    }

    private Vector2Int ReadSwipePosition(Vector2 position)
    {
        if (swipeConsumed) return Vector2Int.zero;
        Vector2Int direction = GetSwipeDirection(position - swipeStart);
        if (direction != Vector2Int.zero)
        {
            swipeConsumed = true;
            swipeHold = direction;
            swipeRepeatAt = Time.unscaledTime + HoldDelay;
        }
        return direction;
    }

    private Vector2Int GetSwipeDirection(Vector2 screenDelta)
    {
        float referenceSize = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height));

        if (screenDelta.magnitude < minSwipeDistance * referenceSize)
            return Vector2Int.zero;

        if (Mathf.Abs(screenDelta.x) > Mathf.Abs(screenDelta.y))
            return screenDelta.x > 0f ? Vector2Int.right : Vector2Int.left;

        return screenDelta.y > 0f ? Vector2Int.up : Vector2Int.down;
    }

    private void BeginStep(Vector2Int direction, bool forced = false)
    {
        if (!forced) activatedPanels.Clear();
        stepStart = transform.position;
        stepTarget = stepStart + new Vector3(
            direction.x * cellSize.x,
            direction.y * cellSize.y,
            0f);
        transform.rotation = Quaternion.Euler(0f, 0f, GetRotationForDirection(direction));
        automaticStep = forced;
        isMoving=true;
        if(forced){lastStepPaid=false;freeRepeat=false;movesBeforePayment=playerSystem!=null?playerSystem.CurrentMoves:0;}
        int damage=playerSystem!=null?playerSystem.DrillDamage:1;
        if(items==null&&rockSpawner!=null&&playerSystem!=null&&rockSpawner.GetRockHealthAt(stepTarget)>0)damage=playerSystem.ConsumeAttackDamage();
        bool boost = playerSystem != null && playerSystem.IsOverdriving;
        bool breakThrough = boost || (forced && piercingDash);
        bool pristine = !forced && !boost && rockSpawner != null &&
            rockSpawner.TryCaptureRock(stepTarget, out var before) && before.Pristine;
        RockHitResult hit = items!=null?items.Attack(stepTarget,direction,forced,movesBeforePayment,freeRepeat,breakThrough):
            rockSpawner != null?rockSpawner.HitRockAt(stepTarget,damage,false,direction,breakThrough):default;
        if (!forced && !boost && hit.HadRock && playerSystem != null)
            playerSystem.RecordDrillStrike(hit.Destroyed, pristine);
        if (hit.ExcessDamage > 0) supers?.CarryDamage(stepTarget, direction, hit.ExcessDamage);
        stepDrilledRock = hit.Destroyed;
        stepHitRock = hit.HadRock;
        stepBlocked = !hit.CanEnter;
        lastTravelDirection=stepBlocked?Vector2Int.zero:direction;
        if(!stepBlocked)lastTravelAt=Time.time;
        isMoving = true;
        if (stepBlocked)
        {
            if(items!=null&&items.Has(4)&&rockSpawner!=null&&rockSpawner.TryCaptureRock(stepTarget,out var rock)&&items.CanRepeat(rock))
            {
                hydroTarget=rock;
                hydroDirection=direction;
            }
            if(items!=null&&items.Has(14))items.ShowItemEffect(14,stepStart,direction);
            dashStepsRemaining = 0;
            ClearBufferedStep();
            PlayReboundAnimation();
        }
        else
        {
            if(items!=null&&items.Has(23))items.ShowItemEffect(23,stepStart,direction);
            PlayStepAnimation();
        }
        StepStarted?.Invoke(stepHitRock);
    }

    private void PlayReboundAnimation()
    {
        moveSequence?.Kill();
        visualRoot.localScale = baseVisualScale;
        Vector3 impact = Vector3.Lerp(stepStart, stepTarget, 0.45f);
        moveSequence = DOTween.Sequence();
        float duration=reboundDuration*(items!=null?1-items.Amount(14):1);
        moveSequence.Append(transform.DOMove(impact, duration * 0.35f).SetEase(Ease.OutQuad));
        moveSequence.Append(transform.DOMove(stepStart, duration * 0.65f).SetEase(Ease.OutBack));
        moveSequence.OnComplete(CompleteStep);
        RefreshPursuitStatus();
    }

    private void PlayStepAnimation()
    {
        moveSequence?.Kill();
        visualRoot.localScale = baseVisualScale;

        float regularDuration = playerSystem != null
            ? Mathf.Max(0.01f, 1f / Mathf.Max(0.1f, playerSystem.MovementSpeedWithoutPursuit))
            : Mathf.Max(0.01f, stepDuration);
        float duration=automaticStep?Mathf.Min(dashStepDuration,regularDuration):regularDuration;
        Vector3 stretchedScale = new(
            baseVisualScale.x * (1f - stretchAmount * 0.5f),
            baseVisualScale.y,
            baseVisualScale.z);
        Vector3 squashedScale = new(
            baseVisualScale.x,
            baseVisualScale.y * (1f - squashAmount),
            baseVisualScale.z);

        moveSequence = DOTween.Sequence();
        moveSequence.Append(transform.DOMove(stepTarget, duration).SetEase(Ease.InOutSine));

        // Stretch through the step, then squash on landing.
        moveSequence.Insert(0f,
            visualRoot.DOScale(squashedScale, duration * 0.12f).SetEase(Ease.OutQuad));
        moveSequence.Insert(duration * 0.12f,
            visualRoot.DOScale(stretchedScale, duration * 0.18f).SetEase(Ease.OutQuad));
        moveSequence.Insert(duration * 0.30f,
            visualRoot.DOScale(baseVisualScale, duration * 0.20f).SetEase(Ease.InOutSine));
        moveSequence.Insert(duration * 0.78f,
            visualRoot.DOScale(squashedScale, duration * 0.10f).SetEase(Ease.InQuad));
        moveSequence.Insert(duration * 0.88f,
            visualRoot.DOScale(baseVisualScale, duration * 0.12f).SetEase(Ease.OutQuad));

        moveSequence.OnComplete(CompleteStep);
        RefreshPursuitStatus();
    }

    public void RefreshPursuitStatus()
    {
        if(pursuitStatus==null)pursuitStatus=GetComponent<PlayerPursuitStatus>();
        if(moveSequence==null||!moveSequence.IsActive())return;
        moveSequence.timeScale=stepBlocked?1:pursuitStatus!=null?pursuitStatus.SpeedMultiplier:1;
        if(pursuitStatus!=null&&pursuitStatus.IsFrozen)moveSequence.Pause();
        else if(playerSystem==null||!playerSystem.IsDead)moveSequence.Play();
    }

    private void CompleteStep()
    {
        bool blocked = stepBlocked;
        transform.position = blocked ? stepStart : stepTarget;
        visualRoot.localScale = baseVisualScale;
        moveSequence = null;
        isMoving = false;
        stepBlocked = false;
        if(!blocked)
        {
            float interval=Time.time-lastCompletedAt;
            if(interval>.001f&&interval<2f)
            {
                float measured=Mathf.Clamp(1/interval,.1f,30);
                observedStepRate=observedStepRate>0?Mathf.Lerp(observedStepRate,measured,.5f):measured;
            }
            else if(interval>=2f)observedStepRate=0;
            lastCompletedAt=lastTravelAt=Time.time;
        }
        if (playerSystem != null) playerSystem.CompleteRunStart();
        if (blocked)
        {
            StopDash();
            ClearBufferedStep();
            bool repeat=Tethered;
            hydroTarget=default;
            if (ConsumeTurretPush()) return;
            if(repeat && isActiveAndEnabled && playerSystem!=null && playerSystem.IsPlaying && TryMove(hydroDirection))return;
            itemDraft?.TryOpenPending();
            return;
        }
        StepCompleted?.Invoke(stepStart, stepTarget, stepDrilledRock);
        items?.SuccessfulStep(lastStepPaid);
        if (!isActiveAndEnabled || (playerSystem != null && playerSystem.IsDead))
        {
            StopDash();
            return;
        }

        playerSystem?.RefreshCompletedStepDepth(stepStart,stepTarget);
        if (supers != null && supers.RicochetInFlight)
        {
            waitingForRicochet = true;
            return;
        }
        FinishStepActions();
    }
    private void FinishStepActions()
    {
        if(itemDraft!=null&&itemDraft.TryOpenPending()){waitingForItemChoice=true;return;}
        StartPendingKatokSpin();
        ContinueAfterStep();
    }
    public void ResumeAfterItemChoice()
    {if(!waitingForItemChoice)return;waitingForItemChoice=false;StartPendingKatokSpin();ContinueAfterStep();}
    private void StartPendingKatokSpin()
    {
        var bonuses=TrailFollower!=null?TrailFollower.RunBonuses:null;
        if(bonuses!=null&&bonuses.isActiveAndEnabled)bonuses.TryBeginPendingSpin();
    }
    private void ContinueAfterStep()
    {
        if (ConsumeTurretPush()) return;
        // Panels remain reusable, but each can activate only once per input chain.
        // Bound chains too, so a generated ring of panels cannot trap the player.
        if (rockSpawner != null && activatedPanels.Count < 8 && !activatedPanels.Contains(transform.position) &&
            rockSpawner.TryGetDashDirectionAt(transform.position, out Vector2Int panelDirection))
        {
            activatedPanels.Add(transform.position);
            playerSystem?.ObserveDiary(DiaryEntryId.PilotPanels);
            var kind=items!=null&&items.Pilot!=null?items.Pilot.Panel:PilotDefinition.PanelKind.Dash;
            if(kind==PilotDefinition.PanelKind.Dash)
            {
                dashDirection = panelDirection; dashStepsRemaining = 3; piercingDash=false; items?.BeginDash();
            }
            else if(kind==PilotDefinition.PanelKind.Charge)
            {
                pilotCharge++;
                if(pilotCharge>=3)
                {
                    pilotCharge=0; dashDirection=lastTravelDirection==Vector2Int.zero?Vector2Int.down:lastTravelDirection;
                    dashStepsRemaining=5; piercingDash=true; items?.BeginDash();
                }
            }
            else items?.GroundExplosion(transform.position,2);
        }
        if (dashStepsRemaining > 0)
        {
            dashStepsRemaining--;
            BeginStep(dashDirection, true);
            return;
        }
        StopDash();
        ConsumeBufferedStep();
    }

    private void StopDash()
    {
        dashStepsRemaining = 0;
        piercingDash = false;
        automaticStep = false;
        activatedPanels.Clear();
    }

    private void CancelActiveStep()
    {
        hydroTarget=default;
        turretPush=Vector2Int.zero;
        if (moveSequence != null && moveSequence.IsActive())
            moveSequence.Kill();
        moveSequence = null;
        isMoving = false;
        waitingForRicochet = false;
        stepBlocked = false;
        StopDash();
        if (visualRoot != null)
            visualRoot.localScale = baseVisualScale;
    }

    private void OnDisable()
    {
        CancelActiveStep();
        pilotCharge = 0;
        ResetInput();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) ResetInput();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) ResetInput();
    }

    private static float GetRotationForDirection(Vector2Int direction)
    {
        if (direction == Vector2Int.left)
            return -90f;
        if (direction == Vector2Int.right)
            return 90f;
        if (direction == Vector2Int.up)
            return 180f;

        // The drill's original orientation points down.
        return 0f;
    }

    private void ResetSwipe()
    {
        activeFingerId = -1;
        swipeConsumed = false;
        swipeHold = Vector2Int.zero;
#if UNITY_EDITOR || UNITY_STANDALONE
        mouseSwipeActive = false;
#endif
    }

    private void ResetInput()
    {
        ResetSwipe();
        keyboardHold = screenHold = Vector2Int.zero;
        ClearBufferedStep();
    }
    private int discardedInputFrame=-1;
    public void DiscardInput(){discardedInputFrame=Time.frameCount;ResetInput();}

    private void OnValidate()
    {
        cellSize.x = Mathf.Max(0.0001f, Mathf.Abs(cellSize.x));
        cellSize.y = Mathf.Max(0.0001f, Mathf.Abs(cellSize.y));
        stepDuration = Mathf.Max(0.01f, stepDuration);
        inputBufferTime = Mathf.Max(0f, inputBufferTime);
        dashStepDuration = Mathf.Max(0.01f, dashStepDuration);
        reboundDuration = Mathf.Max(0.04f, reboundDuration);
        topBoundaryPadding = Mathf.Max(0f, topBoundaryPadding);
        minSwipeDistance = Mathf.Clamp(minSwipeDistance, 0.01f, 0.3f);
        stretchAmount = Mathf.Clamp(stretchAmount, 0f, 0.35f);
        squashAmount = Mathf.Clamp(squashAmount, 0f, 0.35f);
    }

}
