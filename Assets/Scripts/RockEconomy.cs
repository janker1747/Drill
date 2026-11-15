using System;
using System.Collections.Generic;
using UnityEngine;

public interface IRockEconomyStorage { string Load(); void Save(string json); }

public sealed class PlayerPrefsRockEconomyStorage : IRockEconomyStorage
{
    private const string Key = "Drill.RockEconomy.v1";
    public string Load() => PlayerPrefs.GetString(Key, "");
    // One record makes balance, ownership and the paid-run marker one save operation.
    public void Save(string json) { PlayerPrefs.SetString(Key, json); PlayerPrefs.Save(); }
}

public sealed class RockProgression
{
    public const int MaxOptionalRocks = 4;
    internal const int ContinuousDriveId = 3;
    internal const int TutorialRockId = 7;
    internal const string TutorialArtifactId = "item_05";
    internal const int TutorialStarterCoins = 365;
    [Serializable] private sealed class Preference { public int id; public bool owned, enabled; }
    [Serializable] private sealed class UpgradePreference { public string id; public int level; }
    [Serializable] private sealed class SaveData
    {
        public int version = 1;
        public int tutorialVersion;
        public bool tutorialCompleted;
        public bool tutorialAfterFirstRun;
        public int tutorialStarterBonus;
        public bool tutorialWorkshopFinished;
        public bool rocketTutorialSeen;
        public bool tutorialRocksEnabled;
        public int tutorialRocksSeen;
        public int startingRocksVersion;
        public int scanSlotsVersion,unlockedScanSlots;
        public int passiveModulesVersion;
        public List<int> scanSlots=new();
        public long balance;
        public long runSequence, paidRunNumber;
        public bool hasLastRun, lastRunWasRecord;
        public float lastDepth, bestDepth;
        public long lastCoins;
        public List<Preference> rocks = new();
        public List<string> artifacts = new();
        public List<UpgradePreference> upgrades = new();
        public List<string> hiredPilots = new();
        public int superMilestone;
        public bool continuousDriveUnlocked;
        public List<SuperPreference> superUpgrades = new();
        public string selectedPilot = "engineer";
    }
    [Serializable] private sealed class SuperPreference { public int id; public bool owned, enabled; }
    private readonly IRockEconomyStorage storage;
    private readonly RockCatalog catalog;
    private readonly ArtifactCatalog artifactCatalog;
    private readonly ScanSlotCatalog slotCatalog;
    private SaveData data;
    public long Balance => data.balance;
    public bool TrySpend(long amount)
    {
        if(amount<0||Balance<amount)return false;
        data.balance-=amount;Save();return true;
    }
    public string SelectedPilot => string.IsNullOrEmpty(data.selectedPilot) ? "engineer" : data.selectedPilot;
    public bool IsPilotHired(string id) => id == "engineer" || (!string.IsNullOrEmpty(id) && data.hiredPilots.Contains(id));
    public bool HirePilot(string id, int price)
    {
        if (string.IsNullOrEmpty(id) || IsPilotHired(id) || price < 0 || Balance < price) return false;
        data.balance -= price; data.hiredPilots.Add(id); data.selectedPilot = id; Save(); return true;
    }
    public bool SelectPilot(string id)
    {
        if (!IsPilotHired(id)) return false;
        if (SelectedPilot == id) return true;
        data.selectedPilot = id; Save(); return true;
    }
    public bool HasLastRun => data.hasLastRun;
    public bool TutorialCompleted=>data.tutorialCompleted;
    public bool TutorialAfterFirstRun=>data.tutorialAfterFirstRun;
    internal int TutorialStarterBonus=>data.tutorialStarterBonus;
    internal bool TutorialWorkshopFinished=>data.tutorialWorkshopFinished;
    internal bool RocketTutorialSeen=>data.rocketTutorialSeen;
    internal bool TutorialRocksEnabled=>data.tutorialRocksEnabled||!data.tutorialCompleted;
    internal int TutorialRocksSeen=>data.tutorialRocksSeen;
    internal void MarkRocketTutorialSeen()
    {
        if(data.rocketTutorialSeen)return;
        data.rocketTutorialSeen=true;Save();
    }
    internal void MarkTutorialRockSeen(int typeId)
    {
        data.tutorialRocksSeen|=1<<typeId;Save();
    }
    internal void MarkTutorialWorkshopFinished()
    {
        if(data.tutorialWorkshopFinished)return;
        data.tutorialWorkshopFinished=true;
        Save();
    }
    public void CompleteTutorial(){if(data.tutorialCompleted)return;data.tutorialCompleted=true;data.tutorialAfterFirstRun=false;data.tutorialRocksEnabled=true;data.tutorialVersion=1;Save();}
    public float LastDepth => data.lastDepth;
    public float BestDepth => data.bestDepth;
    public long LastCoins => data.lastCoins;
    public bool LastRunWasRecord => data.lastRunWasRecord;
    public int UnlockedScanSlots=>data.unlockedScanSlots;
    public int ScanSlotPrice(int index)=>slotCatalog!=null?slotCatalog.Price(index):ScanSlotCatalog.DefaultPrice(index);
    public int GetScanSlot(int index)=>index>=0&&index<UnlockedScanSlots?data.scanSlots[index]:0;
    public int EnabledOptionalCount
    {
        get
        {
            int count=0;for(int i=0;i<UnlockedScanSlots;i++)if(data.scanSlots[i]!=0)count++;
            return count;
        }
    }
    private static bool IsOptional(RockTypeDefinition type)
        => type != null && type.CanSpawn && type.Kind == RockTypeDefinition.BlockKind.Rock && !type.RequiredInPool;
    public event Action Changed;
    public RockProgression(RockCatalog catalog, IRockEconomyStorage storage, ArtifactCatalog artifactCatalog = null,ScanSlotCatalog slotCatalog=null)
    {
        this.catalog = catalog; this.storage = storage; this.artifactCatalog = artifactCatalog;
        this.slotCatalog=slotCatalog;
        try { string json = storage.Load(); data = string.IsNullOrEmpty(json) ? new SaveData() : JsonUtility.FromJson<SaveData>(json); }
        catch (ArgumentException) { data = new SaveData(); }
        data ??= new SaveData(); data.rocks ??= new List<Preference>(); data.balance = Math.Max(0, data.balance);
        data.artifacts ??= new List<string>();
        if(data.passiveModulesVersion<2&&artifactCatalog!=null)
        {
            // The catalog defines the three free modules. Keep recorded purchases
            // and earlier granted ownership, without unlocking extra paid modules.
            data.passiveModulesVersion=2;
        }
        data.upgrades ??= new List<UpgradePreference>();
        data.hiredPilots ??= new List<string>();
        data.superUpgrades ??= new List<SuperPreference>();
        data.runSequence = Math.Max(0, data.runSequence);
        data.paidRunNumber = Math.Clamp(data.paidRunNumber, 0, data.runSequence);
        data.lastDepth = SafeDepth(data.lastDepth);
        data.bestDepth = Mathf.Max(data.lastDepth, SafeDepth(data.bestDepth));
        data.lastCoins = Math.Max(0, data.lastCoins);
        // Existing players keep their normal entry flow; new and interrupted
        // tutorials retain their completion flag in the same progression save.
        if(data.tutorialVersion<1)
        {
            data.tutorialCompleted=data.hasLastRun||data.bestDepth>0||data.balance>0||data.artifacts.Count>0||data.upgrades.Count>0||data.hiredPilots.Count>0;
            data.tutorialVersion=1;
        }
        if(data.startingRocksVersion<1&&catalog.Find(2)?.UnlockedByDefault==true&&catalog.Find(3)?.UnlockedByDefault==true)
        {
            for(int id=2;id<=3;id++){var preference=GetOrAdd(catalog.Find(id));preference.owned=true;preference.enabled=true;}
            data.startingRocksVersion=1;
        }
        // Old research is retained. The first slot is free; paid capacity is new.
        data.scanSlots??=new List<int>();
        if(data.scanSlotsVersion<1)
        {
            int first=0;
            for(int i=0;i<catalog.Count;i++)
            {
                var t=catalog.Get(i);
                if(IsOptional(t)&&IsOwned(t)&&(Find(t.TypeId)?.enabled??t.EnabledByDefault)){first=t.TypeId;break;}
            }
            data.scanSlots.Clear();for(int i=0;i<MaxOptionalRocks;i++)data.scanSlots.Add(i==0?first:0);
            data.unlockedScanSlots=1;data.scanSlotsVersion=1;
        }
        data.unlockedScanSlots=Math.Clamp(data.unlockedScanSlots,1,MaxOptionalRocks);
        while(data.scanSlots.Count<MaxOptionalRocks)data.scanSlots.Add(0);
        if(data.scanSlots.Count>MaxOptionalRocks)data.scanSlots.RemoveRange(MaxOptionalRocks,data.scanSlots.Count-MaxOptionalRocks);
        var assigned=new HashSet<int>();
        for(int i=0;i<MaxOptionalRocks;i++)
        {
            var t=catalog.Find(data.scanSlots[i]);
            if(i>=UnlockedScanSlots||!IsOptional(t)||!IsOwned(t)||!assigned.Add(t.TypeId))data.scanSlots[i]=0;
        }
        for (int i = 0; i < catalog.Count; i++)
        {
            var type = catalog.Get(i);
            if (type == null) continue;
            if (type.RequiredInPool)
            {
                var preference = GetOrAdd(type);
                preference.owned = preference.enabled = true;
            }
        }
        bool playable = false;
        for (int i = 0; i < catalog.Count; i++)
        {
            var type = catalog.Get(i);
            playable |= type != null && type.CanSpawn && type.Kind == RockTypeDefinition.BlockKind.Rock && type.MinimumDepth <= 1 && IsEnabled(type);
        }
        if (!playable)
        {
            for (int i = 0; i < catalog.Count; i++)
            {
                var type = catalog.Get(i);
                if (type == null || !type.CanSpawn || type.Kind != RockTypeDefinition.BlockKind.Rock || type.MinimumDepth > 1 || !IsOwned(type)) continue;
                GetOrAdd(type).enabled = true; break;
            }
        }
    }
    private Preference Find(int id)
    {
        foreach (var item in data.rocks) if (item != null && item.id == id) return item;
        return null;
    }
    public bool IsOwned(RockTypeDefinition type) => type != null && (type.RequiredInPool || type.UnlockedByDefault || Find(type.TypeId)?.owned == true);
    public bool IsEnabled(RockTypeDefinition type)
    {
        if(!IsOwned(type))return false;
        if(type.RequiredInPool)return true;
        if(IsOptional(type))return FindScanSlot(type.TypeId)>=0;
        return Find(type.TypeId)?.enabled??type.EnabledByDefault;
    }
    public int FindScanSlot(int id)
    {if(id<=0)return -1;for(int i=0;i<UnlockedScanSlots;i++)if(data.scanSlots[i]==id)return i;return -1;}
    public bool TryUnlockScanSlot(int index)
    {
        if(index!=UnlockedScanSlots||index>=MaxOptionalRocks)return false;
        int price=ScanSlotPrice(index);if(price<1||Balance<price)return false;
        data.balance-=price;data.unlockedScanSlots++;Save();return true;
    }
    public bool TryAssignScanSlot(int index,int id)
    {
        if(index<0||index>=UnlockedScanSlots)return false;
        var type=catalog.Find(id);if(id!=0&&(!IsOptional(type)||!IsOwned(type)))return false;
        int previous=data.scanSlots[index];if(previous==id)return true;
        int other=FindScanSlot(id);if(other>=0)data.scanSlots[other]=previous;
        data.scanSlots[index]=id;Save();return true;
    }
    private Preference GetOrAdd(RockTypeDefinition type)
    {
        Preference item = Find(type.TypeId);
        if (item != null) return item;
        item = new Preference { id = type.TypeId, owned = IsOwned(type), enabled = type.EnabledByDefault };
        data.rocks.Add(item); return item;
    }
    public bool TryBuy(int id)
    {
        var type = catalog.Find(id);
        if (type == null || !type.CanSpawn || !type.Purchasable || IsOwned(type) || Balance < type.UnlockPrice) return false;
        var pref = GetOrAdd(type);
        data.balance -= type.UnlockPrice; pref.owned = true; pref.enabled = false;
        Save(); return true;
    }
    // Existing stone purchases are the same permanent research record; no save reset.
    public bool TryResearch(int id) => TryBuy(id);
    public bool IsArtifactOwned(string id) => !string.IsNullOrEmpty(id) && (artifactCatalog?.Find(id)?.UnlockedByDefault==true || data.artifacts.Contains(id));
    public static int SuperDepth(int id)=>id switch {0=>5000,1=>10000,2=>15000,ContinuousDriveId=>6000,_=>int.MaxValue};
    public static int SuperPrice(int id)=>id switch {0=>5000,1=>12000,2=>25000,ContinuousDriveId=>6000,_=>int.MaxValue};
    public bool SuperUnlocked(int id)
    {
        if(id==ContinuousDriveId)
            return data.continuousDriveUnlocked||data.bestDepth>=SuperDepth(id)||data.superMilestone>=2;
        return id>=0&&id<3&&(data.bestDepth>=SuperDepth(id)||data.superMilestone>=id+1);
    }
    private SuperPreference Super(int id){foreach(var p in data.superUpgrades)if(p!=null&&p.id==id)return p;return null;}
    public bool SuperOwned(int id)=>Super(id)?.owned==true;
    public bool SuperEnabled(int id)=>Super(id)?.enabled==true&&SuperOwned(id);
    public bool RecordSuperDepth(float depth)
    {
        int milestone=depth>=15000?3:depth>=10000?2:depth>=5000?1:0;
        bool unlockDrive=depth>=SuperDepth(ContinuousDriveId)&&!SuperUnlocked(ContinuousDriveId);
        if(milestone<=data.superMilestone&&!unlockDrive)return false;
        data.superMilestone=Math.Max(data.superMilestone,milestone);
        if(unlockDrive)data.continuousDriveUnlocked=true;
        Save();return true;
    }
    public bool BuySuper(int id)
    {
        if(!SuperUnlocked(id)||SuperOwned(id)||Balance<SuperPrice(id))return false;
        var p=Super(id);if(p==null){p=new SuperPreference{id=id};data.superUpgrades.Add(p);}
        data.balance-=SuperPrice(id);p.owned=p.enabled=true;Save();return true;
    }
    public bool EnableSuper(int id,bool enabled)
    {var p=Super(id);if(p==null||!p.owned)return false;if(p.enabled==enabled)return true;p.enabled=enabled;Save();return true;}
    public int UpgradeLevel(PlayerUpgradeStat stat)
    {string id=stat.ToString();foreach(var item in data.upgrades)if(item!=null&&item.id==id)return Math.Max(0,item.level);return 0;}
    public bool TryBuyUpgrade(PlayerUpgradeCatalog catalog,PlayerUpgradeStat stat)
    {
        var entry=catalog!=null?catalog.Find(stat):null;int level=UpgradeLevel(stat);
        if(entry==null||entry.step<=0||float.IsNaN(entry.step)||float.IsInfinity(entry.step)||entry.IsAtLevelLimit(level))return false;
        long price=entry.Price(level);if(Balance<price)return false;
        UpgradePreference preference=null;foreach(var item in data.upgrades)if(item!=null&&item.id==entry.Id){preference=item;break;}
        if(preference==null){preference=new UpgradePreference{id=entry.Id};data.upgrades.Add(preference);}
        data.balance-=price;preference.level=level+1;Save();return true;
    }
    public bool TryUnlockArtifact(string id)
    {
        var artifact = artifactCatalog != null ? artifactCatalog.Find(id) : null;
        if(artifact==null || !artifact.Purchasable || IsArtifactOwned(id) || Balance<artifact.UnlockPrice)return false;
        data.balance -= artifact.UnlockPrice;
        data.artifacts.Add(id);
        Save();return true;
    }
    public bool TrySetEnabled(int id, bool enabled)
    {
        var type = catalog.Find(id);
        if (type == null || !type.CanSpawn || !IsOwned(type) || type.Kind != RockTypeDefinition.BlockKind.Rock) return false;
        if (type.RequiredInPool) return enabled;
        if(IsOptional(type))
        {
            int existing=FindScanSlot(id);
            if(!enabled)return existing<0||TryAssignScanSlot(existing,0);
            if(existing>=0)return true;
            for(int i=0;i<UnlockedScanSlots;i++)if(data.scanSlots[i]==0)return TryAssignScanSlot(i,id);
            return false;
        }
        if (!enabled)
        {
            bool other = false;
            for (int i = 0; i < catalog.Count; i++)
            {
                var candidate = catalog.Get(i);
                other |= candidate != null && candidate.TypeId != id && candidate.CanSpawn && candidate.Kind == RockTypeDefinition.BlockKind.Rock
                    && candidate.MinimumDepth <= 1 && IsEnabled(candidate);
            }
            if (!other) return false;
        }
        if (IsEnabled(type) == enabled) return true;
        GetOrAdd(type).enabled = enabled; Save(); return true;
    }
    public RunRockInventory BeginRun()
    {
        if (data.runSequence == long.MaxValue) throw new InvalidOperationException("Run sequence exhausted.");
        data.runSequence++;
        storage.Save(JsonUtility.ToJson(data));
        return new RunRockInventory(catalog, data.runSequence);
    }
    private static float SafeDepth(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0 : Mathf.Max(0, value);
    public bool Settle(RunRockInventory run, float depth = 0)
        => Settle(run, depth, false);
    internal bool Settle(RunRockInventory run, float depth, bool firstRunTutorial)
    {
        if (run == null || !run.Frozen || run.RunNumber <= data.paidRunNumber || run.RunNumber > data.runSequence) return false;
        data.balance = Balance > long.MaxValue - run.Coins ? long.MaxValue : Balance + run.Coins;
        if(firstRunTutorial)ApplyTutorialStarterBonus();
        data.lastDepth = SafeDepth(depth);
        data.lastCoins = run.Coins;
        data.lastRunWasRecord = data.lastDepth > data.bestDepth;
        data.bestDepth = Mathf.Max(data.bestDepth, data.lastDepth);
        data.hasLastRun = true;
        data.paidRunNumber = run.RunNumber; Save(); return true;
    }
    internal void ResumeFirstRunTutorial()
    {
        if((data.hasLastRun||data.tutorialAfterFirstRun)&&ApplyTutorialStarterBonus())Save();
    }
    private bool ApplyTutorialStarterBonus()
    {
        if(data.tutorialCompleted||data.tutorialStarterBonus>0)return false;
        data.tutorialAfterFirstRun=true;
        data.tutorialStarterBonus=TutorialStarterCoins;
        data.balance=Math.Min(data.balance,long.MaxValue-TutorialStarterCoins)+TutorialStarterCoins;
        return true;
    }
    private void Save() { storage.Save(JsonUtility.ToJson(data)); Changed?.Invoke(); }
}

[DefaultExecutionOrder(-200)]
public sealed class RockEconomy : MonoBehaviour
{
    [SerializeField] private RockCatalog catalog;
    [SerializeField] private ArtifactCatalog artifacts;
    [SerializeField] private ScanSlotCatalog scanSlotCatalog;
    [SerializeField] private PlayerSystem player;
    [SerializeField] private RockGridSpawner spawner;
    public RockCatalog Catalog => catalog;
    public ArtifactCatalog Artifacts => artifacts;
    public RockProgression Progression { get; private set; }
    public RunRockInventory Inventory { get; private set; }
    public event Action Settled;
    public void Initialize(RockCatalog source, IRockEconomyStorage storage, ArtifactCatalog artifactSource = null)
    {
        if (Progression != null) return;
        catalog = source;
        if(artifactSource!=null)artifacts=artifactSource;
        Progression = new RockProgression(source, storage, artifacts,scanSlotCatalog);
        Inventory = Progression.BeginRun();
    }
    private void Awake()
    {
        if (catalog != null && Progression == null) Initialize(catalog, new PlayerPrefsRockEconomyStorage());
        if (player == null) player = FindFirstObjectByType<PlayerSystem>();
        if (spawner == null) spawner = FindFirstObjectByType<RockGridSpawner>();
    }
    private void OnEnable()
    {
        if (spawner != null) spawner.RockDestroyed += Record;
        if (player != null) player.Died += FinishRun;
    }
    private void OnDisable()
    {
        if (spawner != null) spawner.RockDestroyed -= Record;
        if (player != null) player.Died -= FinishRun;
    }
    private void Record(RockDestroyedInfo info)
    {
        if(info.RewardsResolved)return;
        RecordResolved(info);
    }
    public void RecordResolved(RockDestroyedInfo info)
    {
        var type = catalog != null ? catalog.Find(info.TypeId) : null;
        if (type != null) Inventory?.Record(info.TypeId, info.VariantIndex, type.CoinValue+info.BonusCoins);
    }
    public void FinishRun()
    {
        if (Inventory == null || Inventory.Frozen) return;
        player?.GetComponent<PlayerRockEffects>()?.CashOutCombo();
        Inventory.Freeze();
        Progression.Settle(Inventory, player != null ? player.MaximumDepth : 0,
            player!=null&&player.GetComponent<FirstRunTutorial>()!=null);
        Settled?.Invoke();
    }
}
