using UnityEngine;

/// <summary>Hands-on first run and a guided visit to the base.</summary>
[DisallowMultipleComponent]
public sealed class FirstRunTutorial : MonoBehaviour
{
    private enum Stage
    {
        Inactive, Launch, Departure, Movement, Drill, EncounterPlacement, EncounterPractice, BatteryPractice,
        FreeRun, Return, WorkshopOpen, WorkshopSelect, WorkshopBuy, WorkshopExit,
        ShopOpen, ShopRock, ShopArtifact, ShopExit, ScanSlot, ScanPick, Complete
    }
    private enum GameplayCue { None, Stage, BasicRock, Rocket }
    private const float CueSeconds=4f, SlowSeconds=2f, RocketSlowSeconds=2.5f;
    private const float SlowScale=.3f, RocketSlowScale=.2f;
    private const int BasicRockMask=(1<<1)|(1<<2)|(1<<3)|(1<<9);
    private static readonly Vector2Int[] FirstRockDirections={Vector2Int.down,Vector2Int.left,Vector2Int.right};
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
    private MobileArrowControls touchControls;
    private Sprite drillIcon;
    private bool struckRock;
    private Stage stage;
    private int completedSteps, brokenRocks;
    private int encounterIndex;
    private float nextAttempt;
    private float messageTime;
    private int freeTip;
    private int cueTip,rockPlacementIndex=-1;
    private int focusedRockType;
    private Vector2Int focusedRock;
    private Vector3 rocketTarget;
    private GameplayCue cue;
    private Stage cueStage,lastStageCue;
    private bool lastHardRockCue;
    private float cueTime,slowTime,tipDelay;
    private bool active, ownsPause, encounterFinished, encounterCompleted, shopOfferFocused, pursuitLessonShown;
    private int upgradeSelectionRevision, upgradePurchaseRevision;
    public bool IsActive => active;

    private void Awake()
    {
        player=GetComponent<PlayerSystem>(); movement=GetComponent<PlayerMovement>(); pause=GetComponent<RunPauseController>();
        grid=FindFirstObjectByType<RockGridSpawner>(); encounters=grid!=null?grid.GetComponent<RunEncounterDirector>():null;
        economy=FindFirstObjectByType<RockEconomy>(); chaser=FindFirstObjectByType<ChazerController>();
        katok=chaser!=null?chaser.GetComponent<KatokRunBonuses>():null;
        pursuitHud=FindFirstObjectByType<KatokProximityIndicator>(FindObjectsInactive.Include);
        hub=FindFirstObjectByType<HubView>(FindObjectsInactive.Include); hud=FindFirstObjectByType<UIPlayer>(FindObjectsInactive.Include);
        workshop=FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);
        shop=FindFirstObjectByType<RockShopView>(FindObjectsInactive.Include);
        scanSelection=FindFirstObjectByType<HubRockSelector>(FindObjectsInactive.Include);
        workstationArt=FindFirstObjectByType<DeferredWorkstationArt>(FindObjectsInactive.Include);
        audioFeedback=FindFirstObjectByType<GameAudio>();
        battery=GetComponent<EnergyBatteryPowerup>();
        touchControls=FindFirstObjectByType<MobileArrowControls>(FindObjectsInactive.Include);
        drillIcon=transform.Find("Drill")?.GetComponent<SpriteRenderer>()?.sprite;
    }
    private void OnEnable()
    {
        if(player!=null){player.RunPhaseChanged+=OnPhase;player.Died+=OnDeath;}
        if(movement!=null){movement.StepCompleted+=OnStep;movement.StepStarted+=OnStepStarted;}
        if(grid!=null)grid.RockDestroyed+=OnRock;
        if(encounters!=null)encounters.TutorialEncounterFinished+=OnEncounterFinished;
        DrillLanguage.Changed+=OnLanguageChanged;
    }
    private void Start()
    {
        if(view==null||player==null||movement==null||pause==null||encounters==null||economy?.Progression==null||economy.Progression.TutorialCompleted)return;
        economy.Progression.ResumeFirstRunTutorial();
        active=true;
        if(economy.Progression.TutorialAfterFirstRun)
            stage=economy.Progression.TutorialWorkshopFinished?Stage.ShopOpen:Stage.WorkshopOpen;
        else
        {
            if(encounters!=null)encounters.SetTutorialMode(true);
            if(chaser!=null)chaser.TutorialHeld=true;
            stage=Stage.Launch;
        }
        if(stage==Stage.ShopOpen)OpenShopLesson();
        else Render();
    }
    private void OnDisable()
    {
        if(player!=null){player.RunPhaseChanged-=OnPhase;player.Died-=OnDeath;}
        if(movement!=null){movement.StepCompleted-=OnStep;movement.StepStarted-=OnStepStarted;}
        if(grid!=null)grid.RockDestroyed-=OnRock;
        if(encounters!=null)encounters.TutorialEncounterFinished-=OnEncounterFinished;
        DrillLanguage.Changed-=OnLanguageChanged;
        Release(false);
    }
    private void OnLanguageChanged()
    {
        if(view!=null&&view.Visible)Render();
    }
    private void OnPhase(RunPhase phase)
    {
        if(active&&stage==Stage.Launch&&phase==RunPhase.Starting){stage=Stage.Departure;view.Hide();}
        else if(active&&phase==RunPhase.Starting&&stage>=Stage.WorkshopOpen)Release(stage==Stage.Complete);
    }
    private void OnDeath()
    {
        EndGameplayCue();
        if(!active)return;
        ResumeWorld(); stage=Stage.Return;
        // UIPlayer may reorder the results screen during the same event. Update renders above it.
        view.Hide();
    }
    private void OnStep(Vector3 from,Vector3 to,bool drilled)
    {if(active&&(stage==Stage.Movement||stage==Stage.Drill))completedSteps++;}
    private void OnStepStarted(bool hitRock)
    {
        if(!active || (stage!=Stage.Movement && stage!=Stage.Drill))return;
        view.ClearGesture();
        if(hitRock)struckRock=true;
    }
    private void OnRock(RockDestroyedInfo info)
    {if(active&&!info.Secondary&&(stage==Stage.Movement||stage==Stage.Drill))brokenRocks++;}
    private void OnEncounterFinished(int index,bool completed)
    {if(active&&stage==Stage.EncounterPractice&&index==encounterIndex){encounterCompleted=completed;encounterFinished=true;EndGameplayCue();}}
    private void Update()
    {
        if(view==null||player==null||pause==null||(!active&&economy?.Progression==null))return;
        bool inMine=player.IsPlaying&&!player.IsHubLaunching&&!player.IsDead;
        var reasons=pause.Reasons;
        view.SetItemChoiceOpen((reasons&RunPauseReason.ItemChoice)!=0);
        // Keep the message visible and suspend its timer while either menu is open.
        if((reasons&(RunPauseReason.ItemChoice|RunPauseReason.Menu))!=RunPauseReason.None)return;
        if(inMine&&(reasons!=RunPauseReason.None||Time.timeScale<=0))
        {
            if(view.Visible)view.Hide();
            return;
        }
        if(active)AdvanceTutorial();
        if(inMine)UpdateGameplayCue();
        else if(cue!=GameplayCue.None)EndGameplayCue();
    }
    private void AdvanceTutorial()
    {
        if(stage==Stage.Departure&&player.IsPlaying&&!player.IsHubLaunching){stage=Stage.Movement;return;}
        if(stage==Stage.Movement&&completedSteps>0&&!movement.IsMoving){stage=brokenRocks>0?Stage.EncounterPlacement:Stage.Drill;if(stage==Stage.EncounterPlacement){encounterIndex=0;nextAttempt=0;audioFeedback?.PlayTutorialSuccess();}return;}
        if(stage==Stage.Drill&&brokenRocks>0&&!movement.IsMoving){encounterIndex=0;nextAttempt=0;stage=Stage.EncounterPlacement;audioFeedback?.PlayTutorialSuccess();return;}
        if(stage==Stage.EncounterPlacement&&player.IsPlaying&&!player.IsHubLaunching&&!movement.IsMoving&&Time.timeScale>0&&Time.unscaledTime>=nextAttempt)
        {
            if(cue==GameplayCue.BasicRock)return;
            if(rockPlacementIndex!=encounterIndex)
            {
                rockPlacementIndex=encounterIndex;
                if(TryShowBasicRock())return;
            }
            nextAttempt=Time.unscaledTime+.5f;
            if(encounters.TryStartTutorialEncounter(encounterIndex)){stage=Stage.EncounterPractice;return;}
        }
        if(stage==Stage.EncounterPractice&&encounterFinished&&!movement.IsMoving)
        {
            encounterFinished=false;
            if(encounterCompleted)
            {
                audioFeedback?.PlayTutorialSuccess();encounterIndex++;
                stage=encounterIndex<4?Stage.EncounterPlacement:Stage.BatteryPractice;
            }
            else stage=Stage.EncounterPlacement;
            nextAttempt=0;
            lastStageCue=Stage.Inactive;
            return;
        }
        if(stage==Stage.BatteryPractice)
        {
            if(battery==null||battery.IsActive)
            {
                stage=Stage.FreeRun;freeTip=0;tipDelay=0;
                audioFeedback?.PlayTutorialSuccess();ResumeWorld();return;
            }
            if(Time.unscaledTime>=nextAttempt){nextAttempt=Time.unscaledTime+.5f;battery.TryPlaceTutorialPickup();}
        }
        if(stage>=Stage.WorkshopOpen&&stage<Stage.Complete){AdvanceBaseTutorial();return;}
        if(stage==Stage.Complete){messageTime-=Time.unscaledDeltaTime;if(messageTime<=0){Release(true);return;}}
        if(!view.Visible&&(stage==Stage.Launch||stage==Stage.Return||stage==Stage.Complete))Render();
    }
    private void AdvanceBaseTutorial()
    {
        if(workstationArt!=null&&workstationArt.IsShowing){if(view.Visible)view.Hide();return;}
        var profile=economy.Progression;
        if(stage==Stage.WorkshopOpen)
        {
            if(workshop==null){OpenShopLesson();return;}
            if(workshop.IsOpen&&!workshop.IsTransitioning)
            {
                upgradeSelectionRevision=workshop.TutorialPresentation?.SelectionRevision??0;
                upgradePurchaseRevision=workshop.PurchaseRevision;
                stage=workshop.TutorialPresentation!=null?Stage.WorkshopSelect:Stage.WorkshopBuy;
            }
        }
        else if(stage<=Stage.WorkshopExit)
        {
            if(workshop.IsTransitioning)return;
            if(!workshop.IsOpen)
            {
                profile.MarkTutorialWorkshopFinished();
                OpenShopLesson();
                return;
            }
            if(workshop.PurchaseRevision!=upgradePurchaseRevision)stage=Stage.WorkshopExit;
            else if(stage==Stage.WorkshopSelect&&workshop.TutorialPresentation.SelectionRevision!=upgradeSelectionRevision)
                stage=Stage.WorkshopBuy;
        }
        else if(stage<=Stage.ShopExit)
        {
            var rock=economy.Catalog.Find(RockProgression.TutorialRockId);
            bool needsRock=rock!=null&&!profile.IsOwned(rock);
            bool needsArtifact=economy.Artifacts?.Find(RockProgression.TutorialArtifactId)!=null&&
                !profile.IsArtifactOwned(RockProgression.TutorialArtifactId);
            if(shop==null||(!shop.IsOpen&&!needsRock&&!needsArtifact))
                stage=Stage.ScanSlot;
            else if(shop.IsOpen)
            {
                var next=needsRock?Stage.ShopRock:needsArtifact?Stage.ShopArtifact:Stage.ShopExit;
                if(stage!=next)shopOfferFocused=false;
                stage=next;
                if(stage!=Stage.ShopExit)
                {
                    bool research=stage==Stage.ShopRock;
                    if(shop.IsResearchTab!=research)shopOfferFocused=false;
                    else if(!shopOfferFocused)
                    {
                        shopOfferFocused=true;
                        shop.SelectCard(shop.TutorialOffer(research));
                    }
                }
            }
            else{stage=Stage.ShopOpen;shopOfferFocused=false;}
        }
        if(stage==Stage.ScanSlot||stage==Stage.ScanPick)
        {
            if(scanSelection==null||hub==null||profile.FindScanSlot(RockProgression.TutorialRockId)>=0)
            {
                stage=Stage.Complete;messageTime=7f;profile.CompleteTutorial();audioFeedback?.PlayTutorialSuccess();
            }
            else stage=scanSelection.IsOpen?Stage.ScanPick:Stage.ScanSlot;
        }
        Render();
    }
    private void OpenShopLesson()
    {
        stage=Stage.ShopOpen;
        if(shop!=null&&!shop.IsOpen)shop.Open();
        if(workstationArt!=null&&workstationArt.IsShowing)view.Hide();
        else Render();
    }
    private void UpdateGameplayCue()
    {
        Stage current=stage==Stage.Drill?Stage.Movement:stage;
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
        if(progression!=null&&!progression.RocketTutorialSeen&&katok!=null&&
            katok.TryGetVisibleRocketTarget(out var aim)&&view.CanFocus(aim))
        {
            rocketTarget=aim;
            BeginGameplayCue(GameplayCue.Rocket);
            progression.MarkRocketTutorialSeen();
            return;
        }

        if(active&&cue!=GameplayCue.Rocket&&cue!=GameplayCue.BasicRock)
        {
            bool hardRock=current==Stage.Movement&&struckRock;
            bool stageReady=current==Stage.Movement?!movement.IsMoving:
                (current==Stage.EncounterPlacement&&nextAttempt>Time.unscaledTime)||current==Stage.EncounterPractice||
                (current==Stage.BatteryPractice&&battery!=null&&battery.IsPlaced);
            if(stageReady&&(current!=lastStageCue||(hardRock&&!lastHardRockCue)))
            {
                lastStageCue=cueStage=current;
                lastHardRockCue=hardRock;
                BeginGameplayCue(GameplayCue.Stage);
            }
        }
        if(cue==GameplayCue.None&&(!active||current==Stage.FreeRun))
        {
            tipDelay=Mathf.Max(0,tipDelay-Time.unscaledDeltaTime);
            if(tipDelay<=0)
            {
                if(active&&freeTip>0&&!pursuitLessonShown&&
                    pursuitHud!=null&&pursuitHud.TutorialDistanceTarget!=null&&pursuitHud.TutorialDistanceTarget.gameObject.activeInHierarchy)
                {
                    pursuitLessonShown=true;
                    cueStage=current;cueTip=2;tipDelay=1.25f;
                    BeginGameplayCue(GameplayCue.Stage);
                }
                else if((!active||freeTip>0)&&TryShowBasicRock())tipDelay=1.25f;
                else if(active&&freeTip<5)
                {
                    if(freeTip==2)freeTip=3; // The pursuit lesson waits for the actual indicator.
                    cueStage=current;
                    cueTip=freeTip++;
                    tipDelay=1.25f;
                    BeginGameplayCue(GameplayCue.Stage);
                }
            }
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
        slowTime=next==GameplayCue.Rocket?RocketSlowSeconds:SlowSeconds;
        pause.SetTutorialSlowdown(next==GameplayCue.Rocket?RocketSlowScale:SlowScale);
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
        else if(cueStage==Stage.EncounterPractice)
            visible=encounters.TryGetTutorialFocus(out position,out size);
        else if(cueStage==Stage.BatteryPractice&&battery.IsPlaced)
        {
            position=grid.WorldAt(battery.Cell);
            visible=true;
        }
        else if(cueStage==Stage.Movement)
        {
            var origin=grid.CellAt(player.transform.position);
            foreach(var direction in FirstRockDirections)
            {
                var cell=origin+direction;
                if(!grid.IsEncounterRock(cell))continue;
                position=grid.WorldAt(cell);visible=true;break;
            }
        }
        view.SetWorldFocus(visible,position,size);
    }
    private void ResumeWorld()
    {
        if(encounters!=null)encounters.SetTutorialMode(false);
        if(chaser!=null)chaser.TutorialHeld=false;
        if(ownsPause&&pause!=null)pause.Set(RunPauseReason.Tutorial,false);
        ownsPause=false;
    }
    private void Release(bool completed)
    {
        EndGameplayCue();
        if(!active&&!ownsPause)return;
        active=false;if(completed)economy?.Progression?.CompleteTutorial();
        ResumeWorld();stage=Stage.Inactive;if(view!=null)view.Hide();
    }
    private void Render()
    {
        if(view==null||(!active&&cue==GameplayCue.None))return;
        if(stage==Stage.Departure){view.Hide();return;}

        bool en=DrillLanguage.IsEnglish;
        bool inMine=player.IsPlaying && !player.IsHubLaunching && stage!=Stage.Return;
        string line;
        Sprite icon=drillIcon;
        RectTransform target=null;
        bool docked=false;
        if(cue==GameplayCue.Rocket)
        {
            line=en?"Rocket incoming! Move out of the marked cell.":"Ракета! Уйди с клетки под прицелом.";
            view.ShowRadio(line,rocketIllustration,true,null);
            return;
        }
        if(cue==GameplayCue.BasicRock)
        {
            line=focusedRockType switch
            {
                1=>en?"Gray rock breaks in one hit and gives 1 coin.":"Серый камень разбивается с одного удара и даёт 1 монету.",
                2=>en?"XP rock gives experience and 3 coins.":"Опытняк даёт опыт и 3 монеты.",
                3=>en?"Tough rock has 5 health and gives 5 coins.":"У Крепняка 5 прочности. Разбей его, чтобы получить 5 монет.",
                _=>en?"Clay rock takes exactly two hits, regardless of damage.":"Глинямень разбивается ровно с двух ударов при любом уроне."
            };
            view.ShowRadio(line,icon,true,null);
            return;
        }
        switch(stage)
        {
            case Stage.Launch:
                line=en
                    ? "Drill 01, this is Base.\nTwo signals below you.\n\n<color=#FFBC53>Start the drill.</color>"
                    : "Бур-01, это база.\nПод землёй два сигнала.\n\n<color=#FFBC53>Запускай бур.</color>";
                target=hub?.TutorialLaunchTarget;
                break;
            case Stage.Movement:
            case Stage.Drill:
                if(struckRock)line=en?"Hard rock. Hit it again.":"Крепкая порода. Повтори удар.";
                else if(touchControls!=null && touchControls.IsSupported)
                    line=en?"Swipe toward the rock to drill.":"Свайп к камню — и бур врезается в породу.";
                else line=en?"Use arrows or WASD to drill toward a rock.":"Стрелки или WASD — направь бур к камню.";
                break;
            case Stage.EncounterPlacement:
                line=en?"Keep drilling. Scanning ahead.":"Продолжай спуск. Сканирую породу.";
                break;
            case Stage.EncounterPractice:
                switch(encounterIndex)
                {
                    case 0: line=en?"Pick a signal. Coins or XP?":"Выбирай сигнал. Монеты или опыт?";break;
                    case 1: line=en?"Break the three locks to free the cargo.":"Груз зажат. Разбей три крепления.";break;
                    case 2: line=en?"Approach the charge. It blows in 3 seconds.":"Подойди к заряду. До взрыва три секунды.";break;
                    default: line=en?"Hit all three relays within 10 seconds.":"Разбей три реле за десять секунд.";break;
                }
                break;
            case Stage.BatteryPractice:
                line=en?"Drive over the battery to recharge.":"Батарея впереди. Подбери её буром.";
                icon=batteryIllustration;break;
            case Stage.FreeRun:
                switch(cueTip)
                {
                    case 0: line=en?"10s of unlimited moves and protection. Drill!":"Ходы без лимита и защита на 10 с. Бури!";icon=batteryIllustration;break;
                    case 1: line=en?"Moves recharge. Coins fund upgrades.":"Ходы восстановятся. Монеты пригодятся в цехе.";break;
                    case 2:
                        line=en?"The Roller chases you through open tunnels. This bar shows how close it is. Below it is the rocket timer.":
                            "Каток преследует тебя по открытым тоннелям. Эта полоска показывает, как он близко. Ниже — таймер залпа.";
                        icon=pursuerIllustration;
                        target=pursuitHud?.TutorialDistanceTarget;
                        break;
                    case 3: line=en?"At 2500 m, break mines marked by a cross.":"С 2500 м ищи мины под фиолетовым крестом.";icon=beaconIllustration;break;
                    default: line=en?"Watch for mines as you drill deeper.":"На глубине следи за минами в породе.";icon=otherMineIllustration;break;
                }
                break;
            case Stage.Return:
                int bonus=economy.Progression.TutorialStarterBonus;
                line=bonus>0
                    ? en?$"Loot secured. +{bonus} starter coins in your wallet. Return to base.":$"Добыча сохранена. +{bonus} монет на первые покупки. Возвращайся на базу."
                    : en?"Earnings secured. Return to base.":"Добыча сохранена. Возвращайся на базу.";
                target=hud?.TutorialRestartTarget;break;
            case Stage.WorkshopOpen:
                line=en?"Open the workshop to see your permanent upgrades.":"Открой мастерскую. Здесь можно навсегда улучшить бур.";
                target=workshop?.TutorialOpenTarget;break;
            case Stage.WorkshopSelect:
                line=en?"Upgrade moves, recovery, drill damage, hull, speed or slots. Select Moves to try it.":"Можно улучшить запас и восстановление ходов, урон, корпус, скорость и слоты. Выбери «Запас ходов».";
                foreach(var option in workshop.TutorialPresentation.Selectors)
                    if(option.stat==PlayerUpgradeStat.Moves){target=(RectTransform)option.button.transform;break;}
                docked=true;break;
            case Stage.WorkshopBuy:
                var purchase=workshop.TutorialPresentation?.PurchaseButton;
                line=purchase!=null&&!purchase.interactable
                    ? en?"Compare the values. If this upgrade is capped or too costly, select another card.":"Сравни значения. Если достигнут предел или мало монет, выбери другую карточку."
                    : en?"Compare the current and next values. Check the price and press Upgrade to buy a permanent level.":"Сравни текущее и следующее значения. Проверь цену и нажми «Улучшить», чтобы купить уровень навсегда.";
                target=purchase!=null?(RectTransform)purchase.transform:null;
                docked=true;break;
            case Stage.WorkshopExit:
                line=en?"Upgrade installed. Close the workshop to visit the shop.":"Улучшение установлено. Закрой мастерскую, чтобы заглянуть в магазин.";
                target=workshop?.TutorialCloseTarget;docked=true;break;
            case Stage.ShopOpen:
                line=en?"Open the shop to research rocks and unlock artifacts.":"Открой магазин. Здесь изучают породы и открывают артефакты.";
                target=shop?.TutorialOpenTarget;break;
            case Stage.ShopRock:
            case Stage.ShopArtifact:
                bool research=stage==Stage.ShopRock;
                var offer=shop.TutorialOffer(research);
                if(shop.IsResearchTab!=research)
                {
                    line=research
                        ? en?"Open the Rocks tab to research a new rock.":"Открой вкладку пород, чтобы изучить новый образец."
                        : en?"Rock researched. Switch to Artifacts to unlock a new find.":"Порода изучена. Переключись на «Артефакты», чтобы открыть новую находку.";
                    target=shop.TutorialTabTarget(research);
                }
                else if(shop.Selected!=offer)
                {
                    string name=research?offer?.Rock.DisplayName:offer?.Artifact.DisplayName;
                    line=en?$"Select the {name} card to see its effect and price.":$"Выбери карточку «{name}», чтобы посмотреть эффект и цену.";
                    target=offer!=null?(RectTransform)offer.Button.transform:null;
                }
                else if(offer!=null&&economy.Progression.Balance<(research?offer.Rock.UnlockPrice:offer.Artifact.UnlockPrice))
                {
                    line=en?"You can earn more coins on another descent. The lesson will resume when you return.":"Монеты можно заработать в следующем спуске. По возвращении продолжим с этого шага.";
                    target=shop.TutorialCloseTarget;
                }
                else if(research)
                {
                    line=en?"Check the rock’s effect and press Research. Then you can equip it for a descent.":"Посмотри эффект породы и нажми «Исследовать». Потом её можно поставить в ячейку спуска.";
                    target=shop.TutorialPurchaseTarget;
                }
                else
                {
                    line=en?"Press Unlock. The artifact can now appear among your picks during a run.":"Нажми «Открыть». Артефакт сможет появиться среди предметов на выбор в забеге.";
                    target=shop.TutorialPurchaseTarget;
                }
                docked=true;break;
            case Stage.ShopExit:
                line=en?"Purchases saved. Close the shop to equip the rock in the hub.":"Покупки сохранены. Закрой магазин, чтобы поставить породу в хабе.";
                target=shop.TutorialCloseTarget;docked=true;break;
            case Stage.ScanSlot:
                line=en?"Open the first free slot under Additional Rocks.":"Открой первую бесплатную ячейку в разделе «Дополнительные».";
                target=hub.TutorialScanTarget;break;
            case Stage.ScanPick:
                if(scanSelection.SelectedSlot>=economy.Progression.UnlockedScanSlots)
                {
                    line=en?"This slot is locked. Return to the hub and open the first slot.":"Эта ячейка закрыта. Вернись в хаб и открой первую.";
                    target=scanSelection.TutorialCloseTarget;
                }
                else
                {
                    var rock=economy.Catalog.Find(RockProgression.TutorialRockId);
                    line=en?$"Select {rock?.DisplayName}. The rock can now spawn on your next descent.":$"Выбери «{rock?.DisplayName}». Теперь эта порода сможет встретиться в следующем спуске.";
                    foreach(var option in scanSelection.Options)
                        if(option.Type.TypeId==RockProgression.TutorialRockId){target=(RectTransform)option.Button.transform;break;}
                }
                docked=true;break;
            case Stage.Complete:
                line=en?"Rig ready. Start the next descent when you’re ready.":"Бур готов. Запускай следующий спуск, когда будешь готов.";
                target=hub?.TutorialLaunchTarget;break;
            default: view.Hide();return;
        }

        view.ShowRadio(line,icon,inMine,target,docked);
    }
}
