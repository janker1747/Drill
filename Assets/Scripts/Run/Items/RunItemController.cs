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
    internal event Action<int,Vector3,Vector2Int> ItemFeedback;
    internal event Action DirectImpact;
    internal event Action<SpriteRenderer,float> LavaContact;
    internal const float ReassemblySeconds = .64f;
    private int stoneHearts;
    public bool IsStoneHeart(int index) => index>=0 && index<31 && (stoneHearts & (1<<index))!=0;
    internal void RepairWithStone(int amount)
    {
        int end=Mathf.Min(player.MaxHealth,player.CurrentHealth+amount);
        for(int i=player.CurrentHealth;i<end && i<31;i++)stoneHearts |= 1<<i;
        player.Heal(amount);
    }
    internal void TrimStoneHearts(int health) { if(health<31)stoneHearts &= (1<<health)-1; }
    internal void NotifyItemActivation(int number)=>ItemActivated?.Invoke(number);
    internal bool IsStatAttachment(int number)=>Inventory.Find(number)?.Definition?.IsStatAttachment==true;
    public void ShowItemEffect(int number)=>ShowItemEffect(number,transform.position);
    internal void ShowItemEffect(int number,Vector3 at,Vector2Int direction=default)
    {
        NotifyItemActivation(number);
        if(!IsStatAttachment(number))ItemFeedback?.Invoke(number,at,direction);
    }
    private System.Random combatRandom;
    private int resolutionDepth;
    private float speedRemaining,speedBonus;
    public float SpeedRemaining=>speedRemaining;
    private bool dashHitUsed;
    private bool lastDirectRockWasShield;
    private double fractionalCoins;
    private struct RockMemory {public RockTarget Target;public int DirectHits;public bool RepeatReady,RepeatUsed;}
    private readonly RockMemory[] memories=new RockMemory[1024];
    private int memoryCursor;
    private const byte HotAugerHit=3;
    private struct PendingHit {public RockTarget Target;public float Remaining;public int Damage;public byte Kind;public Vector2Int Direction;}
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
            ResolvePendingHit(hit);
        }
    }
    public bool TryTake(ArtifactDefinition item)
    {
        RefreshCapacity();
        if(player==null||player.IsDead||!Inventory.CanTake(item)||!MeetsRequirements(item))return false;
        if(item.ItemNumber==PassiveModuleCatalog.AntennaNumber&&!Opponent.TryJamRandomBonus(jammerRandom,out _))return false;
        int oldMoves=player.MaxMoves,oldHealth=player.MaxHealth;
        if(!Inventory.TryTake(item))return false;
        if(item.Purchasable && !item.UnlockedByDefault && economy?.Progression?.IsArtifactOwned(item.Id)==true)
            player.ObserveDiary(DiaryEntryId.ArtifactChoices);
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
        if (player != null && player.IsOverdriving) return true;
        if(Has(4)&&grid!=null&&grid.TryCaptureRock(targetPosition,out RockTarget target))
        {
            int i=Memory(target);
            if(memories[i].RepeatReady&&!memories[i].RepeatUsed)
            {memories[i].RepeatReady=false;memories[i].RepeatUsed=true;freeRepeat=true;return true;}
        }
        if(player!=null&&player.HasInfiniteEnergy)return true;
        bool free=rockEffects!=null&&rockEffects.FreeSteps>0;
        if(!player.TrySpendMove())return false;
        paid=!free;return true;
    }
    public void StockEmptied()
    {var s=Inventory.Find(8);if(s!=null&&s.Cooldown<=0){s.Cooldown=s.Settings.cooldown;RecoverItemMoves(s);}}
    internal void RecoverItemMoves(RunItemSlot slot, Vector3? source=null)
    {
        int before=player.CurrentMoves;
        player.RecoverMoves(Mathf.RoundToInt(slot.Settings.amount));
        if(player.CurrentMoves>before)ShowItemEffect(slot.Number,source??transform.position);
        else NotifyItemActivation(slot.Number);
    }
    public void BeginDash()=>dashHitUsed=false;
    internal bool CanRepeat(RockTarget target)
    {
        if(!Has(4)||grid==null||!target.IsValid||!grid.Matches(target))return false;
        var memory=memories[Memory(target)];
        return memory.RepeatReady&&!memory.RepeatUsed;
    }
    public RockHitResult Attack(Vector3 position,Vector2Int direction,bool dashing,int movesBeforePayment,bool freeRepeat,bool forceBreak=false)
    {
        if(grid!=null&&grid.ExitIsSealed(grid.CellAt(position)))return new RockHitResult(true,false,1,1);
        if(grid==null||!grid.TryCaptureRock(position,out RockTarget target))return default;
        resolutionDepth++;
        try
        {
            DirectImpact?.Invoke();
            var attack=new ItemAttackContext{Target=target,Position=position,Direction=direction,Damage=player.DrillDamage,
                MovesBeforePayment=movesBeforePayment,Dashing=dashing,FirstDashHit=dashing&&!dashHitUsed,FreeRepeat=freeRepeat};
            if(dashing)dashHitUsed=true;
            for(int i=0;i<Inventory.Count;i++){var s=Inventory.Get(i);RunItemEffectRegistry.Get(s.Number).ModifyAttack(this,s,ref attack);}
            attack.Critical=combatRandom.NextDouble()<player.CriticalHitChance;
            if(Has(1))ShowItemEffect(1,position,direction);
            if(attack.Critical&&Has(15))ShowItemEffect(15,position,direction);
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
                if(moduleCoins>0)ShowItemEffect(17,info.WorldPosition);
                else if(type.CoinValue+reward.CoinBonus>0)NotifyItemActivation(17);
            }
            var resolved=new RockDestroyedInfo(info.WorldPosition,info.TypeId,info.Sprite,info.BaseExperience+reward.ExperienceBonus,
                info.VariantIndex,info.Secondary,info.Direction,reward.CoinBonus,true);
            economy?.RecordResolved(resolved);
            if(moduleCoins>0)economy?.Inventory?.AddBonus(moduleCoins);
            player.GrantRockExperience(resolved,info.Secondary?1:Modifiers.Experience);
            if(reward.ShieldExperience>0)ObserveRock(FindingId.ShieldStudy,info,reward.ShieldExperience);
            if(!info.Secondary&&Has(18)&&resolved.BaseExperience>0)ShowItemEffect(18,info.WorldPosition);
            if(!info.Secondary)
            {
                ApplyDirectRock(info,reward.Effect);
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
        s.Used=true;Protect(s.Settings.duration);
        GetComponent<PlayerMovement>()?.TrailFollower?.StopFor(ReassemblySeconds);
        Changed?.Invoke();ShowItemEffect(26);return true;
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
        =>QueueDirectedHit(target,damage,delay,kind,Vector2Int.zero);
    private void QueueDirectedHit(RockTarget target,int damage,float delay,byte kind,Vector2Int direction)
    {
        if(!target.IsValid)return;
        if(kind==1)for(int i=0;i<pending.Length;i++)if(pending[i].Kind==1&&pending[i].Target.Equals(target))return;
        var next=new PendingHit{Target=target,Damage=damage,Remaining=delay,Kind=kind,Direction=direction};
        for(int i=0;i<pending.Length;i++)if(pending[i].Kind==0)
        {pending[i]=next;PendingHitCount++;return;}
        // Preserve gameplay damage even at the fixed queue's defensive ceiling.
        ResolvePendingHit(next);
    }
    private void ResolvePendingHit(PendingHit pendingHit)
    {
        if(grid==null || !grid.Matches(pendingHit.Target))return;
        var at=grid.WorldAt(pendingHit.Target.Cell);
        bool record=pendingHit.Kind==HotAugerHit && NeedsFinding(FindingId.HotAuger);
        FindingRock sample=default;
        if(record && grid.TryCaptureRock(at,out var current))sample=SampleTarget(current,Vector2Int.zero);
        var hit=ApplySecondaryHit(pendingHit.Target,pendingHit.Damage,false,false);
        if(!hit.HadRock)return;
        ItemFeedback?.Invoke(pendingHit.Kind==2?33:6,at,pendingHit.Direction);
        if(record && hit.RemainingHealth<sample.before)
        {
            sample.after=hit.RemainingHealth;
            RecordMoment(FindingId.HotAuger,pendingHit.Direction,sample.before-sample.after,new[]{sample});
        }
    }
    public void SecondaryHit(RockTarget target,int damage,bool areaBonus=true,bool showImpact=true)
        => ApplySecondaryHit(target,damage,areaBonus,showImpact);
    private RockHitResult ApplySecondaryHit(RockTarget target,int damage,bool areaBonus,bool showImpact)
    {
        if(grid==null||player.IsDead||!grid.Matches(target))return default;
        Vector3 p=grid.WorldAt(target.Cell);
        var hit=grid.HitRockAt(p,damage+(areaBonus?Modifiers.AreaDamage:0),true);
        if(showImpact)rockEffects?.ShowImpact(p);
        if(areaBonus&&Modifiers.AreaDamage>0)ShowItemEffect(31,p);
        return hit;
    }
    public void HitOffset(Vector3 origin,Vector2Int offset,int damage,bool showImpact=true)
    {if(grid==null)return;Vector2 s=grid.CellSize;Vector3 p=origin+new Vector3(offset.x*s.x,offset.y*s.y,0);if(grid.TryCaptureRock(p,out RockTarget t))SecondaryHit(t,damage,showImpact:showImpact);}
    public void Beam(Vector3 origin,Vector2Int direction,int damage)
    {if(direction==Vector2Int.zero)direction=Vector2Int.down;for(int i=1;i<=3;i++)HitOffset(origin,direction*i,damage);}
    private static FindingRock SourceRock(RockDestroyedInfo info) =>
        new FindingRock{type=info.TypeId,variant=info.VariantIndex,before=1,after=0};

    private bool NeedsFinding(FindingId id)=>economy?.Progression!=null && !economy.Progression.Discovered(id);
    private void RecordMoment(FindingId id,Vector2Int direction,int result,FindingRock[] samples)
        =>economy.Progression.Discover(id,new FindingMoment{depth=player.MaximumDepth,direction=direction,result=result,rocks=samples});

    internal void ObserveRock(FindingId id,RockDestroyedInfo rock,int result)
    {
        if(NeedsFinding(id))RecordMoment(id,rock.Direction,result,new[]{SourceRock(rock)});
    }

    private FindingRock SampleTarget(RockTarget target,Vector2Int offset)
    {
        var sprite=grid.VisibleRockSprite(target.Cell);
        var sprites=economy?.Catalog?.Find(target.TypeId)?.RockSprites;
        int variant=sprite!=null && sprites!=null?Mathf.Max(0,Array.IndexOf(sprites,sprite.sprite)):0;
        return new FindingRock{x=offset.x,y=offset.y,type=target.TypeId,variant=variant,before=target.Health};
    }

    internal void AugerStrike(ItemAttackContext attack,int damage)
    {
        var at=grid.WorldAt(attack.Target.Cell+attack.Direction);
        if(!grid.TryCaptureRock(at,out var next))return;
        var hit=ApplySecondaryHit(next,damage,true,false);
        var cutter=Inventory.Find(6);
        if(cutter!=null && hit.HadRock && !hit.Destroyed && hit.RemainingHealth<next.Health)
            QueueDirectedHit(next,Mathf.RoundToInt(cutter.Settings.amount),cutter.Settings.duration,HotAugerHit,attack.Direction);
    }

    private void ApplyDirectRock(RockDestroyedInfo info,RockEffectKind effect)
    {
        bool followsShield=lastDirectRockWasShield;
        lastDirectRockWasShield=false;
        if(rockEffects==null || !rockEffects.isActiveAndEnabled)return;
        int oldShield=rockEffects.ShieldCharges,oldGold=rockEffects.GoldCharges;
        float oldSpeed=rockEffects.SpeedSeconds;
        int oldMoves=player.CurrentMoves;
        rockEffects.ApplyDestroyedEffect(info);
        switch(effect)
        {
            case RockEffectKind.Shield when rockEffects.HasShield:
                lastDirectRockWasShield=true;
                if(Has(36) && rockEffects.ShieldSeconds>PlayerRockEffects.ShieldLifetime)
                    ObserveRock(FindingId.ShieldStone,info,Mathf.RoundToInt(rockEffects.ShieldSeconds*10));
                if(Has(29) && oldShield==1 && rockEffects.ShieldCharges==2)
                    ObserveRock(FindingId.DoubleShield,info,rockEffects.ShieldCharges);
                break;
            case RockEffectKind.Speed when Has(36) && rockEffects.SpeedSeconds>Mathf.Max(3,oldSpeed):
                ObserveRock(FindingId.LongSprint,info,Mathf.RoundToInt(rockEffects.SpeedSeconds*10));
                break;
            case RockEffectKind.Gold when ChargeBonus>0 && rockEffects.GoldCharges>Mathf.Max(5,oldGold):
                ObserveRock(FindingId.GoldReserve,info,rockEffects.GoldCharges);
                break;
            case RockEffectKind.Charge when followsShield && rockEffects.HasShield && player.CurrentMoves>oldMoves && player.CurrentMoves<player.MaxMoves:
                player.RecoverMoves(1);
                ObserveRock(FindingId.ShieldCircuit,info,player.CurrentMoves-oldMoves);
                break;
        }
    }

    private bool LavaHit(Vector2Int start,Vector2Int offset,int damage,bool steam,float delay,
        System.Collections.Generic.List<FindingRock> samples,out RockTarget target,out RockHitResult hit)
    {
        hit=default;
        if(!grid.TryCaptureRock(grid.WorldAt(start+offset),out target))return false;
        var rock=grid.VisibleRockSprite(target.Cell);
        var sample=samples!=null?SampleTarget(target,offset):default;
        if(!steam && rock!=null)LavaContact?.Invoke(rock,delay);
        hit=ApplySecondaryHit(target,damage,!steam,false);
        if(!hit.HadRock || hit.RemainingHealth>=target.Health)return false;
        if(steam)rockEffects?.ShowSteamImpact(grid.WorldAt(target.Cell));
        if(samples!=null){sample.after=hit.RemainingHealth;samples.Add(sample);}
        return true;
    }

    internal void PourLava(RockDestroyedInfo source,int damage)
    {
        if(grid==null||player.IsDead)return;
        var direction=source.Direction==Vector2Int.zero?Vector2Int.down:source.Direction;
        var start=grid.CellAt(source.WorldPosition);
        var journal=economy?.Progression;
        bool recording=journal!=null && (!journal.Discovered(FindingId.Lava) || !journal.Discovered(FindingId.Steam)
            || Has(10)&&!journal.Discovered(FindingId.HeatRecovery) || Has(31)&&!journal.Discovered(FindingId.PowderLava));
        var samples=recording?new System.Collections.Generic.List<FindingRock>(6){SourceRock(source)}:null;
        int melted=0,sideHits=0;
        bool powered=false;
        for(int i=1;i<=3;i++)
        {
            var offset=direction*i;
            if(!LavaHit(start,offset,damage,false,.095f*i,samples,out var target,out var hit))continue;
            if(hit.Destroyed)melted++;
            var type=economy?.Catalog?.Find(target.TypeId);
            if(Modifiers.AreaDamage>0 && type!=null && type.HitsToBreak==0)powered=true;
            if(type==null || type.Effect!=RockEffectKind.Puddle)continue;
            var side=new Vector2Int(-direction.y,direction.x);
            if(LavaHit(start,offset+side,1,true,0,samples,out _,out _))sideHits++;
            if(LavaHit(start,offset-side,1,true,0,samples,out _,out _))sideHits++;
        }
        bool recovered=melted>=2 && Has(10) && player.CurrentMoves<player.MaxMoves;
        if(recovered)player.RecoverMoves(1);
        if(!recording)return;
        var moment=new FindingMoment{direction=direction,rocks=samples.ToArray(),depth=player.MaximumDepth,result=melted};
        journal.Discover(FindingId.Lava,moment);
        if(powered)journal.Discover(FindingId.PowderLava,moment);
        if(recovered)journal.Discover(FindingId.HeatRecovery,moment);
        if(sideHits>0)journal.Discover(FindingId.Steam,moment);
    }
    public void Explosion(Vector3 origin,int damage) => ResolveExplosion(origin,damage,false);
    internal void GroundExplosion(Vector3 origin,int damage,RockDestroyedInfo? crystal=null) => ResolveExplosion(origin,damage,true,crystal);
    private void ResolveExplosion(Vector3 origin,int damage,bool groundWave,RockDestroyedInfo? crystal=null)
    {
        if(grid==null||player.IsDead)return;
        var diagonals=Inventory.Find(32);
        var samples=crystal.HasValue && diagonals!=null && NeedsFinding(FindingId.CrossBlast)
            ?new System.Collections.Generic.List<FindingRock>(9){SourceRock(crystal.Value)}:null;
        int diagonalHits=0;
        if(groundWave)grid.PlayGroundPulse(origin,diagonals!=null);
        else rockEffects?.ShowPulse(origin);
        var echo=Inventory.Find(33);bool repeat=echo!=null&&echo.Cooldown<=0;
        if(repeat){echo.Cooldown=echo.Settings.cooldown;NotifyItemActivation(33);}
        if(diagonals!=null)ShowItemEffect(32,origin);
        for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
        {
            if(x==0&&y==0)continue;
            bool diagonal=x!=0&&y!=0;if(diagonal&&diagonals==null)continue;
            Vector2 size=grid.CellSize;Vector3 p=origin+new Vector3(x*size.x,y*size.y,0);
            if(!grid.TryCaptureRock(p,out RockTarget target))continue;
            var sample=samples!=null?SampleTarget(target,new Vector2Int(x,y)):default;
            var hit=ApplySecondaryHit(target,diagonal?Mathf.RoundToInt(diagonals.Settings.amount):damage,true,!groundWave);
            if(samples!=null && hit.HadRock && hit.RemainingHealth<sample.before)
            {
                sample.after=hit.RemainingHealth;samples.Add(sample);
                if(diagonal)diagonalHits++;
            }
            if(repeat&&grid.Matches(target))QueueHit(target,Mathf.RoundToInt(echo.Settings.amount)+Modifiers.AreaDamage,echo.Settings.duration,2);
        }
        if(diagonalHits>0)RecordMoment(FindingId.CrossBlast,crystal.Value.Direction,diagonalHits,samples.ToArray());
        var speed=Inventory.Find(34);if(speed!=null&&speed.Cooldown<=0){speed.Cooldown=speed.Settings.cooldown;GiveSpeed(speed.Settings.amount,speed.Settings.duration);ShowItemEffect(34);}
    }
    public void Clear()
    {
        lastDirectRockWasShield=false;
        stoneHearts=0;Inventory.Clear();Array.Clear(pending,0,pending.Length);Array.Clear(memories,0,memories.Length);PendingHitCount=0;memoryCursor=0;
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
