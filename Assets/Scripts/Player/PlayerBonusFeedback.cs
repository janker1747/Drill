using UnityEngine;

/// <summary>Run item feedback and persistent hostile-status overlays.</summary>
[DisallowMultipleComponent,RequireComponent(typeof(PlayerSystem),typeof(PlayerMovement))]
public sealed class PlayerBonusFeedback : MonoBehaviour
{
    [SerializeField] private GameObject[] statusPrefabs;
    private ParticleSystem[][] states;
    private RunItemFeedback itemFeedback;
    private RigActionFeedback actions;
    private PlayerSystem player;
    private PlayerMovement movement;
    private PlayerRockEffects rocks;
    private PlayerPursuitStatus statuses;
    private RunItemController items;
    private CameraFollow follow;
    private SpriteRenderer[] sources,overlays;
    private bool[] activeStates=new bool[4];
    private readonly bool[] desired=new bool[4];
    private bool previousDash;
    void Awake()
    {
        player=GetComponent<PlayerSystem>();movement=GetComponent<PlayerMovement>();rocks=GetComponent<PlayerRockEffects>();
        statuses=GetComponent<PlayerPursuitStatus>();items=GetComponent<RunItemController>();
        if(Camera.main!=null)follow=Camera.main.GetComponent<CameraFollow>();
        var renderers=GetComponentsInChildren<SpriteRenderer>(true);
        var chosen=new System.Collections.Generic.List<SpriteRenderer>();
        foreach(var s in renderers)
            if(s.sprite!=null&&s.enabled&&!s.name.Contains("Flash")&&!s.name.Contains("Aura")&&!s.name.Contains("charge")&&!s.name.Contains("exhaust"))chosen.Add(s);
        sources=chosen.ToArray();overlays=new SpriteRenderer[sources.Length];
        for(int i=0;i<sources.Length;i++)
        {
            var obj=new GameObject("Hostile status tint");obj.transform.SetParent(sources[i].transform,false);
            var overlay=obj.AddComponent<SpriteRenderer>();overlay.sortingLayerID=sources[i].sortingLayerID;overlay.sortingOrder=sources[i].sortingOrder+2;
            overlay.enabled=false;overlays[i]=overlay;
        }
        states=CreatePool(statusPrefabs);
        itemFeedback=new RunItemFeedback(movement);
        actions=new RigActionFeedback(movement,items);
    }
    ParticleSystem[][] CreatePool(GameObject[] prefabs)
    {
        if(prefabs==null)return new ParticleSystem[0][];
        var result=new ParticleSystem[prefabs.Length][];
        for(int i=0;i<prefabs.Length;i++)
        {
            if(prefabs[i]==null)continue;
            var obj=Instantiate(prefabs[i],transform.position,Quaternion.identity,transform);
            obj.name="Pooled FX "+i;obj.transform.localScale=Vector3.one*.35f;
            foreach(var script in obj.GetComponentsInChildren<MonoBehaviour>(true))
                if(script!=null&&script.GetType().Namespace=="CartoonFX")script.enabled=false;
            foreach(var light in obj.GetComponentsInChildren<Light>(true))light.enabled=false;
            foreach(var audio in obj.GetComponentsInChildren<AudioSource>(true))audio.enabled=false;
            result[i]=obj.GetComponentsInChildren<ParticleSystem>(true);
            foreach(var p in result[i])
            {
                var main=p.main;main.playOnAwake=false;main.stopAction=ParticleSystemStopAction.None;
                var renderer=p.GetComponent<ParticleSystemRenderer>();if(renderer!=null)renderer.sortingOrder=100;
                p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
        return result;
    }
    void OnEnable()
    {
        if(items!=null){items.ItemTaken+=ItemTaken;items.ItemFeedback+=ItemActivated;}
        if(rocks!=null)rocks.EffectApplied+=RockBonusModified;
        player.RunPhaseChanged+=PhaseChanged;
        player.Died+=ClearItems;
        player.HealthChanged+=actions.HealthChanged;
        if(items!=null)items.DirectImpact+=actions.DirectImpact;
        if(items!=null)items.LavaContact+=actions.Melt;
        movement.StepCompleted+=actions.StepFinished;
        if(movement!=null)movement.StepStarted+=Step;
    }
    void OnDisable()
    {
        if(items!=null){items.ItemTaken-=ItemTaken;items.ItemFeedback-=ItemActivated;}
        if(rocks!=null)rocks.EffectApplied-=RockBonusModified;
        player.RunPhaseChanged-=PhaseChanged;
        player.Died-=ClearItems;
        player.HealthChanged-=actions.HealthChanged;
        if(items!=null)items.DirectImpact-=actions.DirectImpact;
        if(items!=null)items.LavaContact-=actions.Melt;
        movement.StepCompleted-=actions.StepFinished;
        ClearItems();
        if(movement!=null)movement.StepStarted-=Step;
    }
    void ItemTaken(int number)
    {
        if(player.IsDead||items.IsStatAttachment(number)||RigActionFeedback.Custom(number))return;
        if((number==21||number==27)&&items.Grid!=null)items.Grid.PlayGroundPulse(transform.position);
        else itemFeedback.Play(number,transform.position,Vector2Int.zero,true);
    }
    void ItemActivated(int number,Vector3 at,Vector2Int direction)
    {
        if(!player.IsPlaying||player.IsDead)return;
        if(RigActionFeedback.Custom(number))actions.Activate(number,at,direction);
        else itemFeedback.Play(number,at,direction,false);
    }
    void RockBonusModified(RockEffectKind effect)
    {
        if(items==null)return;
        if(items.Has(36)&&(effect==RockEffectKind.Speed||effect==RockEffectKind.Shield||effect==RockEffectKind.MoneyCombo))
            items.ShowItemEffect(36);
        if(items.Has(37)&&(effect==RockEffectKind.Gold||effect==RockEffectKind.Luck||effect==RockEffectKind.FreeSteps))
            items.ShowItemEffect(37);
    }
    void PhaseChanged(RunPhase phase){if(phase==RunPhase.WaitingForStart||phase==RunPhase.Finished)ClearItems();}
    void ClearItems(){itemFeedback?.Clear();actions?.Clear();}
    void Step(bool hit)
    {
        actions.StepStarted();
        if(movement.IsDashing&&!previousDash)follow?.Shake(.16f,.14f);
        previousDash=movement.IsDashing;
    }
    static void Play(ParticleSystem[][] pool,int index,Color tint)
    {
        if(index<0||index>=pool.Length||pool[index]==null)return;
        foreach(var p in pool[index])
        {
            if(p==null)continue;p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            if(tint!=Color.white){var main=p.main;main.startColor=tint;}p.Play(true);
        }
    }
    void LateUpdate()
    {
        itemFeedback.Advance(Time.deltaTime);
        if(player.IsPlaying&&!player.IsDead)actions.Advance(Time.deltaTime);
        if(!movement.IsDashing)previousDash=false;
        bool visible=player!=null&&player.IsPlaying&&!player.IsDead;
        desired[0]=visible&&statuses!=null&&statuses.IsFrozen;desired[1]=visible&&statuses!=null&&statuses.SlimeSeconds>0;
        desired[2]=visible&&statuses!=null&&statuses.HeatSeconds>0;desired[3]=visible&&statuses!=null&&statuses.MarkSeconds>0;
        for(int i=0;i<activeStates.Length;i++)
        {
            if(desired[i]!=activeStates[i])
            {
                activeStates[i]=desired[i];
                if(desired[i])Play(states,i,Color.white);
                else if(i<states.Length&&states[i]!=null)foreach(var p in states[i])if(p!=null)p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if(desired[i]&&i<states.Length&&states[i]!=null&&states[i].Length>0&&!states[i][0].IsAlive(true))Play(states,i,Color.white);
        }
        Color tint=desired[0]?new Color(.25f,.8f,1,.48f):desired[1]?new Color(.3f,1,.2f,.25f):desired[2]?new Color(1,.25f,.05f,.3f):desired[3]?new Color(1,.1f,.25f,.25f):Color.clear;
        for(int i=0;i<sources.Length;i++)
        {
            var source=sources[i];var overlay=overlays[i];if(source==null||overlay==null)continue;
            overlay.enabled=tint.a>0&&source.enabled&&source.gameObject.activeInHierarchy;
            if(overlay.enabled){overlay.sprite=source.sprite;overlay.flipX=source.flipX;overlay.flipY=source.flipY;overlay.color=tint;}
        }
    }
}
