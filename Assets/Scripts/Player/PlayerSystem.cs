using System;
using UnityEngine;

public enum RunPhase
{
    WaitingForStart,
    Starting,
    Playing,
    Finished
}

public readonly struct ExperienceGainInfo
{
    public ExperienceGainInfo(int amount, int currentExperience, int requiredExperience,
        int levelsGained, Vector3 worldPosition, Sprite sprite)
    {
        Amount = amount;
        CurrentExperience = currentExperience;
        RequiredExperience = requiredExperience;
        LevelsGained = levelsGained;
        WorldPosition = worldPosition;
        Sprite = sprite;
    }

    public int Amount { get; }
    public int CurrentExperience { get; }
    public int RequiredExperience { get; }
    public int LevelsGained { get; }
    public Vector3 WorldPosition { get; }
    public Sprite Sprite { get; }
    public float Progress => RequiredExperience > 0
        ? Mathf.Clamp01((float)CurrentExperience / RequiredExperience)
        : 0f;
}

/// <summary>
/// Stores the player's core resources and run characteristics.
/// </summary>
public sealed class PlayerSystem : MonoBehaviour
{
    public const float MaxCriticalHitChancePercent = 100f;
    public const int MaxDrillDamage = 5;
    public const int MaxExperiencePerRock = 3;
    public const float MaxRareRockChancePercent = 20f;
    public const int MaxHealthValue = 2;
    public const float MaxPenetrationChancePercent = 25f;
    public const float MinMoveRecoveryTime = .1f;
    public const float DepthMetersPerWorldUnit = 2f;
    [Header("Permanent upgrades")]
    [SerializeField] private PlayerUpgradeCatalog upgradeCatalog;
    [SerializeField] private RockEconomy economy;

    [Header("Moves")]
    [SerializeField, Min(1)] private int maxMoves = 5;
    [SerializeField, Min(0.1f)] private float moveRecoveryTime = .5f;

    [Header("Movement")]
    [SerializeField, Min(0.1f), Tooltip("Player movement speed measured in grid cells per second.")]
    private float movementSpeed = 10f;

    [Header("Combat")]
    [SerializeField, Range(0f, MaxCriticalHitChancePercent)]
    private float criticalHitChancePercent = 10f;
    [SerializeField, Range(1, MaxDrillDamage)] private int drillDamage = 1;
    [SerializeField, Range(0f, MaxPenetrationChancePercent)]
    private float penetrationChancePercent = 10f;

    [Header("Progression")]
    [SerializeField, Range(1, MaxExperiencePerRock)] private int experiencePerRock = 1;
    [SerializeField, Range(0f, MaxRareRockChancePercent)]
    private float rareRockChancePercent = 2f;
    [SerializeField, Min(1)] private int startingExperienceRequirement = 3;
    [SerializeField, Min(0)] private int experienceRequirementGrowth = 2;

    [Header("Survivability")]
    [SerializeField, Range(1, MaxHealthValue)] private int maxHealth = 1;

    [Header("Run Statistics")]
    [SerializeField] private RockGridSpawner rockSpawner;

    public event Action<int, int> MovesChanged;
    public event Action<float> MovementSpeedChanged;
    public event Action<int, int> HealthChanged;
    public event Action Damaged;
    public event Action<float> DepthChanged;
    public event Action<int, int> ExperienceChanged;
    public event Action<int> LevelChanged;
    public event Action<ExperienceGainInfo> ExperienceCollected;
    public event Action Died;
    public event Action<RunPhase> RunPhaseChanged;

    public RunPhase Phase { get; private set; } = RunPhase.WaitingForStart;
    public bool IsPlaying => Phase == RunPhase.Playing;
    public bool IsHubLaunching { get; internal set; }
    public bool CanUpgrade => Phase == RunPhase.WaitingForStart && !IsDead;

    public int CurrentMoves { get; private set; }
    public int MaxMoves => CalculateMoveCapacity(maxMoves,extraMoves,Items!=null?Items.Modifiers:RunItemModifiers.Default);
    public static int CalculateMoveCapacity(int baseline,int permanentBonus,RunItemModifiers modifiers)
        =>(int)Math.Clamp(Math.Round(((double)baseline+permanentBonus+modifiers.Moves)*(1+modifiers.MoveCapacityPercent),MidpointRounding.AwayFromZero),1,int.MaxValue);
    public int MaxMovesWith(RunItemModifiers modifiers)=>CalculateMoveCapacity(maxMoves,extraMoves,modifiers);
    public float RecoveryTimeWith(RunItemModifiers modifiers)=>Mathf.Max(MinMoveRecoveryTime,PermanentRecoveryTime*modifiers.Recovery)*(PursuitStatus!=null?PursuitStatus.RecoveryMultiplier:1);
    [SerializeField] private DrillStreak streak = new();
    public int DrillCombo => streak.Count;
    public float DrillHeat => streak.Heat;
    public bool IsOverdriving => streak.Active;
    internal float DrillGauge => streak.Gauge;
    public bool CanMove => !IsDead && (IsOverdriving || HasInfiniteEnergy || CurrentMoves > 0 || (rockEffects!=null&&rockEffects.FreeSteps>0));
    public bool HasInfiniteEnergy => energyBattery != null && energyBattery.IsActive;
    public bool IsDead => CurrentHealth <= 0;
    public float MaximumDepth { get; private set; }
    public int DestroyedBlocks => IsDead ? finalDestroyedBlocks : (rockSpawner != null ? rockSpawner.DestroyedRockCount : 0);
    public int FinalLevel { get; private set; }
    public float PermanentRecoveryTime => Mathf.Max(MinMoveRecoveryTime,moveRecoveryTime-extraRecovery);
    public float MoveRecoveryTime => Mathf.Max(MinMoveRecoveryTime,PermanentRecoveryTime*(Items!=null?Items.Modifiers.Recovery:1))*(PursuitStatus!=null?PursuitStatus.RecoveryMultiplier:1);
    public float RecoveryProgress => CurrentMoves >= MaxMoves
        ? 1f
        : Mathf.Clamp01(recoveryElapsed / MoveRecoveryTime);
    public float TimeUntilNextMove => CurrentMoves >= MaxMoves
        ? 0f
        : Mathf.Max(0f, MoveRecoveryTime - recoveryElapsed);
    public float MovementSpeed=>MovementSpeedWithoutPursuit*(PursuitStatus!=null?PursuitStatus.SpeedMultiplier:1);
    public float MovementSpeedWithoutPursuit
    {
        get
        {
            float baseline=(movementSpeed+extraMovementSpeed)*(Items!=null?Items.Modifiers.Speed:1);
            float speed=rockEffects!=null?rockEffects.MovementSpeed(baseline):baseline;
            return Items!=null?Items.ModifySpeed(speed):speed;
        }
    }
    public RunItemController Items {get;private set;}
    public PlayerPursuitStatus PursuitStatus {get;private set;}
    private double fractionalExperience;
    private PlayerRockEffects rockEffects;
    public int ConsumeAttackDamage()=>rockEffects!=null?rockEffects.ConsumeAttackDamage(DrillDamage):DrillDamage;
    public void NotifyTemporarySpeedChanged()=>MovementSpeedChanged?.Invoke(MovementSpeed);

    public float CriticalHitChancePercent => Mathf.Clamp(criticalHitChancePercent+(Items!=null?Items.Modifiers.Critical:0),0,100);
    public float CriticalHitChance => CriticalHitChancePercent / 100f;
    public int DrillDamage => Mathf.Min(MaxDrillDamage, drillDamage + extraDamage)+(Items!=null?Items.Modifiers.Damage:0);
    public int ExperiencePerRock => experiencePerRock;
    public float RareRockChancePercent => rareRockChancePercent;
    public float RareRockChance => rareRockChancePercent / 100f;
    public int Level { get; private set; }
    public int CurrentExperience { get; private set; }
    public int ExperienceToNextLevel => CalculateExperienceRequirement(Level);
    public float ExperienceProgress => ExperienceToNextLevel > 0
        ? Mathf.Clamp01((float)CurrentExperience / ExperienceToNextLevel)
        : 0f;
    public int MaxHealth => Mathf.Min(MaxHealthValue, maxHealth + extraHealth)+(Items!=null?Items.Modifiers.Health:0);
    public int CurrentHealth { get; private set; }
    public float PenetrationChancePercent => penetrationChancePercent;
    public float PenetrationChance => penetrationChancePercent / 100f;

    private float recoveryElapsed;
    private float startY;
    private float verticalDepth,horizontalDepth;
    private int finalDestroyedBlocks;
    private RockGridSpawner subscribedRockSpawner;
    private PlayerMovement playerMovement;
    private EnergyBatteryPowerup energyBattery;

    private const string MovesUpgradeKey = "Drill.MetaProgression.Moves";
    private const string DamageUpgradeKey = "Drill.MetaProgression.Damage";
    private const string HealthUpgradeKey = "Drill.MetaProgression.Health";
    private const string SpeedUpgradeKey = "Drill.MetaProgression.Speed";
    private int extraMoves;
    private int extraDamage;
    private int extraHealth;
    private float extraMovementSpeed;
    private float extraRecovery;
    private int legacyMoves,legacyDamage,legacyHealth;
    private float legacySpeed;
    private bool progressionSubscribed;
    public PlayerUpgradeCatalog UpgradeCatalog=>upgradeCatalog;
    internal int SpeedUpgradeLevel=>economy?.Progression?.UpgradeLevel(PlayerUpgradeStat.Speed)??0;
    public event Action UpgradesChanged;

    private void Awake()
    {
        playerMovement = GetComponent<PlayerMovement>();
        if (playerMovement != null && !TryGetComponent<DrillMotionFX>(out _))
            gameObject.AddComponent<DrillMotionFX>();
        energyBattery = GetComponent<EnergyBatteryPowerup>();
        rockEffects=GetComponent<PlayerRockEffects>();
        Items=GetComponent<RunItemController>();
        PursuitStatus=GetComponent<PlayerPursuitStatus>();
        Phase = RunPhase.WaitingForStart;
        extraMoves = Mathf.Max(0, PlayerPrefs.GetInt(MovesUpgradeKey, 0));
        extraDamage = Mathf.Clamp(PlayerPrefs.GetInt(DamageUpgradeKey, 0), 0, MaxDrillDamage - 1);
        extraHealth = Mathf.Clamp(PlayerPrefs.GetInt(HealthUpgradeKey, 0), 0, MaxHealthValue - 1);
        extraMovementSpeed = PlayerPrefs.GetFloat(SpeedUpgradeKey, 0f);
        if (float.IsNaN(extraMovementSpeed) || float.IsInfinity(extraMovementSpeed)) extraMovementSpeed = 0f;
        extraMovementSpeed = Mathf.Max(0f, extraMovementSpeed);
        legacyMoves=extraMoves;legacyDamage=extraDamage;legacyHealth=extraHealth;legacySpeed=extraMovementSpeed;
        if(economy==null)economy=FindFirstObjectByType<RockEconomy>();
        ApplyPurchasedUpgrades(false);
        CurrentMoves = MaxMoves;
        Level = 1;
        CurrentExperience = 0;
        CurrentHealth = MaxHealth;
        recoveryElapsed = 0f;
        startY = transform.position.y;
        MaximumDepth = 0f;
        finalDestroyedBlocks = 0;
        FinalLevel = Level;
        if (rockSpawner == null) rockSpawner = FindFirstObjectByType<RockGridSpawner>();
    }

    private void OnEnable()
    {
        BindRockSpawner();
        if(economy?.Progression!=null){economy.Progression.Changed+=OnProgressionChanged;progressionSubscribed=true;}
    }

    private void Start()
    {
        if (rockSpawner == null) rockSpawner = FindFirstObjectByType<RockGridSpawner>();
        BindRockSpawner();
    }

    private void OnDisable()
    {
        if (subscribedRockSpawner != null)
            subscribedRockSpawner.RockDestroyed -= HandleRockDestroyed;
        subscribedRockSpawner = null;
        if(economy?.Progression!=null)economy.Progression.Changed-=OnProgressionChanged;
        progressionSubscribed=false;
    }

    private void LateUpdate()
    {
        if (!IsDead && !IsHubLaunching) UpdateDepth();
    }

    // A completed step can land a few float units below a whole metre.
    // Resolve the drift once, before the HUD, awards and record observe it.
    private static float NormalizeDepth(float metres)
    {
        float whole = Mathf.Round(metres);
        return Mathf.Abs(metres - whole) < .001f ? whole : metres;
    }

    private void UpdateDepth()
    {
        float playerY = playerMovement != null ? playerMovement.ProgressPosition.y : transform.position.y;
        verticalDepth=Mathf.Max(verticalDepth,startY-playerY);
        float partial=IsPlaying&&!IsHubLaunching&&playerMovement!=null?playerMovement.HorizontalStepProgress:0;
        float depth = NormalizeDepth((verticalDepth + horizontalDepth + partial) * DepthMetersPerWorldUnit);
        if (depth <= MaximumDepth) return;
        MaximumDepth = depth;
        DepthChanged?.Invoke(MaximumDepth);
    }
    // The reactive start is part of the run, unlike the free hub departure.
    internal void RefreshReactiveDepth()
    {
        if (IsPlaying && !IsDead && IsHubLaunching) UpdateDepth();
    }
    public void RefreshCompletedStepDepth(Vector3 from,Vector3 to)
    {
        if(!IsPlaying||IsDead||IsHubLaunching)return;
        float distance=Mathf.Abs(to.x-from.x);
        horizontalDepth+=distance;
        if(distance>0)ObserveDiary(DiaryEntryId.Depth);
        UpdateDepth();
    }

    internal void ObserveDiary(DiaryEntryId entry) => economy?.Progression?.ObserveDiary(entry);
    internal RockProgression Progression => economy?.Progression;

    internal void RecordDrillStrike(bool destroyed, bool pristine)
    {
        if (IsPlaying && !IsDead && !IsHubLaunching) streak.Strike(destroyed, pristine);
    }

    private void Update()
    {
        if (IsPlaying && !IsDead && !IsHubLaunching) streak.Tick(Time.deltaTime);
        AdvanceRecovery(Time.deltaTime);
    }

    /// <summary>Advances the same recovery clock used during a run.</summary>
    public void AdvanceRecovery(float seconds)
    {
        if (!IsPlaying || IsDead || Time.timeScale<=0 || seconds<=0) return;
        if (CurrentMoves >= MaxMoves)
        {
            recoveryElapsed = 0f;
            return;
        }

        recoveryElapsed += seconds;

        while (recoveryElapsed >= MoveRecoveryTime && CurrentMoves < MaxMoves)
        {
            recoveryElapsed -= MoveRecoveryTime;
            bool coldStart=CurrentMoves==0 && MaxMoves>=2 && Items!=null && Items.Has(5) && Items.Has(10);
            CurrentMoves+=coldStart?2:1;
            if(coldStart && economy?.Progression!=null && !economy.Progression.Discovered(FindingId.ColdStart))
                economy.Progression.Discover(FindingId.ColdStart,new FindingMoment{depth=MaximumDepth,result=CurrentMoves});
            MovesChanged?.Invoke(CurrentMoves, MaxMoves);
            if(Items!=null&&Items.Has(10))Items.ShowItemEffect(10);
        }

        if (CurrentMoves >= MaxMoves)
            recoveryElapsed = 0f;
    }

    public bool TrySpendMove()
    {
        if (!CanMove)
            return false;

        if (HasInfiniteEnergy || IsOverdriving) return true;

        if(rockEffects!=null&&rockEffects.ConsumeFreeStep())return true;
        CurrentMoves--;
        MovesChanged?.Invoke(CurrentMoves, MaxMoves);
        if(CurrentMoves==0)Items?.StockEmptied();
        return true;
    }
    public void RecoverMoves(int amount)
    {
        if(IsDead||amount<=0)return;int before=CurrentMoves;CurrentMoves=(int)Math.Min(MaxMoves,(long)CurrentMoves+amount);
        if(CurrentMoves!=before)MovesChanged?.Invoke(CurrentMoves,MaxMoves);
    }
    public void RemoveMoves(int amount)
    {
        if(IsDead||HasInfiniteEnergy||amount<=0||CurrentMoves<=0)return;
        CurrentMoves=Mathf.Max(0,CurrentMoves-amount);MovesChanged?.Invoke(CurrentMoves,MaxMoves);
        if(CurrentMoves==0)Items?.StockEmptied();
    }
    public bool AbsorbHostileEffect()
    {
        if(Items!=null&&Items.Invulnerability>0)return true;
        if(rockEffects!=null&&rockEffects.AbsorbHit()){Items?.ShieldAbsorbed();return true;}
        return false;
    }
    public void ItemsChanged(int previousMoves,int previousHealth)
    {
        CurrentMoves=Mathf.Min(CurrentMoves,MaxMoves);
        RecoverMoves(Mathf.Max(0,MaxMoves-previousMoves));
        Heal(Mathf.Max(0,MaxHealth-previousHealth));
        MovesChanged?.Invoke(CurrentMoves,MaxMoves);
        HealthChanged?.Invoke(CurrentHealth,MaxHealth);
        NotifyTemporarySpeedChanged();
    }
    public void Heal(int amount)
    {
        if(IsDead||amount<=0)return;
        int before=CurrentHealth;CurrentHealth=(int)Math.Min(MaxHealth,(long)CurrentHealth+amount);
        if(before!=CurrentHealth)HealthChanged?.Invoke(CurrentHealth,MaxHealth);
    }

    internal void BeginRun()
    {
        if (Phase == RunPhase.WaitingForStart && !IsDead)
        {
            if (rockSpawner != null) rockSpawner.ApplySelectedTypes();
            SetRunPhase(RunPhase.Starting);
        }
    }

    internal void CompleteRunStart(bool resetDepthOrigin = false)
    {
        if (resetDepthOrigin)
        {
            startY = transform.position.y;
            verticalDepth=horizontalDepth=0;
            MaximumDepth = 0;
            DepthChanged?.Invoke(0);
        }
        IsHubLaunching = false;
        if (Phase == RunPhase.Starting && !IsDead) SetRunPhase(RunPhase.Playing);
    }

    private void SetRunPhase(RunPhase phase)
    {
        if (Phase == phase) return;
        Phase = phase;
        if (phase != RunPhase.Playing) streak.Reset();
        RunPhaseChanged?.Invoke(phase);
    }

    public void IncreaseMovementSpeed(float amount)
    {
        if (amount <= 0f) return;
        movementSpeed += amount;
        MovementSpeedChanged?.Invoke(MovementSpeed);
    }

    // Store bonuses separately so Inspector values remain the starting characteristics.
    public int BonusSlotCapacity=>3+Mathf.Clamp(economy?.Progression?.UpgradeLevel(PlayerUpgradeStat.BonusSlots)??0,0,2);
    public int AttachmentSlotCapacity=>3+Mathf.Clamp(economy?.Progression?.UpgradeLevel(PlayerUpgradeStat.AttachmentSlots)??0,0,2);
    public float UpgradeValue(PlayerUpgradeStat stat)=>stat switch
    {
        PlayerUpgradeStat.Moves=>MaxMoves,PlayerUpgradeStat.Damage=>DrillDamage,
        PlayerUpgradeStat.Health=>MaxHealth,PlayerUpgradeStat.Speed=>MovementSpeed,
        PlayerUpgradeStat.BonusSlots=>BonusSlotCapacity,PlayerUpgradeStat.AttachmentSlots=>AttachmentSlotCapacity,
        _=>MoveRecoveryTime
    };
    public float NextUpgradeValue(PlayerUpgradeCatalog.Entry entry)
    {
        float current=UpgradeValue(entry.stat);
        return entry.stat switch
        {
            PlayerUpgradeStat.Damage=>Mathf.Min(MaxDrillDamage,current+Mathf.Floor(entry.step)),
            PlayerUpgradeStat.Health=>Mathf.Min(MaxHealthValue,current+Mathf.Floor(entry.step)),
            PlayerUpgradeStat.Moves=>(float)Math.Min(int.MaxValue,(double)MaxMoves+Math.Floor(entry.step)),
            PlayerUpgradeStat.Recovery=>Mathf.Max(MinMoveRecoveryTime,current-entry.step),
            PlayerUpgradeStat.BonusSlots or PlayerUpgradeStat.AttachmentSlots=>Mathf.Min(5,current+1),
            _=>current+entry.step
        };
    }
    public bool CanBuyUpgrade(PlayerUpgradeCatalog.Entry entry)
    {
        if(!CanUpgrade||economy?.Progression==null||entry==null||(entry.stat!=PlayerUpgradeStat.Moves&&entry.maxLevels<1)||entry.step<=0||float.IsNaN(entry.step)||float.IsInfinity(entry.step))return false;
        int level=economy.Progression.UpgradeLevel(entry.stat);
        if(entry.IsAtLevelLimit(level))return false;
        if(entry.stat==PlayerUpgradeStat.Moves)return MaxMoves<int.MaxValue&&entry.step>=1f;
        float next=NextUpgradeValue(entry);
        return !float.IsInfinity(next)&&!float.IsNaN(next)&&Mathf.Abs(next-UpgradeValue(entry.stat))>.00001f;
    }
    public bool TryPurchaseUpgrade(PlayerUpgradeStat stat)
    {
        var entry=upgradeCatalog!=null?upgradeCatalog.Find(stat):null;
        if(!CanBuyUpgrade(entry)||!economy.Progression.TryBuyUpgrade(upgradeCatalog,stat))return false;
        if(!progressionSubscribed)OnProgressionChanged();
        return true;
    }
    private void OnProgressionChanged(){ApplyPurchasedUpgrades(true);UpgradesChanged?.Invoke();}
    private void ApplyPurchasedUpgrades(bool updateResources)
    {
        if(upgradeCatalog==null||economy?.Progression==null)return;
        int previousMoves=MaxMoves,previousHealth=MaxHealth;float previousSpeed=MovementSpeed;
        extraMoves=legacyMoves;extraDamage=legacyDamage;extraHealth=legacyHealth;extraMovementSpeed=legacySpeed;extraRecovery=0;
        for(int i=0;i<upgradeCatalog.Count;i++)
        {
            var entry=upgradeCatalog.Get(i);if(entry==null)continue;
            int purchased=economy.Progression.UpgradeLevel(entry.stat);
            int level=entry.stat==PlayerUpgradeStat.Moves?purchased:Mathf.Min(purchased,Mathf.Max(0,entry.maxLevels));
            float bonus=level*entry.step;
            switch(entry.stat)
            {
                case PlayerUpgradeStat.Moves:extraMoves=(int)Math.Min(int.MaxValue-maxMoves,Math.Max(0d,(double)legacyMoves+Math.Floor((double)level*entry.step)));break;
                case PlayerUpgradeStat.Damage:extraDamage=Mathf.Min(MaxDrillDamage,legacyDamage+Mathf.FloorToInt(bonus));break;
                case PlayerUpgradeStat.Health:extraHealth=Mathf.Min(MaxHealthValue,legacyHealth+Mathf.FloorToInt(bonus));break;
                case PlayerUpgradeStat.Speed:extraMovementSpeed=legacySpeed+bonus;break;
                case PlayerUpgradeStat.Recovery:extraRecovery=bonus;break;
            }
        }
        if(!updateResources)return;
        if(CanUpgrade){CurrentMoves=(int)Math.Min(MaxMoves,(long)CurrentMoves+Math.Max(0L,(long)MaxMoves-previousMoves));CurrentHealth=Mathf.Clamp(CurrentHealth+Mathf.Max(0,MaxHealth-previousHealth),0,MaxHealth);}
        if(MaxMoves!=previousMoves)MovesChanged?.Invoke(CurrentMoves,MaxMoves);
        if(MaxHealth!=previousHealth)HealthChanged?.Invoke(CurrentHealth,MaxHealth);
        if(!Mathf.Approximately(MovementSpeed,previousSpeed))MovementSpeedChanged?.Invoke(MovementSpeed);
    }
    public bool TryUpgradeMaxMoves(int amount = 1)
    {
        if(upgradeCatalog!=null)return amount>0&&TryPurchaseUpgrade(PlayerUpgradeStat.Moves);
        if (amount <= 0 || !CanUpgrade || MaxMoves == int.MaxValue) return false;
        int added = Mathf.Min(amount, int.MaxValue - MaxMoves);
        extraMoves += added;
        CurrentMoves += added;
        PlayerPrefs.SetInt(MovesUpgradeKey, extraMoves);
        PlayerPrefs.Save();
        MovesChanged?.Invoke(CurrentMoves, MaxMoves);
        return true;
    }

    public bool TryUpgradeDrillDamage(int amount = 1)
    {
        if(upgradeCatalog!=null)return amount>0&&TryPurchaseUpgrade(PlayerUpgradeStat.Damage);
        if (amount <= 0 || !CanUpgrade || DrillDamage >= MaxDrillDamage) return false;
        extraDamage += Mathf.Min(amount, MaxDrillDamage - DrillDamage);
        PlayerPrefs.SetInt(DamageUpgradeKey, extraDamage);
        PlayerPrefs.Save();
        return true;
    }

    public bool TryUpgradeMaxHealth(int amount = 1)
    {
        if(upgradeCatalog!=null)return amount>0&&TryPurchaseUpgrade(PlayerUpgradeStat.Health);
        if (amount <= 0 || !CanUpgrade || MaxHealth >= MaxHealthValue) return false;
        int added = Mathf.Min(amount, MaxHealthValue - MaxHealth);
        extraHealth += added;
        CurrentHealth += added;
        PlayerPrefs.SetInt(HealthUpgradeKey, extraHealth);
        PlayerPrefs.Save();
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        return true;
    }

    public bool TryUpgradeMovementSpeed(float amount = 1f)
    {
        if(upgradeCatalog!=null)return amount>0&&!float.IsNaN(amount)&&!float.IsInfinity(amount)&&TryPurchaseUpgrade(PlayerUpgradeStat.Speed);
        float upgradedSpeed = MovementSpeed + amount;
        if (amount <= 0f || !CanUpgrade || float.IsNaN(upgradedSpeed) ||
            float.IsInfinity(upgradedSpeed) || upgradedSpeed <= MovementSpeed) return false;
        extraMovementSpeed += amount;
        PlayerPrefs.SetFloat(SpeedUpgradeKey, extraMovementSpeed);
        PlayerPrefs.Save();
        MovementSpeedChanged?.Invoke(MovementSpeed);
        return true;
    }

    public bool RollCriticalHit()
    {
        return UnityEngine.Random.value < CriticalHitChance;
    }

    public bool RollRareRock()
    {
        return UnityEngine.Random.value < RareRockChance;
    }

    public bool RollPenetration()
    {
        return UnityEngine.Random.value < PenetrationChance;
    }

    public void IncreaseLevel()
    {
        Level++;
        LevelChanged?.Invoke(Level);
        ExperienceChanged?.Invoke(CurrentExperience, ExperienceToNextLevel);
    }

    public void AddExperience(int amount, Vector3 worldPosition, Sprite sourceSprite)
    {
        if (IsDead || amount <= 0) return;

        CurrentExperience += amount;
        int levelsGained = 0;
        while (CurrentExperience >= ExperienceToNextLevel)
        {
            CurrentExperience -= ExperienceToNextLevel;
            Level++;
            levelsGained++;
            LevelChanged?.Invoke(Level);
        }

        int required = ExperienceToNextLevel;
        ExperienceChanged?.Invoke(CurrentExperience, required);
        ExperienceCollected?.Invoke(new ExperienceGainInfo(
            amount, CurrentExperience, required, levelsGained, worldPosition, sourceSprite));
    }

    public void TakeDamage(int amount)
    {
        if (IsDead || amount <= 0) return;
        if (HasInfiniteEnergy) return;
        if(Items!=null&&Items.Invulnerability>0)return;
        if(rockEffects!=null&&rockEffects.AbsorbHit()){Items?.ShieldAbsorbed();return;}
        int before=CurrentHealth;
        int next=Mathf.Max(0,CurrentHealth-amount);
        if(next==0&&Items!=null&&Items.PreventDeath())next=1;
        CurrentHealth=next;
        Items?.TrimStoneHearts(next);
        if (IsDead)
        {
            // Capture the current frame, including a hit during an unfinished step.
            UpdateDepth();
            finalDestroyedBlocks = rockSpawner != null ? rockSpawner.DestroyedRockCount : 0;
            FinalLevel = Level;
            SetRunPhase(RunPhase.Finished);
        }
        else if(CurrentHealth<before)Items?.HealthLost();
        Damaged?.Invoke();
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        if (IsDead) Died?.Invoke();
    }

    public void RestoreHealth()
    {
        CurrentHealth = MaxHealth;
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
    }

    private void BindRockSpawner()
    {
        if (subscribedRockSpawner == rockSpawner) return;
        if (subscribedRockSpawner != null)
            subscribedRockSpawner.RockDestroyed -= HandleRockDestroyed;

        subscribedRockSpawner = rockSpawner;
        if (subscribedRockSpawner != null)
            subscribedRockSpawner.RockDestroyed += HandleRockDestroyed;
    }

    private void HandleRockDestroyed(RockDestroyedInfo info)
    {
        if(info.RewardsResolved)return;
        int bonus=rockEffects!=null?rockEffects.ProcessDestroyed(info):0;
        int amount = Mathf.Max(0, info.BaseExperience+bonus) * experiencePerRock;
        if(amount<=0)return;
        AddExperience(amount, info.WorldPosition, info.Sprite);
    }
    public void GrantRockExperience(RockDestroyedInfo info,float multiplier)
    {
        double raw=(double)Mathf.Max(0,info.BaseExperience)*experiencePerRock*Math.Round(Mathf.Max(1,multiplier),6)+fractionalExperience;
        int amount=(int)Math.Min(int.MaxValue,Math.Floor(raw+1e-8));fractionalExperience=Math.Max(0,raw-amount);
        if(amount>0)AddExperience(amount,info.WorldPosition,info.Sprite);
    }

    private int CalculateExperienceRequirement(int level)
    {
        long requirement = (long)startingExperienceRequirement
            + (long)Mathf.Max(0, level - 1) * experienceRequirementGrowth;
        return (int)Math.Min(int.MaxValue, Math.Max(1L, requirement));
    }

    private void OnValidate()
    {
        maxMoves = Mathf.Max(1, maxMoves);
        moveRecoveryTime = Mathf.Max(0.1f, moveRecoveryTime);
        movementSpeed = Mathf.Max(0.1f, movementSpeed);
        criticalHitChancePercent = Mathf.Clamp(
            criticalHitChancePercent,
            0f,
            MaxCriticalHitChancePercent);
        drillDamage = Mathf.Clamp(drillDamage, 1, MaxDrillDamage);
        experiencePerRock = Mathf.Clamp(experiencePerRock, 1, MaxExperiencePerRock);
        rareRockChancePercent = Mathf.Clamp(
            rareRockChancePercent,
            0f,
            MaxRareRockChancePercent);
        startingExperienceRequirement = Mathf.Max(1, startingExperienceRequirement);
        experienceRequirementGrowth = Mathf.Max(0, experienceRequirementGrowth);
        maxHealth = Mathf.Clamp(maxHealth, 1, MaxHealthValue);
        penetrationChancePercent = Mathf.Clamp(
            penetrationChancePercent,
            0f,
            MaxPenetrationChancePercent);
    }
}
