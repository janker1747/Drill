using System;
using UnityEngine;

// Explicit values preserve every shipped rock definition's numeric effect ID.
public enum RockEffectKind { None=0, Charge=1, Puddle=2, MoneyCombo=3, Meteor=4, Shield=5, Speed=6, Luck=7, Beam=8, Explosion=9, Gold=10, FreeSteps=11, Scream=12, Beacon=13, Stabilizer=14 }

[DisallowMultipleComponent]
public sealed class PlayerRockEffects:MonoBehaviour
{
    [SerializeField] private PlayerSystem player;
    [SerializeField] private RockGridSpawner grid;
    [SerializeField] private RockCatalog catalog;
    [SerializeField] private RockEffectVisuals visuals;
    [SerializeField] private SpriteRenderer shieldAura;
    [SerializeField] private RockEconomy economy;
    [SerializeField] private ChazerController pursuer;
    public const float ComboLifetime=6f,ShieldLifetime=6f,PuddleLifetime=10f;
    public int MoneyComboCount {get;private set;}
    public float MoneyComboSeconds {get;private set;}
    public long PendingComboCoins {get {long n=MoneyComboCount;return n*(n+1)/2;}}
    public long LastComboCoins {get;private set;}
    public float ComboPayoutSeconds {get;private set;}
    public float ShieldSeconds {get;private set;}
    public float SpeedSeconds {get;private set;}
    public int LuckCharges {get;private set;}
    public int GoldCharges {get;private set;}
    public int FreeSteps {get;private set;}
    public int ShieldCharges {get;private set;}
    public bool HasShield=>ShieldCharges>0&&ShieldSeconds>0;
    public bool HasMeteor {get;private set;}
    public event Action Changed;
    public event Action<RockEffectKind> EffectApplied;
    public event Action ShieldHit;
    private RunItemController items;
    private struct PuddleSlot {public Vector3 Position;public float Seconds;public int VisualIndex;public bool Spent;}
    private readonly PuddleSlot[] puddles=new PuddleSlot[16];
    private int nextPuddle,armedPuddles;
    public bool HasArmedPuddles=>armedPuddles>0;
    private float DurationMultiplier=>items!=null?items.Modifiers.RockDuration:1;
    private int ExtraCharges=>items!=null?items.ChargeBonus:0;
    private void Awake()
    {
        if(player==null)player=GetComponent<PlayerSystem>();if(grid==null)grid=FindFirstObjectByType<RockGridSpawner>();
        if(economy==null)economy=FindFirstObjectByType<RockEconomy>();if(pursuer==null)pursuer=FindFirstObjectByType<ChazerController>();
        items=GetComponent<RunItemController>();
    }
    private void OnEnable(){if(player!=null)player.Died+=OnDeath;}
    private void OnDisable(){if(player!=null)player.Died-=OnDeath;Clear();}
    private void OnDeath(){CashOutCombo();Clear();}
    private void Update(){if(player!=null&&player.IsPlaying&&!player.IsDead&&Time.timeScale>0)Advance(Time.deltaTime);}
    public void Advance(float seconds)
    {
        if(seconds<=0)return;bool oldShield=HasShield,oldSpeed=SpeedSeconds>0;
        ComboPayoutSeconds=Mathf.Max(0,ComboPayoutSeconds-seconds);
        if(MoneyComboSeconds>0)
        {MoneyComboSeconds=Mathf.Max(0,MoneyComboSeconds-seconds);if(MoneyComboSeconds==0)CashOutCombo();}
        ShieldSeconds=Mathf.Max(0,ShieldSeconds-seconds);if(ShieldSeconds==0)ShieldCharges=0;
        SpeedSeconds=Mathf.Max(0,SpeedSeconds-seconds);
        for(int i=0;i<puddles.Length;i++)
        {
            if(puddles[i].Seconds<=0)continue;
            puddles[i].Seconds=Mathf.Max(0,puddles[i].Seconds-seconds);
            if(puddles[i].Seconds==0)
            {if(!puddles[i].Spent)armedPuddles--;visuals?.HidePuddle(puddles[i].VisualIndex);}
        }
        if(oldShield!=HasShield||oldSpeed!=(SpeedSeconds>0))Notify();
    }
    public float MovementSpeed(float baseline)=>baseline*(SpeedSeconds>0?1.3f:1);
    public int ConsumeAttackDamage(int normal)
    {if(!HasMeteor)return normal;HasMeteor=false;Notify();return Mathf.Max(normal,10);}
    public bool ConsumeFreeStep(){if(FreeSteps<=0)return false;FreeSteps--;Notify();return true;}
    public void GiveFreeSteps(int count){FreeSteps=Mathf.Max(FreeSteps,count);Notify();}
    public bool AbsorbHit(){if(!HasShield)return false;ShieldCharges--;if(ShieldCharges==0)ShieldSeconds=0;Notify();ShieldHit?.Invoke();return true;}
    public int ConsumeCoinBonus(){if(GoldCharges<=0)return 0;GoldCharges--;Changed?.Invoke();return 1;}
    public int ConsumeExperienceBonus(){if(LuckCharges<=0)return 0;LuckCharges--;Changed?.Invoke();return 1;}
    public int ProcessDestroyed(RockDestroyedInfo info)
    {
        if(!isActiveAndEnabled||player==null||player.IsDead)return 0;
        int bonus=ConsumeExperienceBonus();ApplyDestroyedEffect(info);return bonus;
    }
    public void ApplyDestroyedEffect(RockDestroyedInfo info)
    {
        if(info.Secondary||!isActiveAndEnabled||player==null||player.IsDead)return;
        var type=catalog!=null?catalog.Find(info.TypeId):null;
        if(type==null)return;
        // Only a directly destroyed actual Charger extends this combo. A copied
        // positive effect, secondary damage or Stabilizer cannot recharge it.
        if(type.Effect==RockEffectKind.MoneyCombo)
        {
            if(type.TypeId==10)
            {
                if(MoneyComboCount<int.MaxValue)MoneyComboCount++;
                MoneyComboSeconds=ComboLifetime*DurationMultiplier;
                player.ObserveDiary(DiaryEntryId.CoinStreak);
                Notify();EffectApplied?.Invoke(RockEffectKind.MoneyCombo);
            }
            return;
        }
        ApplyEffect(type.Effect,info.WorldPosition,info.Direction);
    }
    public void ApplyEffect(RockEffectKind effect,Vector3 position,Vector2Int direction)
    {
        if(player==null||player.IsDead)return;
        switch(effect)
        {
            case RockEffectKind.Charge:player.RecoverMoves(1);break;
            case RockEffectKind.Puddle:
                CreatePuddle(position);
                player.ObserveDiary(DiaryEntryId.Puddle);
                break;
            case RockEffectKind.MoneyCombo:break;
            case RockEffectKind.Meteor:HasMeteor=true;break;
            case RockEffectKind.Shield:
                ShieldCharges=Mathf.Min(items!=null?items.ShieldCapacity:1,ShieldCharges+1);
                ShieldSeconds=ShieldLifetime*DurationMultiplier;
                player.ObserveDiary(DiaryEntryId.Shield);
                break;
            case RockEffectKind.Scream:
                pursuer?.StopFor(1);if(visuals!=null)visuals.Pulse(position,new Color32(68,222,255,255));break;
            case RockEffectKind.Speed:SpeedSeconds=Mathf.Max(SpeedSeconds,3*DurationMultiplier);break;
            case RockEffectKind.Luck:LuckCharges=Mathf.Max(LuckCharges,5+ExtraCharges);break;
            case RockEffectKind.Gold:GoldCharges=Mathf.Max(GoldCharges,5+ExtraCharges);break;
            case RockEffectKind.FreeSteps:FreeSteps=Mathf.Max(FreeSteps,2+ExtraCharges);break;
            case RockEffectKind.Explosion:
                if(items!=null)items.Explosion(position,2);
                else {ShowPulse(position);Hit(position,Vector2Int.left);Hit(position,Vector2Int.right);Hit(position,Vector2Int.down);Hit(position,Vector2Int.up);}break;
            case RockEffectKind.Beam:
                if(items!=null)items.Beam(position,direction,2);
                else{if(direction==Vector2Int.zero)direction=Vector2Int.down;for(int i=1;i<=3;i++)Hit(position,direction*i);}break;
            case RockEffectKind.Stabilizer:
                if(SpeedSeconds>0)SpeedSeconds=Mathf.Max(SpeedSeconds,Mathf.Min(3*DurationMultiplier+2,SpeedSeconds+2));
                if(LuckCharges>0)LuckCharges=Mathf.Max(LuckCharges,Mathf.Min(6+ExtraCharges,LuckCharges+1));
                if(GoldCharges>0)GoldCharges=Mathf.Max(GoldCharges,Mathf.Min(6+ExtraCharges,GoldCharges+1));
                if(FreeSteps>0)FreeSteps=Mathf.Max(FreeSteps,Mathf.Min(3+ExtraCharges,FreeSteps+1));
                break;
        }
        Notify();
        if(effect!=RockEffectKind.None)EffectApplied?.Invoke(effect);
    }
    public void ShowPulse(Vector3 position)
    {
        grid?.PlayExplosion(position);
        Camera.main?.GetComponent<CameraFollow>()?.Shake(.22f,.2f);
    }
    public long CashOutCombo()
    {
        if(MoneyComboCount<=0)return 0;
        long reward=PendingComboCoins;MoneyComboCount=0;MoneyComboSeconds=0;
        var inventory=economy!=null?economy.Inventory:null;
        long before=inventory!=null?inventory.Coins:0;
        inventory?.AddBonus(reward);
        long paid=inventory!=null?inventory.Coins-before:0;
        LastComboCoins=paid;ComboPayoutSeconds=paid>0?1.5f:0;Notify();return paid;
    }
    private void CreatePuddle(Vector3 position)
    {
        int index=nextPuddle;nextPuddle=(nextPuddle+1)%puddles.Length;
        if(puddles[index].Seconds>0)
        {if(!puddles[index].Spent)armedPuddles--;visuals?.HidePuddle(puddles[index].VisualIndex);}
        int visual=visuals!=null?visuals.Puddle(position,PuddleLifetime):-1;
        puddles[index]=new PuddleSlot{Position=position,Seconds=PuddleLifetime,VisualIndex=visual};armedPuddles++;
    }
    public bool TryTriggerPuddle(ChazerController chaser,Vector3 position)
    {
        if(chaser==null||!chaser.IsChasing||chaser.IsStopped||armedPuddles==0)return false;
        Vector2 cell=grid!=null?grid.CellSize:new Vector2(3,3);
        for(int i=0;i<puddles.Length;i++)
        {
            if(puddles[i].Seconds<=0||puddles[i].Spent)continue;
            var delta=position-puddles[i].Position;
            if(Mathf.Abs(delta.x)>cell.x*.35f||Mathf.Abs(delta.y)>cell.y*.35f)continue;
            if(!chaser.StopFor(3))return false;
            puddles[i].Spent=true;armedPuddles--;visuals?.SpendPuddle(puddles[i].VisualIndex);
            if(visuals!=null)visuals.Pulse(position,new Color32(68,222,255,255));return true;
        }
        return false;
    }
    public void ShowImpact(Vector3 position){if(visuals!=null)visuals.Pulse(position,new Color32(254,174,52,255));}
    internal void ShowSteamImpact(Vector3 position){if(visuals!=null)visuals.Pulse(position,new Color32(174,231,246,255));}
    private void Hit(Vector3 origin,Vector2Int offset)
    {
        if(grid==null)return;Vector2 size=grid.CellSize;
        Vector3 target=origin+new Vector3(offset.x*size.x,offset.y*size.y,0);
        grid.HitRockAt(target,2,true,Vector2Int.zero);
        if(visuals!=null)visuals.Pulse(target,new Color32(254,174,52,255));
    }
    private void Notify(){if(shieldAura!=null)shieldAura.enabled=HasShield;player?.NotifyTemporarySpeedChanged();Changed?.Invoke();}
    public void Clear()
    {
        MoneyComboCount=LuckCharges=GoldCharges=FreeSteps=ShieldCharges=0;
        MoneyComboSeconds=ShieldSeconds=SpeedSeconds=ComboPayoutSeconds=0;LastComboCoins=0;HasMeteor=false;
        System.Array.Clear(puddles,0,puddles.Length);nextPuddle=armedPuddles=0;
        Notify();if(visuals!=null)visuals.Clear();
    }
}
