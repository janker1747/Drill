using UnityEngine;
using Transmission = FirstRunTutorialView.Transmission;

/// <summary>Guides the first descent and the preparation for another run.</summary>
[DisallowMultipleComponent]
public sealed class FirstRunTutorial : MonoBehaviour
{
    private enum Stage
    {
        Inactive, Launch, Departure, Movement, EncounterPlacement, EncounterPractice, FreeRun, Return, Dock, PracticeDescent
    }
    private enum GameplayCue { None, Stage, BasicRock, Rocket, Context, MoveRock }
    private const float CueSeconds=3f, RocketSlowSeconds=1f, DeferredDraftSeconds=5f;
    private const float RocketSlowScale=.45f;
    private const int BasicRockMask=(1<<1)|(1<<2)|(1<<3)|(1<<9);
    private static FirstRunTutorial inputOwner;
    [SerializeField] private FirstRunTutorialView view;
    // Kept for compatibility with existing scene bindings.
    [SerializeField] private Sprite pursuerIllustration, rocketIllustration, beaconIllustration, otherMineIllustration, batteryIllustration;
    private PlayerSystem player;
    private PlayerMovement movement;
    private RunPauseController pause;
    private RockGridSpawner grid;
    private RunEncounterDirector encounters;
    private RockEconomy economy;
    private ChazerController chaser;
    private KatokRunBonuses katok;
    private KatokProximityIndicator pursuitHud;
    private HubView hub;
    private UIPlayer hud;
    private MetaProgressionMenu workshop;
    private RockShopView shop;
    private HubRockSelector scanSelection;
    private DeferredWorkstationArt workstationArt;
    private GameAudio audioFeedback;
    private EnergyBatteryPowerup battery;
    private RunItemDraft draft;
    private Sprite drillIcon;
    private bool struckRock;
    private Stage stage;
    private int brokenRocks;
    private int contextLesson;
    private float nextAttempt;
    private float deferredDraftAt;
    private bool triedFork;
    private float forkDeadline;
    private int focusedRockType;
    private Vector2Int focusedRock;
    private Vector3 rocketTarget;
    private GameplayCue cue;
    private bool canLeaveDock;
    private bool dockLessonFinished;
    private bool watchMoveRock, moveRockCuePending, restoreDeferredDraft;
    private bool reviewWorkshop, reviewShop, reviewScanner;
    private string installedUpgrade;
    private Stage cueStage,lastStageCue;
    private float cueTime,slowTime,tipDelay;
    private bool active, encounterFinished, pursuitLessonShown;
    public bool IsActive => active;
    internal bool IsFirstDescentInProgress => active && stage >= Stage.Departure && stage <= Stage.FreeRun;
    internal bool DefersStarterDraft => active && stage == Stage.Launch;

    internal static FirstRunTutorial InputLesson => inputOwner != null && inputOwner.LoadingWindow != null &&
        inputOwner.pause.Reasons == RunPauseReason.None ? inputOwner : null;
    internal DeferredWorkstationArt LoadingWindow =>
        workstationArt != null && workstationArt.IsShowing ? workstationArt : null;
    internal RectTransform InputTarget => LoadingWindow == null && stage == Stage.Launch ? view.ControlTarget : null;

    internal bool AcceptsPointer(Transform hit)
    {
        if (LoadingWindow != null) return LoadingWindow.ContainsControl(hit);
        var target = InputTarget;
        if (target != null) return hit.IsChildOf(target);
        return false;
    }

    internal static bool AllowsShortcut(RectTransform control) =>
        InputLesson == null || (control != null && InputLesson.InputTarget == control);

    internal static bool AllowsLaunch => !PauseSettingsMenu.IsShowing &&
        (inputOwner == null || inputOwner.stage == Stage.Launch ||
        (inputOwner.stage == Stage.Dock && inputOwner.canLeaveDock));
    internal static bool IsGuidingDock => inputOwner != null && inputOwner.stage == Stage.Dock;
    internal static void ShowInstalledUpgrade(PlayerUpgradeStat stat, float before, float after)
    {
        if (!IsGuidingDock) return;
        var result = WorkshopUpgradePresentation.DescribeInstallation(stat, before, after);
        inputOwner.installedUpgrade = result + DrillLanguage.Choose(". Закрой мастерскую.", ". Close the workshop.");
    }

    internal bool AllowsStep(Vector2Int direction)
    {
        if (!active || stage >= Stage.Return) return true;
        if (stage == Stage.Launch) return direction == Vector2Int.down;
        return stage >= Stage.Movement && stage <= Stage.FreeRun;
    }

    private void Awake()
    {
        player=GetComponent<PlayerSystem>(); movement=GetComponent<PlayerMovement>(); pause=GetComponent<RunPauseController>();
        grid=FindFirstObjectByType<RockGridSpawner>(); encounters=grid!=null?grid.GetComponent<RunEncounterDirector>():null;
        economy=FindFirstObjectByType<RockEconomy>(); chaser=FindFirstObjectByType<ChazerController>();
        katok=chaser!=null?chaser.GetComponent<KatokRunBonuses>():null;
        pursuitHud=FindFirstObjectByType<KatokProximityIndicator>(FindObjectsInactive.Include);
        hub=FindFirstObjectByType<HubView>(FindObjectsInactive.Include);
        hud=FindFirstObjectByType<UIPlayer>(FindObjectsInactive.Include);
        workshop=FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);
        shop=FindFirstObjectByType<RockShopView>(FindObjectsInactive.Include);
        scanSelection=FindFirstObjectByType<HubRockSelector>(FindObjectsInactive.Include);
        workstationArt=FindFirstObjectByType<DeferredWorkstationArt>(FindObjectsInactive.Include);
        audioFeedback=FindFirstObjectByType<GameAudio>();
        battery=GetComponent<EnergyBatteryPowerup>();
        draft=GetComponent<RunItemDraft>();
        drillIcon=transform.Find("Drill")?.GetComponent<SpriteRenderer>()?.sprite;
    }
    private void OnEnable()
    {
        if(player!=null){player.RunPhaseChanged+=OnPhase;player.Died+=OnDeath;}
        if(movement!=null){movement.StepStarted+=OnStepStarted;}
        if(grid!=null)grid.RockDestroyed+=OnRock;
        if(grid!=null)grid.TunnelEntered+=OnTunnel;
        if(encounters!=null){encounters.TutorialEncounterFinished+=OnEncounterFinished;encounters.EncounterStarted+=OnEncounterStarted;}
        if(battery!=null)battery.Collected+=OnBattery;
        DrillLanguage.Changed+=OnLanguageChanged;
    }
    private void Start()
    {
        if(view==null||player==null||movement==null||pause==null||encounters==null||economy?.Progression==null||economy.Progression.TutorialCompleted)return;
        economy.Progression.ResumeFirstRunTutorial();
        BeginLesson();
    }

    private void BeginLesson()
    {
        active=true;inputOwner=this;
        if(economy.Progression.TutorialAfterFirstRun)
        {
            stage=Stage.Dock;
            reviewWorkshop = reviewShop = reviewScanner = economy.Progression.IsTutorialReplay;
        }
        else
        {
            if(encounters!=null)encounters.SetTutorialMode(true);
            if(chaser!=null)chaser.TutorialHeld=true;
            stage=Stage.Launch;
        }
    }
    internal void SkipFromSettings()
    {
        if(!active)return;
        // The first launch deferred its pick. Skipping in the mine must not forfeit that pick.
        restoreDeferredDraft = IsFirstDescentInProgress;
        economy.Progression.SkipTutorial();
        watchMoveRock = moveRockCuePending = false;
        Release(false);
    }
    internal void ReplayFromSettings()
    {
        if(active || !player.CanUpgrade || view==null || encounters==null || economy?.Progression==null)return;
        economy.Progression.ReplayTutorial();
        struckRock = encounterFinished = pursuitLessonShown = triedFork = false;
        restoreDeferredDraft = moveRockCuePending = false;
        brokenRocks = 0;
        nextAttempt = 0;
        lastStageCue = Stage.Inactive;
        installedUpgrade = null;
        BeginLesson();
    }
    private void OnDisable()
    {
        if(player!=null){player.RunPhaseChanged-=OnPhase;player.Died-=OnDeath;}
        if(movement!=null){movement.StepStarted-=OnStepStarted;}
        if(grid!=null)grid.RockDestroyed-=OnRock;
        if(grid!=null)grid.TunnelEntered-=OnTunnel;
        if(encounters!=null){encounters.TutorialEncounterFinished-=OnEncounterFinished;encounters.EncounterStarted-=OnEncounterStarted;}
        if(battery!=null)battery.Collected-=OnBattery;
        DrillLanguage.Changed-=OnLanguageChanged;
        Release(false);
    }
    private void OnLanguageChanged()
    {
        if(view==null||!view.Visible)return;
        if(stage==Stage.Dock)UpdateDockLesson();
        else Render();
    }
    private void OnPhase(RunPhase phase)
    {
        if(phase==RunPhase.Starting)
            watchMoveRock=economy?.Progression is { PendingMoveRockDemo: true, TutorialRocksEnabled: true };
        if(active&&stage==Stage.Launch&&phase==RunPhase.Starting){stage=Stage.Departure;view.Hide();}
        else if(phase==RunPhase.Starting&&stage==Stage.Dock)
        {
            if(dockLessonFinished)Release(true);
            else
            {
                stage=Stage.PracticeDescent;
                view.Hide();
            }
        }
    }
    private void OnDeath()
    {
        EndGameplayCue();
        if(!IsFirstDescentInProgress&&stage!=Stage.PracticeDescent)return;
        ResumeWorld(); stage=Stage.Return;
        view.Hide();
    }
    private void OnStepStarted(bool hitRock)
    {
        if(!active || stage!=Stage.Movement)return;
        view.ClearGesture();
        if(hitRock)struckRock=true;
    }
    private void OnRock(RockDestroyedInfo info)
    {
        if(active&&!info.Secondary&&(stage==Stage.Movement||stage==Stage.Departure))brokenRocks++;
        if (watchMoveRock && info.TypeId == RockProgression.TutorialRockId && !info.Secondary)
        {
            watchMoveRock=false;
            moveRockCuePending=true;
        }
    }
    private void OnEncounterFinished(int index,bool completed)
    {if(active&&stage==Stage.EncounterPractice&&index==0){encounterFinished=true;EndGameplayCue();}}
    private void OnEncounterStarted(int index)
    {
        if(index>0)ShowContext(index);
    }
    private void OnBattery() => ShowContext(4);
    private void OnTunnel() => ShowContext(6);
    private void ShowContext(int lesson)
    {
        var profile=economy?.Progression;
        if(view==null||profile==null||!profile.TutorialRocksEnabled||profile.HasFieldLesson(lesson)||cue==GameplayCue.Rocket)return;
        contextLesson=lesson;
        BeginGameplayCue(GameplayCue.Context);
        profile.MarkFieldLesson(lesson);
    }
    private void Update()
    {
        if(view==null||player==null||pause==null||(!active&&economy?.Progression==null))return;
        bool inMine=player.IsPlaying&&!player.IsHubLaunching&&!player.IsDead;
        var reasons=pause.Reasons;
        view.SetItemChoiceOpen((reasons&RunPauseReason.ItemChoice)!=0);
        // The radio sorts above the settings monitor, so retract it while the menu owns input.
        if(PauseSettingsMenu.IsShowing)
        {
            if(view.Visible)view.Hide();
            return;
        }
        if((reasons&(RunPauseReason.ItemChoice|RunPauseReason.Menu))!=RunPauseReason.None)return;
        if(inMine&&(reasons!=RunPauseReason.None||Time.timeScale<=0))
        {
            if(view.Visible)view.Hide();
            return;
        }
        if(active)AdvanceTutorial();
        if(inMine)
        {
            if(restoreDeferredDraft)
            {
                restoreDeferredDraft=false;
                draft?.AwardDeferredStarterIfNeeded();
            }
            UpdateGameplayCue();
            return;
        }
        if(cue!=GameplayCue.None)EndGameplayCue();
        if(stage==Stage.Dock)UpdateDockLesson();
        else if((stage==Stage.Launch||stage==Stage.Return)&&!view.Visible)Render();
    }
    private void AdvanceTutorial()
    {
        if(stage==Stage.Departure&&player.IsPlaying&&!player.IsHubLaunching){stage=Stage.Movement;return;}
        if(stage==Stage.Movement&&brokenRocks>0)
        {
            EndGameplayCue();
            audioFeedback?.PlayTutorialSuccess();
            if(chaser!=null)chaser.TutorialHeld=false;
            stage=Stage.EncounterPlacement;
            forkDeadline=Time.time+2f;
        }
        if(stage==Stage.EncounterPlacement && !movement.IsMoving && Time.time>=nextAttempt)
        {
            nextAttempt=Time.time+.2f;
            if(encounters.TryStartTutorialEncounter(0)){stage=Stage.EncounterPractice;triedFork=true;}
        }
        if((stage==Stage.EncounterPlacement && Time.time>=forkDeadline) ||
            (stage==Stage.EncounterPractice && encounterFinished))
        {
            EndGameplayCue();
            stage=Stage.FreeRun;
            deferredDraftAt=Time.time+DeferredDraftSeconds;
            ResumeWorld();
            if(triedFork)encounters.MarkForkIntroduced();
        }
        if(stage==Stage.FreeRun&&Time.time>=deferredDraftAt)
        {
            deferredDraftAt=float.PositiveInfinity;
            draft?.AwardDeferredStarterIfNeeded();
        }
    }
    private void UpdateDockLesson()
    {
        canLeaveDock = dockLessonFinished = false;
        if (LoadingWindow != null || (workshop != null && workshop.IsTransitioning))
        {
            if (view.Visible) view.Hide();
            return;
        }

        var profile = economy.Progression;
        if (profile.IsTutorialReplay)
        {
            ReviewDock();
            return;
        }
        var upgrade = AffordableTrainingUpgrade(profile);
        if (workshop != null && workshop.IsOpen)
        {
            GuideWorkshop(profile, upgrade);
            return;
        }

        var rock = shop != null ? shop.TutorialOffer(true) : null;
        var artifact = shop != null ? shop.TutorialOffer(false) : null;
        bool needsRock = rock != null && !profile.IsOwned(rock.Rock);
        bool needsArtifact = artifact != null && !profile.IsArtifactOwned(artifact.Artifact.Id);
        bool needsScan = rock != null && !needsRock && scanSelection != null && hub != null &&
            profile.FindScanSlot(rock.Rock.TypeId) < 0;
        var offer = needsRock && profile.Balance >= rock.Rock.UnlockPrice ? rock
            : needsArtifact && profile.Balance >= artifact.Artifact.UnlockPrice ? artifact : null;

        if (shop != null && shop.IsOpen)
        {
            GuideShop(offer, needsRock || needsArtifact);
            return;
        }
        if (scanSelection != null && scanSelection.IsOpen)
        {
            GuideScan(needsScan ? rock.Rock : null);
            return;
        }
        if (upgrade != null)
            DockRadio("В мастерской жетоны улучшают бур навсегда.",
                "Spend tokens on permanent workshop upgrades.", workshop.TutorialOpenTarget);
        else if (offer != null)
            DockRadio("За монеты в магазине открывают породы и артефакты.",
                "Shop for rocks and artifacts with coins.", shop.TutorialOpenTarget);
        else if (needsScan)
            DockRadio("Открой ячейку сканера. Здесь выбирают породы для шахты.",
                "Open a scanner slot to pick rocks for the mine.", hub.TutorialScanTarget);
        else
        {
            canLeaveDock = true;
            dockLessonFinished = !needsRock && !needsArtifact &&
                (profile.TutorialWorkshopFinished || workshop == null || player.UpgradeCatalog == null);
            if (dockLessonFinished)
                DockRadio("Бур готов. Испытай его в новом спуске!",
                    "Ready! Try your new setup in the mine.", hub?.TutorialLaunchTarget);
            else if (needsRock || needsArtifact)
                DockRadio("Спустись за монетами. Потом закончим покупки.",
                    "Drill for coins to finish shopping.", hub?.TutorialLaunchTarget);
            else
                DockRadio("Доберись до жетона на шкале глубины.",
                    "Reach the next token on the depth gauge.", hub?.TutorialLaunchTarget);
        }
    }

    // Reviewing a late-game save should never require spending or replacing the current loadout.
    private void ReviewDock()
    {
        if (workshop != null && workshop.IsOpen)
        {
            reviewWorkshop=false;
            DockRadio("Жетоны улучшают бур навсегда. Закрой мастерскую.",
                "Tokens buy permanent upgrades. Close the workshop.", workshop.TutorialCloseTarget, true);
        }
        else if (shop != null && shop.IsOpen)
        {
            reviewShop=false;
            DockRadio("За монеты открывай породы и артефакты. Закрой магазин.",
                "Coins unlock rocks and artifacts. Close the shop.", shop.TutorialCloseTarget, true);
        }
        else if (scanSelection != null && scanSelection.IsOpen)
        {
            reviewScanner=false;
            DockRadio("Выбранные породы появятся в шахте. Закрой ячейку.",
                "Scanned rocks can appear in the mine. Close the slot.", scanSelection.TutorialCloseTarget, true);
        }
        else if (reviewWorkshop && workshop != null)
            DockRadio("Открой мастерскую бура.", "Open the workshop.", workshop.TutorialOpenTarget);
        else if (reviewShop && shop != null)
            DockRadio("Проверь ассортимент магазина.", "Check the shop.", shop.TutorialOpenTarget);
        else if (reviewScanner && scanSelection != null && hub != null)
            DockRadio("Загляни в ячейку сканера.", "Check a scanner slot.", hub.TutorialScanTarget);
        else
        {
            canLeaveDock = dockLessonFinished = true;
            DockRadio("Всё готово. Начинай спуск!", "Ready for another descent!", hub?.TutorialLaunchTarget);
        }
    }

    private PlayerUpgradeCatalog.Entry AffordableTrainingUpgrade(RockProgression profile)
    {
        var catalog = player.UpgradeCatalog;
        if (workshop == null || profile.TutorialWorkshopFinished || catalog == null) return null;
        var selected = workshop.TutorialPresentation?.Selected ?? PlayerUpgradeStat.Moves;
        var selectedEntry = catalog.Find(selected);
        if (CanAffordTrainingUpgrade(profile, selectedEntry)) return selectedEntry;
        for (int i = 0; i < catalog.Count; i++)
        {
            var entry = catalog.Get(i);
            if (CanAffordTrainingUpgrade(profile, entry)) return entry;
        }
        return null;
    }

    private bool CanAffordTrainingUpgrade(RockProgression profile, PlayerUpgradeCatalog.Entry entry) =>
        entry != null && player.CanBuyUpgrade(entry) && profile.DepthTokenBalance >= profile.DepthTokenUpgradePrice(entry.stat);

    private void GuideWorkshop(RockProgression profile, PlayerUpgradeCatalog.Entry upgrade)
    {
        if (profile.TutorialWorkshopFinished)
            view.ShowRadio(installedUpgrade ?? DrillLanguage.Choose("Улучшения сохранены. Закрой мастерскую.",
                "Upgrades saved. Close the workshop."), drillIcon, false, workshop.TutorialCloseTarget, true, Transmission.Success);
        else if (upgrade == null)
            DockRadio("Следующий жетон отмечен на шкале глубины.",
                "Find the next token on the depth gauge.", workshop.TutorialCloseTarget, true);
        else if (workshop.TutorialPresentation is { } presentation && presentation.Selected != upgrade.stat)
        {
            RectTransform target = null;
            foreach (var option in presentation.Selectors)
                if (option.stat == upgrade.stat) { target = option.button.transform as RectTransform; break; }
            DockRadio("Выбери доступное улучшение.", "Select an upgrade you can afford.", target, true);
        }
        else
            DockRadio("Сравни значения и нажми «Улучшить».",
                "Compare the values and press Upgrade.",
                workshop.TutorialPurchaseButton?.transform as RectTransform, true);
    }

    private void GuideShop(ShopItemCard offer, bool purchasesRemain)
    {
        if (offer == null)
        {
            if (purchasesRemain)
                DockRadio("Не хватает монет. Пока закрой магазин.",
                    "You need more coins. Close the shop for now.", shop.TutorialCloseTarget, true);
            else
                DockRadio("Покупки сохранены. Закрой магазин.",
                    "Purchases saved. Close the shop.", shop.TutorialCloseTarget, true);
            return;
        }
        if (shop.IsResearchTab != offer.IsRock)
        {
            if (offer.IsRock)
                DockRadio("Открой вкладку пород.", "Open the Rocks tab.", shop.TutorialTabTarget(true), true);
            else DockRadio("Перейди на вкладку артефактов.", "Open the Artifacts tab.", shop.TutorialTabTarget(false), true);
        }
        else if (shop.Selected != offer)
        {
            string name = offer.IsRock ? offer.Rock.DisplayName : offer.Artifact.DisplayName;
            DockRadio($"Выбери «{name}».", $"Select {name}.", offer.Button.transform as RectTransform, true);
        }
        else if (offer.IsRock)
            DockRadio("Исследуй породу для сканера.",
                "Research this rock for your scanner.", shop.TutorialPurchaseTarget, true);
        else
            DockRadio("Открой артефакт, чтобы он выпадал в шахте.",
                "Unlock this artifact to find it in the mine.", shop.TutorialPurchaseTarget, true);
    }

    private void GuideScan(RockTypeDefinition rock)
    {
        if (rock != null && scanSelection.SelectedSlot < economy.Progression.UnlockedScanSlots)
        {
            foreach (var option in scanSelection.Options)
            {
                if (option.Type.TypeId != rock.TypeId) continue;
                DockRadio($"Выбери «{rock.DisplayName}» для следующего спуска.",
                    $"Pick {rock.DisplayName} for your next descent.", option.Button.transform as RectTransform, true);
                return;
            }
        }
        DockRadio("Закрой ячейку сканера.", "Close the scanner slot.", scanSelection.TutorialCloseTarget, true);
    }

    private void DockRadio(string ru, string en, RectTransform target, bool footer = false) =>
        view.ShowRadio(DrillLanguage.Choose(ru, en), drillIcon, false, target, footer);
    private void UpdateGameplayCue()
    {
        Stage current=stage;
        if(cue==GameplayCue.Stage&&cueStage!=current)EndGameplayCue();
        if(cue!=GameplayCue.None)
        {
            cueTime-=Time.unscaledDeltaTime;
            if(slowTime>0)
            {
                slowTime-=Time.unscaledDeltaTime;
                if(slowTime<=0)pause.SetTutorialSlowdown();
            }
            if(cueTime<=0)EndGameplayCue();
        }

        var progression=economy?.Progression;
        if(progression!=null&&progression.TutorialRocksEnabled&&!progression.RocketTutorialSeen&&katok!=null&&
            katok.TryGetVisibleRocketTarget(out var aim)&&view.CanFocus(aim))
        {
            rocketTarget=aim;
            BeginGameplayCue(GameplayCue.Rocket);
            progression.MarkRocketTutorialSeen();
            return;
        }
        if(moveRockCuePending && cue!=GameplayCue.Rocket)
        {
            moveRockCuePending=false;
            BeginGameplayCue(GameplayCue.MoveRock);
        }

        if(active&&(cue==GameplayCue.None||cue==GameplayCue.Stage)&&current!=lastStageCue&&
            ((current==Stage.Movement&&struckRock)||current==Stage.EncounterPractice))
        {
            lastStageCue=cueStage=current;
            BeginGameplayCue(GameplayCue.Stage);
        }
        if(cue==GameplayCue.None&&(current==Stage.FreeRun||current==Stage.EncounterPractice||!active))
        {
            tipDelay=Mathf.Max(0,tipDelay-Time.unscaledDeltaTime);
            if(active&&!pursuitLessonShown&&chaser!=null&&chaser.IsChasing&&pursuitHud?.TutorialDistanceTarget!=null&&pursuitHud.TutorialDistanceTarget.gameObject.activeInHierarchy)
            {
                pursuitLessonShown=true;
                ShowContext(5);
            }
            else if(current!=Stage.EncounterPractice && player.DrillCombo>=5 &&
                    progression!=null && progression.TutorialRocksEnabled && !progression.HasFieldLesson(7))
                ShowContext(7);
            else if(tipDelay<=0 && TryShowBasicRock())tipDelay=5f;
        }
        if(cue==GameplayCue.None)return;
        if(!view.Visible)Render();
        UpdateWorldFocus();
    }
    private bool TryShowBasicRock()
    {
        var progression=economy?.Progression;
        if(grid==null||progression==null||!progression.TutorialRocksEnabled)return false;
        int unseen=BasicRockMask&~progression.TutorialRocksSeen;
        if(unseen==0)return false;
        var origin=grid.CellAt(player.transform.position);
        int nearestDistance=4;
        Vector2Int nearestCell=default;
        int nearestType=0;
        for(int y=-3;y<=0;y++)
        for(int x=-3;x<=3;x++)
        {
            int distance=Mathf.Abs(x)-y;
            if(distance==0||distance>=nearestDistance)continue;
            var cell=origin+new Vector2Int(x,y);
            int type=grid.VisibleRockTypeAt(cell);
            if((uint)type>=32||(unseen&(1<<type))==0||!view.CanFocus(grid.WorldAt(cell)))continue;
            nearestDistance=distance;
            nearestCell=cell;
            nearestType=type;
        }
        if(nearestType==0)return false;
        focusedRock=nearestCell;
        focusedRockType=nearestType;
        BeginGameplayCue(GameplayCue.BasicRock);
        progression.MarkTutorialRockSeen(nearestType);
        return true;
    }
    private void BeginGameplayCue(GameplayCue next)
    {
        cue=next;
        cueTime=CueSeconds;
        slowTime=next==GameplayCue.Rocket?RocketSlowSeconds:0;
        pause.SetTutorialSlowdown(next==GameplayCue.Rocket?RocketSlowScale:1f);
        Render();
        UpdateWorldFocus();
    }
    private void EndGameplayCue()
    {
        if(cue==GameplayCue.None)return;
        cue=GameplayCue.None;
        cueTime=slowTime=0;
        if(pause!=null)pause.SetTutorialSlowdown();
        if(view!=null)view.Hide();
    }
    private void UpdateWorldFocus()
    {
        Vector3 position=default;
        Vector2 size=grid!=null?grid.CellSize:Vector2.one;
        bool visible=false;
        if(cue==GameplayCue.Rocket)
        {
            visible=katok!=null&&katok.TryGetVisibleRocketTarget(out position)&&position==rocketTarget;
        }
        else if(cue==GameplayCue.BasicRock)
        {
            position=grid.WorldAt(focusedRock);
            visible=grid.VisibleRockTypeAt(focusedRock)==focusedRockType;
        }
        else if(cue==GameplayCue.Stage&&cueStage==Stage.EncounterPractice)
            visible=encounters.TryGetTutorialFocus(out position,out size);
        else if(cue==GameplayCue.Stage&&cueStage==Stage.Movement)
        {
            var origin=grid.CellAt(player.transform.position);
            position=grid.WorldAt(origin+FirstRockInputHint.DrillDirection(grid,origin));
            visible=!movement.IsMoving;
        }
        view.SetWorldFocus(visible,position,size);
    }
    private void ResumeWorld()
    {
        if(encounters!=null)encounters.SetTutorialMode(false);
        if(chaser!=null)chaser.TutorialHeld=false;
    }
    private void Release(bool completed)
    {
        if(inputOwner==this)inputOwner=null;
        EndGameplayCue();
        if(!active)return;
        active=false;if(completed)economy?.Progression?.CompleteTutorial();
        ResumeWorld();stage=Stage.Inactive;if(view!=null)view.Hide();
    }
    private void Render()
    {
        if(view==null||(!active&&cue==GameplayCue.None))return;
        if(cue==GameplayCue.MoveRock)
        {
            view.ShowRadio(DrillLanguage.Choose("Ходолит из сканера! Он возвращает один ход.",
                "Your scanned Move Stone! It restores one move."), drillIcon, true, null, transmission: Transmission.Success);
            return;
        }
        if(cue==GameplayCue.Context)
        {
            string message=contextLesson switch
            {
                1=>DrillLanguage.Choose("Груз: разбей три крепления.","Cargo: break the three locks."),
                2=>DrillLanguage.Choose("Заряд! Взрыв расколет соседнюю породу.","Charge! The blast cracks nearby rocks."),
                3=>DrillLanguage.Choose("Разбей три реле за 10 секунд.","Break three relays in 10 seconds."),
                4=>DrillLanguage.Choose("Батарея: 10 секунд защиты и свободных ходов.","Battery: 10 seconds of protection and free moves."),
                6=>DrillLanguage.Choose("Каток вошёл следом. Держи повороты!","Roller behind you. Follow the bends!"),
                7=>DrillLanguage.Choose("Ломай с одного удара! Полная шкала даст 3 с бесплатного бурения.",
                    "Break rocks in one hit! Fill the gauge for 3s of free drilling."),
                _=>DrillLanguage.Choose("Каток по следу! Следи за расстоянием.","Roller on your trail! Watch the distance.")
            };
            view.ShowRadio(message,contextLesson==4?batteryIllustration:contextLesson==5?pursuerIllustration:drillIcon,true,null,
                transmission: contextLesson==5 || contextLesson==6 ? Transmission.Warning : Transmission.Guide);
            return;
        }
        if(stage==Stage.Departure){view.Hide();return;}

        bool en=DrillLanguage.IsEnglish;
        bool inMine=player.IsPlaying && !player.IsHubLaunching && stage!=Stage.Return;
        string line;
        Sprite icon=drillIcon;
        if(cue==GameplayCue.Rocket)
        {
            line=en?"Rocket incoming! Move out of the marked cell.":"Ракета! Уйди с клетки под прицелом.";
            view.ShowRadio(line,rocketIllustration,true,null,transmission: Transmission.Warning);
            return;
        }
        if(cue==GameplayCue.BasicRock)
        {
            line=focusedRockType switch
            {
                1=>en?"Gray rock pays 1 coin in one hit.":"Серый камень даёт 1 монету за удар.",
                2=>en?"XP rock gives experience and 3 coins.":"Опытняк даёт опыт и 3 монеты.",
                3=>en?"Tough rock. 5 HP, 5 coins. In a hurry? Go around!":"Крепняк. 5 прочности, 5 монет. Спешишь? Обойди!",
                _=>en?"Clay rock always takes two hits.":"Глинямень всегда требует два удара."
            };
            view.ShowRadio(line,icon,true,null);
            return;
        }
        switch(stage)
        {
            case Stage.Launch:
                DockRadio("Бур готов! Спускайся за добычей.",
                    "Drill ready! Head down for loot.", hub?.TutorialLaunchTarget);
                return;
            case Stage.Return:
                view.HighlightReturn(hud?.TutorialRestartTarget);
                return;
            case Stage.Movement:
                line=en?"Hard rock. Hit it again.":"Крепкая порода. Повтори удар.";
                break;
            case Stage.EncounterPractice:
                line=en?"XP unlocks a pick. Coins go to the shop.":"Опыт даёт артефакт. Монеты пригодятся на базе.";
                break;
            default: view.Hide();return;
        }

        view.ShowRadio(line,icon,inMine,null);
    }
}
