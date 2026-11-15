using UnityEngine;

// Shared, stateless handlers. All mutable state belongs to the selected run slot.
public abstract class RunItemEffectHandler
{
    public virtual void Accumulate(RunItemSlot s,ref RunItemModifiers m){}
    public virtual void ModifyAttack(RunItemController c,RunItemSlot s,ref ItemAttackContext a){}
    public virtual void AfterHit(RunItemController c,RunItemSlot s,ItemAttackContext a,RockHitResult result){}
    public virtual void PrepareReward(RunItemController c,RunItemSlot s,ref ItemRockReward r){}
    public virtual void AfterDestroyed(RunItemController c,RunItemSlot s,ItemRockReward r){}
    public virtual void PaidStep(RunItemController c,RunItemSlot s){}
    public virtual void HealthLost(RunItemController c,RunItemSlot s){}
    protected static bool Tick(RunItemSlot s){s.Counter++;if(s.Counter<Mathf.Max(1,s.Settings.every))return false;s.Counter=0;return true;}
}

public static class RunItemEffectRegistry
{
    private static readonly RunItemEffectHandler[] handlers=Create();
    private static RunItemEffectHandler[] Create()
    {
        var result=new RunItemEffectHandler[42];var stat=new StatEffects();var attack=new AttackEffects();var moves=new MoveEffects();
        var rewards=new RewardEffects();var area=new AreaEffects();var defence=new DefenceEffects();var rocks=new RockEffects();
        for(int i=0;i<result.Length;i++)result[i]=stat;
        foreach(int n in new[]{2,3,4,6,7,11,12,22,25})result[n]=attack;
        foreach(int n in new[]{8,9,14,24})result[n]=moves;
        foreach(int n in new[]{19,20})result[n]=rewards;
        foreach(int n in new[]{21,32,33,34,35})result[n]=area;
        foreach(int n in new[]{26,27,28,29,30})result[n]=defence;
        foreach(int n in new[]{37,38,39,40})result[n]=rocks;
        return result;
    }
    public static RunItemEffectHandler Get(int number)=>handlers[number>=0&&number<handlers.Length?number:0];

    private sealed class StatEffects:RunItemEffectHandler
    {
        public override void Accumulate(RunItemSlot s,ref RunItemModifiers m)
        {
            float a=s.Settings.amount;
            switch(s.Number)
            {
                case 1:m.Damage+=Mathf.RoundToInt(a);break;case 5:m.MoveCapacityPercent+=a;m.Speed+=s.Settings.auxiliary;break;
                case 10:m.Recovery-=a;break;case 13:m.Health+=Mathf.RoundToInt(a);break;case 15:m.Critical+=a;break;
                case 16:m.OreWeight+=a;break;case 18:m.Experience+=a;break;
                case 23:m.Speed+=a;m.Recovery+=s.Settings.auxiliary;break;
                case 17:m.CoinBonusPercent+=a;m.Speed+=s.Settings.auxiliary;break;
                case 31:m.AreaDamage+=Mathf.RoundToInt(a);break;
                case 36:m.RockDuration+=a;m.MoveCapacityPercent+=s.Settings.auxiliary;break;
            }
        }
    }
    private sealed class AttackEffects:RunItemEffectHandler
    {
        public override void ModifyAttack(RunItemController c,RunItemSlot s,ref ItemAttackContext a)
        {
            bool add=false;
            switch(s.Number)
            {
                case 2:add=a.MovesBeforePayment<=2;break;
                case 3:add=a.Target.Pristine;break;
                case 4:add=a.FreeRepeat;break;
                case 11:add=Tick(s);break;
                case 25:add=a.FirstDashHit;break;
            }
            if(add){a.Damage+=Mathf.RoundToInt(s.Settings.amount);c.ShowItemEffect(s.Number);}
        }
        public override void AfterHit(RunItemController c,RunItemSlot s,ItemAttackContext a,RockHitResult result)
        {
            int damage=Mathf.RoundToInt(s.Settings.amount);
            switch(s.Number)
            {
                case 6:if(!result.Destroyed){c.QueueHit(a.Target,damage,s.Settings.duration,1);c.ShowItemEffect(s.Number);}break;
                case 7:if(result.Destroyed&&a.Target.Pristine){c.HitOffset(a.Position,a.Direction,damage);c.ShowItemEffect(s.Number);}break;
                case 12:if(a.Critical&&s.Cooldown<=0){s.Cooldown=s.Settings.cooldown;c.Player.RecoverMoves(damage);c.ShowItemEffect(s.Number);}break;
                case 22:if(a.Critical){Vector2Int side=new Vector2Int(-a.Direction.y,a.Direction.x);c.HitOffset(a.Position,side,damage);c.HitOffset(a.Position,-side,damage);c.ShowItemEffect(s.Number);}break;
            }
        }
    }
    private sealed class MoveEffects:RunItemEffectHandler
    {
        public override void PaidStep(RunItemController c,RunItemSlot s)
        {if(s.Number==9&&Tick(s)){c.Player.RecoverMoves(Mathf.RoundToInt(s.Settings.amount));c.ShowItemEffect(s.Number);}}
        public override void HealthLost(RunItemController c,RunItemSlot s)
        {if(s.Number==24&&s.Cooldown<=0){s.Cooldown=s.Settings.cooldown;c.RockEffects?.GiveFreeSteps(Mathf.RoundToInt(s.Settings.amount));c.ShowItemEffect(s.Number);}}
    }
    private sealed class RewardEffects:RunItemEffectHandler
    {
        public override void PrepareReward(RunItemController c,RunItemSlot s,ref ItemRockReward r)
        {if(s.Number==19&&Tick(s)){r.ExperienceBonus+=Mathf.RoundToInt(s.Settings.amount);c.ShowItemEffect(s.Number);}}
    }
    private sealed class AreaEffects:RunItemEffectHandler
    {
        public override void AfterDestroyed(RunItemController c,RunItemSlot s,ItemRockReward r)
        {
            if(s.Number==21&&Tick(s)){c.Explosion(r.Info.WorldPosition,Mathf.RoundToInt(s.Settings.amount));c.ShowItemEffect(s.Number);}
            if(s.Number==35&&Tick(s)){c.Beam(r.Info.WorldPosition,r.Info.Direction,Mathf.RoundToInt(s.Settings.amount));c.ShowItemEffect(s.Number);}
        }
    }
    private sealed class DefenceEffects:RunItemEffectHandler
    {
        public override void HealthLost(RunItemController c,RunItemSlot s)
        {if(s.Number==27&&s.Cooldown<=0){s.Cooldown=s.Settings.cooldown;int a=Mathf.RoundToInt(s.Settings.amount);c.HitOffset(c.Player.transform.position,Vector2Int.left,a);c.HitOffset(c.Player.transform.position,Vector2Int.right,a);c.HitOffset(c.Player.transform.position,Vector2Int.up,a);c.HitOffset(c.Player.transform.position,Vector2Int.down,a);c.ShowItemEffect(s.Number);}}
        public override void AfterDestroyed(RunItemController c,RunItemSlot s,ItemRockReward r)
        {if(s.Number==28&&Tick(s)){c.Player.Heal(Mathf.RoundToInt(s.Settings.amount));c.ShowItemEffect(s.Number);}}
    }
    private sealed class RockEffects:RunItemEffectHandler
    {
        public override void PrepareReward(RunItemController c,RunItemSlot s,ref ItemRockReward r)
        {if(s.Number==39&&r.Effect==RockEffectKind.Shield&&c.RockEffects!=null&&c.RockEffects.ShieldCharges>=c.ShieldCapacity){r.ExperienceBonus+=Mathf.RoundToInt(s.Settings.amount);c.ShowItemEffect(s.Number);}}
        public override void AfterDestroyed(RunItemController c,RunItemSlot s,ItemRockReward r)
        {
            if(s.Number==38&&r.Effect!=RockEffectKind.None&&Tick(s)){c.Player.RecoverMoves(Mathf.RoundToInt(s.Settings.amount));c.ShowItemEffect(s.Number);}
            if(s.Number!=40)return;
            if(r.Info.TypeId==1&&c.CopyPrepared&&RunItemController.CanCopyEffect(c.LastPositiveEffect))
            {c.CopyPrepared=false;c.RockEffects?.ApplyEffect(c.LastPositiveEffect,r.Info.WorldPosition,r.Info.Direction);c.ShowItemEffect(s.Number);}
            else if(r.Effect!=RockEffectKind.None&&Tick(s))c.CopyPrepared=true;
        }
    }
}
