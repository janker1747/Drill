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
            if(add){a.Damage+=Mathf.RoundToInt(s.Settings.amount);c.ShowItemEffect(s.Number,a.Position,a.Direction);}
        }
        public override void AfterHit(RunItemController c,RunItemSlot s,ItemAttackContext a,RockHitResult result)
        {
            int damage=Mathf.RoundToInt(s.Settings.amount);
            switch(s.Number)
            {
                case 6:if(!result.Destroyed){c.QueueHit(a.Target,damage,s.Settings.duration,1);c.NotifyItemActivation(s.Number);}break;
                case 7:if(result.Destroyed&&a.Target.Pristine){c.AugerStrike(a,damage);c.ShowItemEffect(s.Number,a.Position,a.Direction);}break;
                case 12:if(a.Critical&&s.Cooldown<=0){s.Cooldown=s.Settings.cooldown;c.RecoverItemMoves(s,a.Position);}break;
                case 22:if(a.Critical){Vector2Int side=new Vector2Int(-a.Direction.y,a.Direction.x);c.HitOffset(a.Position,side,damage,false);c.HitOffset(a.Position,-side,damage,false);c.ShowItemEffect(s.Number,a.Position,a.Direction);}break;
            }
        }
    }
    private sealed class MoveEffects:RunItemEffectHandler
    {
        public override void PaidStep(RunItemController c,RunItemSlot s)
        {if(s.Number==9&&Tick(s))c.RecoverItemMoves(s);}
        public override void HealthLost(RunItemController c,RunItemSlot s)
        {if(s.Number==24&&s.Cooldown<=0){s.Cooldown=s.Settings.cooldown;c.RockEffects?.GiveFreeSteps(Mathf.RoundToInt(s.Settings.amount));c.ShowItemEffect(s.Number);}}
    }
    private sealed class RewardEffects:RunItemEffectHandler
    {
        public override void PrepareReward(RunItemController c,RunItemSlot s,ref ItemRockReward r)
        {if(s.Number==19&&Tick(s)){r.ExperienceBonus+=Mathf.RoundToInt(s.Settings.amount);c.ShowItemEffect(s.Number,r.Info.WorldPosition,r.Info.Direction);}}
    }
    private sealed class AreaEffects:RunItemEffectHandler
    {
        public override void AfterDestroyed(RunItemController c,RunItemSlot s,ItemRockReward r)
        {
            if(s.Number==21&&Tick(s)){c.GroundExplosion(r.Info.WorldPosition,Mathf.RoundToInt(s.Settings.amount),r.Info);c.ShowItemEffect(s.Number,r.Info.WorldPosition,r.Info.Direction);}
            if(s.Number==35&&Tick(s)){c.PourLava(r.Info,Mathf.RoundToInt(s.Settings.amount));c.ShowItemEffect(s.Number,r.Info.WorldPosition,r.Info.Direction);}
        }
    }
    private sealed class DefenceEffects:RunItemEffectHandler
    {
        public override void HealthLost(RunItemController c,RunItemSlot s)
        {
            if(s.Number!=27||s.Cooldown>0)return;
            s.Cooldown=s.Settings.cooldown;
            int damage=Mathf.RoundToInt(s.Settings.amount);
            Vector3 center=c.Player.transform.position;
            c.Grid?.PlayGroundPulse(center);
            c.HitOffset(center,Vector2Int.left,damage,false);
            c.HitOffset(center,Vector2Int.right,damage,false);
            c.HitOffset(center,Vector2Int.up,damage,false);
            c.HitOffset(center,Vector2Int.down,damage,false);
            c.ShowItemEffect(s.Number,center);
        }
        public override void AfterDestroyed(RunItemController c,RunItemSlot s,ItemRockReward r)
        {
            if(s.Number!=28||!Tick(s))return;
            int before=c.Player.CurrentHealth;
            c.RepairWithStone(Mathf.RoundToInt(s.Settings.amount));
            if(c.Player.CurrentHealth>before)
            {
                c.ShowItemEffect(s.Number,r.Info.WorldPosition);
                if(c.Has(10) && c.Player.CurrentMoves<c.Player.MaxMoves)
                {
                    c.Player.RecoverMoves(1);
                    c.ObserveRock(FindingId.ServiceCycle,r.Info,1);
                }
            }
            else c.NotifyItemActivation(s.Number);
        }
    }
    private sealed class RockEffects:RunItemEffectHandler
    {
        public override void PrepareReward(RunItemController c,RunItemSlot s,ref ItemRockReward r)
        {
            if(s.Number==39 && r.Effect==RockEffectKind.Shield && c.RockEffects!=null && c.RockEffects.ShieldCharges>=c.ShieldCapacity)
            {
                r.ShieldExperience=Mathf.RoundToInt(s.Settings.amount);
                r.ExperienceBonus+=r.ShieldExperience;
                c.ShowItemEffect(s.Number,r.Info.WorldPosition,r.Info.Direction);
            }
        }
        public override void AfterDestroyed(RunItemController c,RunItemSlot s,ItemRockReward r)
        {
            if(s.Number==38&&r.Effect!=RockEffectKind.None&&Tick(s))c.RecoverItemMoves(s,r.Info.WorldPosition);
            if(s.Number!=40)return;
            if(r.Info.TypeId==1&&c.CopyPrepared&&RunItemController.CanCopyEffect(c.LastPositiveEffect))
            {
                c.CopyPrepared=false;
                var fx=c.RockEffects;
                int charges=fx!=null?fx.ShieldCharges:0;
                float seconds=fx!=null?fx.ShieldSeconds:0;
                var copied=c.LastPositiveEffect;
                fx?.ApplyEffect(copied,r.Info.WorldPosition,r.Info.Direction);
                if(copied==RockEffectKind.Shield && fx!=null && (fx.ShieldCharges>charges || fx.ShieldSeconds>seconds))
                    c.ObserveRock(FindingId.BorrowedShield,r.Info,Mathf.RoundToInt(fx.ShieldSeconds*10));
                c.ShowItemEffect(s.Number,r.Info.WorldPosition,r.Info.Direction);
            }
            else if(r.Effect!=RockEffectKind.None&&Tick(s))c.CopyPrepared=true;
        }
    }
}
