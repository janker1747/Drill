using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RunItemController : MonoBehaviour
{
    [SerializeField] private PlayerSystem player;
    [SerializeField] private RockGridSpawner grid;
    [SerializeField] private RockEconomy economy;
    [SerializeField] private PlayerRockEffects rockEffects;
    [SerializeField] private PilotDefinition pilot;
    [SerializeField] private KatokRunBonuses opponent;
    private System.Random jammerRandom;
    public KatokRunBonuses Opponent
    {
        get
        {
            if(opponent==null||opponent.Player!=player)
                foreach(var source in FindObjectsByType<KatokRunBonuses>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(source.Player==player){opponent=source;break;}
            return opponent!=null&&opponent.Player==player?opponent:null;
        }
    }
    public RunItemInventory Inventory {get;}=new RunItemInventory();
    public RunItemModifiers Modifiers {get;private set;}=RunItemModifiers.Default;
    public PlayerSystem Player=>player;
    public RockGridSpawner Grid=>grid;
    public RockEconomy Economy=>economy;
    public PlayerRockEffects RockEffects=>rockEffects;
    public PilotDefinition Pilot=>pilot;
    public void SetPilot(PilotDefinition value) { if (value != null) pilot = value; }
    public bool IsResolving=>resolutionDepth>0;
    public float Invulnerability {get;private set;}
    public RockEffectKind LastPositiveEffect {get;private set;}
    public bool CopyPrepared {get;internal set;}
    public event Action Changed;
    public event Action<int> ItemTaken;
    public event Action<int> ItemActivated;
    public void ShowItemEffect(int number)=>ItemActivated?.Invoke(number);
    private System.Random combatRandom;
    private int resolutionDepth;
    private float speedRemaining,speedBonus;
    public float SpeedRemaining=>speedRemaining;
    private bool dashHitUsed;
    private double fractionalCoins;
    private struct RockMemory {public RockTarget Target;public int DirectHits;public bool RepeatReady,RepeatUsed;}
    private readonly RockMemory[] memories=new RockMemory[1024];
    private int memoryCursor;
    private struct PendingHit {public RockTarget Target;public float Remaining;public int Damage;public byte Kind;}
    private readonly PendingHit[] pending=new PendingHit[2048];
    public int PendingHitCount {get;private set;}
    public int ShieldCapacity=>Has(29)?2:1;
    public bool Has(int n)=>Inventory.Find(n)!=null;
    public float Amount(int n)=>Inventory.Find(n)?.Settings.amount??0;
    public ItemRankSettings Settings(int n)=>Inventory.Find(n)?.Settings??default;
    public int ChargeBonus=>Mathf.RoundToInt(Amount(37));
    public bool HasExplosion=>Has(21)||HasRockEffect(RockEffectKind.Explosion)||(pilot!=null&&pilot.Panel==PilotDefinition.PanelKind.Explosion);
    public bool HasArea=>HasExplosion||Has(7)||Has(22)||Has(27)||Has(35)||HasRockEffect(RockEffectKind.Beam);

    private void Awake()
    {
        if(player==null)player=GetComponent<PlayerSystem>();
        if(rockEffects==null)rockEffects=GetComponent<PlayerRockEffects>();
        if(grid==null)grid=FindFirstObjectByType<RockGridSpawner>();
        if(economy==null)economy=FindFirstObjectByType<RockEconomy>();
        combatRandom=new System.Random(unchecked(Environment.TickCount^GetInstanceID()));
        jammerRandom=new System.Random(unchecked(Environment.TickCount*31+GetInstanceID()));
    }
    public void RefreshCapacity()
    {
        if(player==null)return;
        int bonuses=player.BonusSlotCapacity,attachments=player.AttachmentSlotCapacity;
        if(Inventory.BonusCapacity==bonuses&&Inventory.AttachmentCapacity==attachments)return;
        Inventory.SetCapacities(bonuses,attachments);
        Changed?.Invoke();
    }
    private void OnEnable(){if(player!=null){player.Died+=Clear;player.DepthChanged+=DepthChanged;player.UpgradesChanged+=RefreshCapacity;}RefreshCapacity();}
    private void OnDisable(){if(player!=null){player.Died-=Clear;player.DepthChanged-=DepthChanged;player.UpgradesChanged-=RefreshCapacity;}Clear();}
    private void Update(){if(player!=null&&player.IsPlaying&&!player.IsDead&&Time.timeScale>0&&Time.deltaTime>0)Advance(Time.deltaTime);}
    public void Advance(float seconds)
    {
        if(seconds<=0)return;
        Invulnerability=Mathf.Max(0,Invulnerability-seconds);
        for(int i=0;i<Inventory.Count;i++){var slot=Inventory.Get(i);slot.Cooldown=Mathf.Max(0,slot.Cooldown-seconds);}
        if(speedRemaining>0){speedRemaining=Mathf.Max(0,speedRemaining-seconds);if(speedRemaining==0){speedBonus=0;player.NotifyTemporarySpeedChanged();}}
        for(int i=0;i<pending.Length&&PendingHitCount>0;i++)
        {
            if(pending[i].Kind==0)continue;
            pending[i].Remaining-=seconds;
            if(pending[i].Remaining>0)continue;
            PendingHit hit=pending[i];pending[i]=default;PendingHitCount--;
            if(grid!=null&&grid.Matches(hit.Target))SecondaryHit(hit.Target,hit.Damage,false);
        }
    }
    public bool TryTake(ArtifactDefinition item)
    {
        RefreshCapacity();
        if(player==null||player.IsDead||!Inventory.CanTake(item)||!MeetsRequirements(item))return false;
        if(item.ItemNumber==PassiveModuleCatalog.AntennaNumber&&!Opponent.TryJamRandomBonus(jammerRandom,out _))return false;
        int oldMoves=player.MaxMoves,oldHealth=player.MaxHealth;
        if(!Inventory.TryTake(item))return false;
        var slot=Inventory.Find(item.ItemNumber);
        if(item.ItemNumber==20&&slot.Rank==1)slot.Counter=Mathf.FloorToInt(player.MaximumDepth/100);
        Recalculate();
        player.ItemsChanged(oldMoves,oldHealth);
        Changed?.Invoke();ItemTaken?.Invoke(item.ItemNumber);
        if(item.ItemNumber==PassiveModuleCatalog.AntennaNumber)ShowItemEffect(item.ItemNumber);
        return true;
    }
    private void Recalculate()
    {
        var stats=CalculateModifiers();
        Modifiers=stats;
        if(grid!=null)grid.SetOptionalWeightMultiplier(stats.OreWeight);
    }
    private RunItemModifiers CalculateModifiers(ArtifactDefinition replacement=null,int rank=1)
    {
        var stats=RunItemModifiers.Default;
        for(int i=0;i<Inventory.Count;i++)
        {
            var slot=Inventory.Get(i);if(replacement!=null&&slot.Number==replacement.ItemNumber)continue;
            RunItemEffectRegistry.Get(slot.Number).Accumulate(slot,ref stats);
        }
        if(replacement!=null){var next=new RunItemSlot{Definition=replacement,Rank=rank};RunItemEffectRegistry.Get(next.Number).Accumulate(next,ref stats);}
        return stats;
    }
    public string StatPreview(ArtifactDefinition item,int rank)
    {
        if(!PassiveModuleCatalog.Contains(item.ItemNumber))return "";
        var next=CalculateModifiers(item,rank);bool english=DrillLanguage.IsEnglish;
        if(item.ItemNumber==5||item.ItemNumber==36)
        {int future=player.MaxMovesWith(next);string value=future.ToString();if(future<player.MaxMoves)value=RunItemDescriptions.Penalty(value);return "\n"+(english?"Move capacity: ":"Запас ходов: ")+player.MaxMoves+" → "+value;}
        if(item.ItemNumber==10||item.ItemNumber==23)
        {float future=player.RecoveryTimeWith(next);string value=future.ToString("0.##");if(future>player.MoveRecoveryTime+.00001f)value=RunItemDescriptions.Penalty(value);return "\n"+(english?"Move recovery: ":"Восстановление хода: ")+player.MoveRecoveryTime.ToString("0.##")+" → "+value+(english?" s":" с");}
        return "";
    }
    public bool HasRockEffect(RockEffectKind kind)
    {
        if(economy?.Catalog==null)return false;
        for(int i=0;i<economy.Catalog.Count;i++){var t=economy.Catalog.Get(i);if(t!=null&&t.Effect==kind&&economy.Progression.IsEnabled(t))return true;}
        return false;
    }
    public bool MeetsRequirements(ArtifactDefinition item)
    {
        if(item.ItemNumber==PassiveModuleCatalog.AntennaNumber)
        {var target=Opponent;if(target==null||target.IsSpinning||target.Run==null||target.Run.OwnedBonusCount==0)return false;}
        var r=item.Requirements;
        if((r&ItemRequirement.Dash)!=0&&(pilot==null||!pilot.HasDashPanels))return false;
        if((r&ItemRequirement.OptionalRocks)!=0&&(economy?.Progression==null||economy.Progression.EnabledOptionalCount==0))return false;
        if((r&ItemRequirement.Shield)!=0&&!HasRockEffect(RockEffectKind.Shield))return false;
        if((r&ItemRequirement.AreaAttack)!=0&&!HasArea)return false;
        if((r&ItemRequirement.Explosion)!=0&&!HasExplosion)return false;
        if((r&ItemRequirement.Health)!=0&&player.MaxHealth<2)return false;
        if((r&ItemRequirement.TimedRock)!=0&&!HasRockEffect(RockEffectKind.Speed)&&!HasRockEffect(RockEffectKind.Shield)&&!HasRockEffect(RockEffectKind.MoneyCombo))return false;
        if((r&ItemRequirement.ChargedRock)!=0&&!HasRockEffect(RockEffectKind.Luck)&&!HasRockEffect(RockEffectKind.Gold)&&!HasRockEffect(RockEffectKind.FreeSteps))return false;
        if((r&ItemRequirement.EffectRock)!=0&&!HasAnyEffectRock())return false;
        if(item.ItemNumber==40&&!HasSupportedRock())return false;
        var existing=Inventory.Find(item.ItemNumber);
        if(item.ItemNumber==26&&existing!=null&&existing.Used)return false;
        if(item.ItemNumber==10)
        {
            float next=player.PermanentRecoveryTime*(1-item.Rank(existing!=null?existing.Rank+1:1).amount);
            if(Mathf.Max(PlayerSystem.MinMoveRecoveryTime,next)>=player.MoveRecoveryTime-.00001f)return false;
        }
        if(item.ItemNumber==15&&player.CriticalHitChancePercent>=100)return false;
        return true;
    }
    private bool HasSupportedRock()
    {for(int i=1;i<=15;i++)if(CanCopyEffect((RockEffectKind)i)&&HasRockEffect((RockEffectKind)i))return true;return false;}
    private bool HasAnyEffectRock()
    {for(int i=1;i<=15;i++)if(HasRockEffect((RockEffectKind)i))return true;return false;}
    public static bool IsPositive(RockEffectKind k)=>k==RockEffectKind.Charge||k==RockEffectKind.MoneyCombo||k==RockEffectKind.Meteor||k==RockEffectKind.Shield||k==RockEffectKind.Speed||k==RockEffectKind.Luck||k==RockEffectKind.Gold||k==RockEffectKind.FreeSteps||k==RockEffectKind.Stabilizer;
    public static bool CanCopyEffect(RockEffectKind k)=>IsPositive(k)&&k!=RockEffectKind.MoneyCombo;
    public float ModifySpeed(float speed)=>speed*(1+speedBonus);
    public void GiveSpeed(float amount,float duration)
    {speedBonus=Mathf.Max(speedBonus,amount);speedRemaining=Mathf.Max(speedRemaining,duration);player.NotifyTemporarySpeedChanged();}
    public void Protect(float seconds)=>Invulnerability=Mathf.Max(Invulnerability,seconds);
    private int Memory(RockTarget target)
    {
        for(int i=0;i<memories.Length;i++)if(memories[i].Target.Equals(target)&&target.IsValid)return i;
        int index=memoryCursor++%memories.Length;memories[index]=new RockMemory{Target=target};return index;
    }
    public bool TryPayStep(Vector3 targetPosition,out bool paid,out bool freeRepeat)
    {
        paid=freeRepeat=false;
        if(player!=null&&player.HasInfiniteEnergy)return true;
        if(Has(4)&&grid!=null&&grid.TryCaptureRock(targetPosition,out RockTarget target))
        {
            int i=Memory(target);
            if(memories[i].RepeatReady&&!memories[i].RepeatUsed)
            {memories[i].RepeatReady=false;memories[i].RepeatUsed=true;freeRepeat=true;return true;}
        }
        bool free=rockEffects!=null&&rockEffects.FreeSteps>0;
        if(!player.TrySpendMove())return false;
        paid=!free;return true;
    }
    public void StockEmptied()
    {var s=Inventory.Find(8);if(s!=null&&s.Cooldown<=0){s.Cooldown=s.Settings.cooldown;player.RecoverMoves(Mathf.RoundToInt(s.Settings.amount));ShowItemEffect(8);}}
    public void BeginDash()=>dashHitUsed=false;
    public RockHitResult Attack(Vector3 position,Vector2Int direction,bool dashing,int movesBeforePayment,bool freeRepeat,bool forceBreak=false)
    {
        if(grid==null||!grid.TryCaptureRock(position,out RockTarget target))return default;
        resolutionDepth++;
        try
        {
            var attack=new ItemAttackContext{Target=target,Position=position,Direction=direction,Damage=player.DrillDamage,
                MovesBeforePayment=movesBeforePayment,Dashing=dashing,FirstDashHit=dashing&&!dashHitUsed,FreeRepeat=freeRepeat};
            if(dashing)dashHitUsed=true;
            for(int i=0;i<Inventory.Count;i++){var s=Inventory.Get(i);RunItemEffectRegistry.Get(s.Number).ModifyAttack(this,s,ref attack);}
            attack.Critical=combatRandom.NextDouble()<player.CriticalHitChance;
            if(attack.Critical&&Has(15))ShowItemEffect(15);
            if(attack.Critical)attack.Damage=(int)Math.Min(int.MaxValue,(long)attack.Damage*2);
            attack.Damage=rockEffects!=null?rockEffects.ConsumeAttackDamage(attack.Damage):attack.Damage;
            int memory=Memory(target);memories[memory].DirectHits++;
            var result=grid.HitRockAt(position,attack.Damage,false,direction,forceBreak);
            if(!result.Destroyed&&memories[memory].DirectHits==1&&Has(4)&&!memories[memory].RepeatUsed)memories[memory].RepeatReady=true;
            AfterHit(6,attack,result);AfterHit(7,attack,result);AfterHit(12,attack,result);AfterHit(22,attack,result);
            return result;
        }
        finally{resolutionDepth--;}
    }
    private void AfterHit(int number,ItemAttackContext attack,RockHitResult result)
    {var slot=Inventory.Find(number);if(slot!=null)RunItemEffectRegistry.Get(number).AfterHit(this,slot,attack,result);}
    private void AfterDestroyed(int number,ItemRockReward reward)
    {var slot=Inventory.Find(number);if(slot!=null)RunItemEffectRegistry.Get(number).AfterDestroyed(this,slot,reward);}
    public RockDestroyedInfo ResolveDestroyed(RockDestroyedInfo info)
    {
        if(player==null||player.IsDead)return info;
        resolutionDepth++;
        try
        {
            var type=economy?.Catalog?.Find(info.TypeId);
            var reward=new ItemRockReward{Info=info,Effect=type!=null?type.Effect:RockEffectKind.None,
                ExperienceBonus=rockEffects!=null?rockEffects.ConsumeExperienceBonus():0,CoinBonus=info.BonusCoins};
            if(!info.Secondary)
                for(int i=0;i<Inventory.Count;i++){var s=Inventory.Get(i);RunItemEffectRegistry.Get(s.Number).PrepareReward(this,s,ref reward);}
            int moduleCoins=0;
            if(!info.Secondary&&Modifiers.CoinBonusPercent>0&&type!=null)
            {
                moduleCoins=AccumulateCoinBonus(Mathf.Clamp(type.CoinValue+reward.CoinBonus,0,5),Modifiers.CoinBonusPercent,ref fractionalCoins);
                if(type.CoinValue+reward.CoinBonus>0)ShowItemEffect(17);
            }
            var resolved=new RockDestroyedInfo(info.WorldPosition,info.TypeId,info.Sprite,info.BaseExperience+reward.ExperienceBonus,
                info.VariantIndex,info.Secondary,info.Direction,reward.CoinBonus,true);
            economy?.RecordResolved(resolved);
            if(moduleCoins>0)economy?.Inventory?.AddBonus(moduleCoins);
            player.GrantRockExperience(resolved,info.Secondary?1:Modifiers.Experience);
            if(!info.Secondary&&Has(18)&&resolved.BaseExperience>0)ShowItemEffect(18);
            if(!info.Secondary)
            {
                rockEffects?.ApplyDestroyedEffect(info);
                // Resource/copy effects precede generated attacks, independent of acquisition order.
                AfterDestroyed(28,reward);AfterDestroyed(38,reward);AfterDestroyed(40,reward);
                AfterDestroyed(21,reward);AfterDestroyed(35,reward);
                if(CanCopyEffect(reward.Effect))LastPositiveEffect=reward.Effect;
            }
            return resolved;
        }
        finally{resolutionDepth--;}
    }
    public void SuccessfulStep(bool paid)
    {if(!paid)return;for(int i=0;i<Inventory.Count;i++){var s=Inventory.Get(i);RunItemEffectRegistry.Get(s.Number).PaidStep(this,s);}}
    public bool PreventDeath()
    {
        var s=Inventory.Find(26);if(s==null||s.Used)return false;
        s.Used=true;Protect(s.Settings.duration);Changed?.Invoke();ShowItemEffect(26);return true;
    }
    public void HealthLost()
    {
        resolutionDepth++;
        try{for(int i=0;i<Inventory.Count;i++){var s=Inventory.Get(i);RunItemEffectRegistry.Get(s.Number).HealthLost(this,s);}}
        finally{resolutionDepth--;}
    }
    public void ShieldAbsorbed()
    {
        if(Has(29)){Protect(Settings(29).duration);ShowItemEffect(29);}
        var s=Inventory.Find(30);if(s!=null&&s.Cooldown<=0){s.Cooldown=s.Settings.cooldown;GiveSpeed(s.Settings.amount,s.Settings.duration);ShowItemEffect(30);}
    }
    private void DepthChanged(float depth)
    {var s=Inventory.Find(20);if(s==null)return;int band=Mathf.FloorToInt(depth/100);if(band>s.Counter){economy?.Inventory?.AddBonus((long)(band-s.Counter)*Mathf.RoundToInt(s.Settings.amount));s.Counter=band;ShowItemEffect(20);}}
    public void QueueHit(RockTarget target,int damage,float delay,byte kind)
    {
        if(!target.IsValid)return;
        if(kind==1)for(int i=0;i<pending.Length;i++)if(pending[i].Kind==1&&pending[i].Target.Equals(target))return;
        for(int i=0;i<pending.Length;i++)if(pending[i].Kind==0)
        {pending[i]=new PendingHit{Target=target,Damage=damage,Remaining=delay,Kind=kind};PendingHitCount++;return;}
        // Preserve gameplay damage even at the fixed queue's defensive ceiling.
        if(grid.Matches(target))SecondaryHit(target,damage,false);
    }
    public void SecondaryHit(RockTarget target,int damage,bool areaBonus=true)
    {if(grid==null||player.IsDead||!grid.Matches(target))return;Vector3 p=grid.WorldAt(target.Cell);grid.HitRockAt(p,damage+(areaBonus?Modifiers.AreaDamage:0),true);rockEffects?.ShowImpact(p);}
    public void HitOffset(Vector3 origin,Vector2Int offset,int damage)
    {if(grid==null)return;Vector2 s=grid.CellSize;Vector3 p=origin+new Vector3(offset.x*s.x,offset.y*s.y,0);if(grid.TryCaptureRock(p,out RockTarget t))SecondaryHit(t,damage);}
    public void Beam(Vector3 origin,Vector2Int direction,int damage)
    {if(direction==Vector2Int.zero)direction=Vector2Int.down;for(int i=1;i<=3;i++)HitOffset(origin,direction*i,damage);}
    public void Explosion(Vector3 origin,int damage)
    {
        if(grid==null||player.IsDead)return;
        rockEffects?.ShowPulse(origin);
        var echo=Inventory.Find(33);bool repeat=echo!=null&&echo.Cooldown<=0;
        if(repeat){echo.Cooldown=echo.Settings.cooldown;ShowItemEffect(33);}
        var diagonals=Inventory.Find(32);if(diagonals!=null)ShowItemEffect(32);
        for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
        {
            if(x==0&&y==0)continue;
            bool diagonal=x!=0&&y!=0;if(diagonal&&diagonals==null)continue;
            Vector2 size=grid.CellSize;Vector3 p=origin+new Vector3(x*size.x,y*size.y,0);
            if(!grid.TryCaptureRock(p,out RockTarget target))continue;
            SecondaryHit(target,diagonal?Mathf.RoundToInt(diagonals.Settings.amount):damage);
            if(repeat&&grid.Matches(target))QueueHit(target,Mathf.RoundToInt(echo.Settings.amount)+Modifiers.AreaDamage,echo.Settings.duration,2);
        }
        var speed=Inventory.Find(34);if(speed!=null&&speed.Cooldown<=0){speed.Cooldown=speed.Settings.cooldown;GiveSpeed(speed.Settings.amount,speed.Settings.duration);ShowItemEffect(34);}
    }
    public void Clear()
    {
        Inventory.Clear();Array.Clear(pending,0,pending.Length);Array.Clear(memories,0,memories.Length);PendingHitCount=0;memoryCursor=0;
        speedRemaining=speedBonus=Invulnerability=0;fractionalCoins=0;CopyPrepared=false;LastPositiveEffect=RockEffectKind.None;Modifiers=RunItemModifiers.Default;
        if(grid!=null)grid.SetOptionalWeightMultiplier(1);
        Changed?.Invoke();
    }
    public static int AccumulateCoinBonus(int baseCoins,float percent,ref double remainder)
    {
        remainder+=Math.Max(0,baseCoins)*Math.Round(Math.Max(0,percent),6);
        int whole=(int)Math.Min(int.MaxValue,Math.Floor(remainder+1e-7));remainder-=whole;return whole;
    }
}
