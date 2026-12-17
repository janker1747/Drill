using System;
using UnityEngine;

[Flags] public enum ItemBuildTags { None=0, Drill=1, Mobility=2, Demolition=4, Defence=8, Mining=16, Catalyst=32 }
[Flags] public enum ItemCategory { None=0, Stats=1, Gameplay=2, Conditional=4 }
[Flags] public enum ItemRequirement { None=0, Dash=1, OptionalRocks=2, Shield=4, AreaAttack=8, Explosion=16, Health=32, TimedRock=64, ChargedRock=128, EffectRock=256 }

[Serializable] public struct ItemRankSettings
{
    public float amount;
    public int every;
    public float cooldown, duration, auxiliary;
    public ItemRankSettings(float amount,int every=0,float cooldown=0,float duration=0,float auxiliary=0)
    { this.amount=amount;this.every=every;this.cooldown=cooldown;this.duration=duration;this.auxiliary=auxiliary; }
}

public sealed class RunItemSlot
{
    public ArtifactDefinition Definition {get;internal set;}
    public int Rank {get;internal set;}
    public int Counter;
    public float Cooldown;
    public bool Used;
    public int Number => Definition != null ? Definition.ItemNumber : 0;
    public ItemRankSettings Settings => Definition != null ? Definition.Rank(Rank) : default;
}

// Allocated once per run. ScriptableObject assets never hold mutable run state.
public sealed class RunItemInventory
{
    public const int Capacity=10;
    public const int MaximumPerGroup=5;
    public int BonusCapacity {get;private set;}=3;
    public int AttachmentCapacity {get;private set;}=3;
    public int AvailableCapacity=>BonusCapacity+AttachmentCapacity;
    public int GroupCount(bool attachment)
    {
        int count=0;
        for(int i=0;i<Count;i++)if(PassiveModuleCatalog.Contains(slots[i].Number)==attachment)count++;
        return count;
    }
    public void SetCapacities(int bonuses,int attachments)
    {
        BonusCapacity=Mathf.Clamp(bonuses,3,MaximumPerGroup);
        AttachmentCapacity=Mathf.Clamp(attachments,3,MaximumPerGroup);
    }
    private readonly RunItemSlot[] slots=new RunItemSlot[Capacity];
    public int Count {get;private set;}
    public RunItemInventory(){for(int i=0;i<Capacity;i++)slots[i]=new RunItemSlot();}
    public RunItemSlot Get(int index)=>index>=0&&index<Count?slots[index]:null;
    public RunItemSlot Find(int number){for(int i=0;i<Count;i++)if(slots[i].Number==number)return slots[i];return null;}
    public bool CanTake(ArtifactDefinition item)
    {
        if(item==null||item.ItemNumber<1||item.ItemNumber>41||item.MaxRank==0)return false;
        var existing=Find(item.ItemNumber);
        if(existing!=null&&item.Stackable)return existing.Rank<item.MaxRank;
        bool attachment=PassiveModuleCatalog.Contains(item.ItemNumber);
        bool full=GroupCount(attachment)>=(attachment?AttachmentCapacity:BonusCapacity);
        return existing!=null ? full&&existing.Rank<item.MaxRank : !full&&Count<Capacity;
    }
    public bool TryTake(ArtifactDefinition item)
    {
        if(!CanTake(item))return false;
        var slot=Find(item.ItemNumber);
        if(slot!=null)slot.Rank++;
        else {slot=slots[Count++];slot.Definition=item;slot.Rank=1;}
        return true;
    }
    public void Clear(){for(int i=0;i<Capacity;i++){var s=slots[i];s.Definition=null;s.Rank=s.Counter=0;s.Cooldown=0;s.Used=false;}Count=0;}
}

public struct RunItemModifiers
{
    public int Damage,Moves,Health,AreaDamage;
    public float MoveCapacityPercent,CoinBonusPercent;
    public float Critical,Speed,Recovery,Experience,RockDuration,OreWeight;
    public static RunItemModifiers Default => new RunItemModifiers{Speed=1,Recovery=1,Experience=1,RockDuration=1,OreWeight=1};
}

public readonly struct RockTarget : IEquatable<RockTarget>
{
    public readonly Vector2Int Cell;
    public readonly int TypeId;
    public readonly uint Life;
    public readonly int Health,Maximum;
    public RockTarget(Vector2Int cell,int typeId,uint life,int health,int maximum){Cell=cell;TypeId=typeId;Life=life;Health=health;Maximum=maximum;}
    public bool IsValid=>Life!=0;
    public bool Pristine=>Health==Maximum;
    public bool Equals(RockTarget other)=>Cell==other.Cell&&Life==other.Life&&TypeId==other.TypeId;
    public override bool Equals(object other)=>other is RockTarget target&&Equals(target);
    public override int GetHashCode()=>Cell.GetHashCode()^(int)Life;
}

public struct ItemAttackContext
{
    public RockTarget Target;
    public Vector3 Position;
    public Vector2Int Direction;
    public int Damage,MovesBeforePayment;
    public bool Critical,Dashing,FirstDashHit,FreeRepeat;
}

public struct ItemRockReward
{
    public RockDestroyedInfo Info;
    public int ExperienceBonus,CoinBonus,ShieldExperience;
    public RockEffectKind Effect;
}
