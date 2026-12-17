using System;
using UnityEngine;

/// <summary>Temporary hostile statuses, independent of positive rock/item effects.</summary>
[DefaultExecutionOrder(-60),DisallowMultipleComponent]
public sealed class PlayerPursuitStatus : MonoBehaviour
{
    [SerializeField] private PlayerSystem player;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private KatokBonusCatalog catalog;
    [SerializeField] private KatokRunBonuses source;
    [SerializeField] private LineRenderer statusOutline;
    public float FrozenSeconds {get;private set;}
    public float FreezeImmunity {get;private set;}
    public float SlimeSeconds {get;private set;}
    public float SlimeImmunitySeconds { get; private set; }
    public float HeatSeconds {get;private set;}
    public float MarkSeconds {get;private set;}
    public int FireStacks {get;private set;}
    public bool IsFrozen=>FrozenSeconds>0;
    public float SpeedMultiplier=>SlimeSeconds>0?1-slimePower:1;
    public float RecoveryMultiplier=>HeatSeconds>0?1+heatPower:1;
    public event Action Changed;
    float slimePower,heatPower;
    readonly Vector3[] corners=new Vector3[5];
    void Awake(){if(player==null)player=GetComponent<PlayerSystem>();if(movement==null)movement=GetComponent<PlayerMovement>();}
    void OnEnable(){if(player!=null)player.Died+=Clear;}
    void OnDisable(){if(player!=null)player.Died-=Clear;Clear();}
    void Update(){if(player!=null&&player.IsPlaying&&!player.IsDead&&Time.timeScale>0)Advance(Time.deltaTime);}
    public void Advance(float dt)
    {
        if(dt<=0)return;
        bool ice=IsFrozen,slime=SlimeSeconds>0,heat=HeatSeconds>0,mark=MarkSeconds>0;
        FrozenSeconds=Mathf.Max(0,FrozenSeconds-dt);FreezeImmunity=Mathf.Max(0,FreezeImmunity-dt);
        SlimeSeconds=Mathf.Max(0,SlimeSeconds-dt);HeatSeconds=Mathf.Max(0,HeatSeconds-dt);MarkSeconds=Mathf.Max(0,MarkSeconds-dt);
        SlimeImmunitySeconds = Mathf.Max(0f, SlimeImmunitySeconds - dt);
        if(ice!=IsFrozen||slime!=(SlimeSeconds>0)||heat!=(HeatSeconds>0)||mark!=(MarkSeconds>0))Notify();
    }
    public bool ApplyRocket(KatokBonusKind kind,int rank)
    {
        if(player==null||!player.IsPlaying||player.IsDead||catalog==null||rank<1)return false;
        if((kind==KatokBonusKind.Damage||kind==KatokBonusKind.Drain)&&player.HasInfiniteEnergy)return false;
        if (kind == KatokBonusKind.Slime && SlimeImmunitySeconds > 0f) return false;
        if(player.AbsorbHostileEffect())return false;
        var entry=catalog.Get(kind);if(entry==null)return false;
        float power=entry.Power(rank),duration=entry.Duration(rank);
        switch(kind)
        {
            case KatokBonusKind.Ice:
                if(FreezeImmunity>0)return false;
                FrozenSeconds=duration;FreezeImmunity=duration+catalog.freezeImmunitySeconds;
                movement?.DiscardInput();break;
            case KatokBonusKind.Slime:
                slimePower=Mathf.Max(SlimeSeconds>0?slimePower:0,Mathf.Clamp(power,0,.8f));SlimeSeconds=Mathf.Max(SlimeSeconds,duration);break;
            case KatokBonusKind.Drain:player.RemoveMoves(Mathf.RoundToInt(power));break;
            case KatokBonusKind.Heat:
                heatPower=Mathf.Max(HeatSeconds>0?heatPower:0,power);HeatSeconds=Mathf.Max(HeatSeconds,duration);break;
            case KatokBonusKind.Mark:MarkSeconds=Mathf.Max(MarkSeconds,duration);source?.ApplyMark(rank);break;
            case KatokBonusKind.Damage:player.TakeDamage(Mathf.Max(1,Mathf.RoundToInt(power)));break;
            default:return false;
        }
        Notify();return true;
    }
    public void ApplyFireExposure()
    {
        if(player==null||!player.IsPlaying||player.IsDead)return;
        var entry=catalog!=null?catalog.Get(KatokBonusKind.Heat):null;
        heatPower=Mathf.Max(heatPower,entry!=null?entry.Power(1):.25f);
        HeatSeconds=Mathf.Max(HeatSeconds,entry!=null?entry.Duration(1):3f);
        FireStacks++;
        if(FireStacks>=5){FireStacks=0;player.TakeDamage(1);}
        Notify();
    }
    public void GrantSlimeImmunity(float seconds)
    {
        SlimeImmunitySeconds = Mathf.Max(SlimeImmunitySeconds, seconds);
        SlimeSeconds = slimePower = 0f;
        Notify();
    }
    void Notify(){movement?.RefreshPursuitStatus();player?.NotifyTemporarySpeedChanged();Changed?.Invoke();}
    public void Clear()
    {FrozenSeconds=FreezeImmunity=SlimeSeconds=SlimeImmunitySeconds=HeatSeconds=MarkSeconds=0;FireStacks=0;slimePower=heatPower=0;Notify();if(statusOutline!=null)statusOutline.enabled=false;}
    void LateUpdate()
    {
        if(statusOutline==null)return;
        bool visible=player!=null&&player.IsPlaying&&!player.IsDead&&(IsFrozen||SlimeSeconds>0||HeatSeconds>0||MarkSeconds>0||SlimeImmunitySeconds>0);
        statusOutline.enabled=visible;if(!visible)return;
        var kind=IsFrozen?KatokBonusKind.Ice:SlimeSeconds>0?KatokBonusKind.Slime:HeatSeconds>0?KatokBonusKind.Heat:KatokBonusKind.Mark;
        Color tint=IsFrozen||SlimeSeconds>0||HeatSeconds>0||MarkSeconds>0
            ? catalog.Get(kind).color : new Color(.65f,.91f,1f,.8f);
        statusOutline.startColor=statusOutline.endColor=tint;
        Vector3 center=transform.position;float side=IsFrozen?1.55f:1.4f;
        corners[0]=center+new Vector3(-side,-side);corners[1]=center+new Vector3(-side,side);
        corners[2]=center+new Vector3(side,side);corners[3]=center+new Vector3(side,-side);corners[4]=corners[0];
        statusOutline.SetPositions(corners);
    }
}
