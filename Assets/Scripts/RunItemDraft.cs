using System;
using UnityEngine;

// Selection is independent of Unity's world/critical RNG and allocates no lists per roll.
public sealed class ItemDraftService
{
    private readonly RunItemController items;
    private readonly ArtifactCatalog catalog;
    private readonly System.Random random;
    private readonly ArtifactDefinition[] candidates;
    public readonly ArtifactDefinition[] Offers=new ArtifactDefinition[3];
    public int OfferCount {get;private set;}
    public ItemDraftService(RunItemController items,ArtifactCatalog catalog,int seed)
    {this.items=items;this.catalog=catalog;random=new System.Random(seed);candidates=new ArtifactDefinition[catalog!=null?catalog.Count:0];}
    public void Roll()
    {
        OfferCount=0;Array.Clear(Offers,0,Offers.Length);int count=0;ItemBuildTags tags=ItemBuildTags.None;
        for(int i=0;i<items.Inventory.Count;i++)tags|=items.Inventory.Get(i).Definition.BuildTags;
        for(int i=0;i<candidates.Length;i++)
        {
            var d=catalog.Get(i);
            if(d!=null&&items.Inventory.CanTake(d)&&items.MeetsRequirements(d)&&
                (d.UnlockedByDefault||items.Economy?.Progression?.IsArtifactOwned(d.Id)==true))candidates[count++]=d;
        }
        for(int slot=0;slot<3&&count>0;slot++)
        {
            int selected=-1,matched=0;
            if(tags!=ItemBuildTags.None&&items.Inventory.Count<6&&slot<2)
                for(int i=0;i<count;i++)
                {
                    bool synergy=(candidates[i].BuildTags&tags)!=0;
                    if(synergy==(slot==0)&&random.Next(++matched)==0)selected=i;
                }
            if(selected<0)selected=random.Next(count);
            Offers[OfferCount++]=candidates[selected];candidates[selected]=candidates[--count];candidates[count]=null;
        }
        Array.Clear(candidates,0,candidates.Length);
    }
}

[DisallowMultipleComponent]
public sealed class RunItemDraft:MonoBehaviour
{
    [SerializeField] private RunItemController items;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private HubController hub;
    [SerializeField] private RunPauseController pause;
    [SerializeField] private RunItemView view;
    [SerializeField,Min(0)] private int rerolls=2;
    private ItemDraftService service;
    private int pendingRewards,lastRewardedLevel;
    private bool starterDone,starterPending,choosing;
    public bool IsOpen {get;private set;}
    public int Rerolls {get;private set;}
    public int PendingRewards=>pendingRewards;
    public ItemDraftService Service=>service;
    private void Awake()
    {
        if(items==null)items=GetComponent<RunItemController>();if(movement==null)movement=GetComponent<PlayerMovement>();
        if(hub==null)hub=GetComponent<HubController>();if(pause==null)pause=GetComponent<RunPauseController>();Rerolls=rerolls;
    }
    private void Start()
    {
        service=new ItemDraftService(items,items.Economy?.Artifacts,unchecked((int)(items.Economy?.Inventory?.RunNumber??0)*7919+Environment.TickCount));
        lastRewardedLevel=items.Player.Level;items.Player.LevelChanged+=LevelChanged;items.Player.Died+=OnDeath;
        view?.Bind(this,items);
    }
    private void OnDestroy()
    {if(items!=null&&items.Player!=null){items.Player.LevelChanged-=LevelChanged;items.Player.Died-=OnDeath;}}
    private void OnDisable(){IsOpen=false;if(pause!=null)pause.Set(RunPauseReason.ItemChoice,false);}
    private void LevelChanged(int level)
    {if(level<=lastRewardedLevel)return;pendingRewards+=level-lastRewardedLevel;lastRewardedLevel=level;}
    private void Update(){if(!IsOpen&&pendingRewards>0&&items.Player.IsPlaying)TryOpenPending();}
    public bool InterceptLaunch()
    {
        if(starterDone)return false;
        if(service==null||items.Player.IsDead)return true;
        starterPending=true;
        if(!IsOpen)Open();return true;
    }
    public bool TryOpenPending()
    {
        if(pause!=null&&pause.KatokSlowdownActive)return false;
        if(IsOpen)return true;
        if(service==null||pendingRewards<=0||items.IsResolving||movement.IsMoving||items.Player.IsDead)return false;
        Open();return IsOpen;
    }
    private void Open()
    {
        service.Roll();
        if(service.OfferCount==0)
        {
            if(starterPending){starterPending=false;starterDone=true;hub?.RequestLaunch();}
            else{items.Economy?.Inventory?.AddBonus(3L*pendingRewards);pendingRewards=0;}
            return;
        }
        IsOpen=true;movement.DiscardInput();pause.Set(RunPauseReason.ItemChoice,true);view?.Show(true);view?.Refresh();
    }
    public bool Choose(int index)
    {
        if(!IsOpen||choosing||index<0||index>=service.OfferCount||items.Player.IsDead)return false;
        choosing=true;
        bool success=items.TryTake(service.Offers[index]);
        if(success)ConsumeReward();choosing=false;return success;
    }
    public void Skip(){if(IsOpen&&!choosing&&!items.Player.IsDead){choosing=true;ConsumeReward();choosing=false;}}
    public void Reroll(){if(!IsOpen||choosing||Rerolls<=0)return;Rerolls--;service.Roll();view?.Refresh();}
    private void ConsumeReward()
    {
        bool launch=starterPending;
        if(launch){starterPending=false;starterDone=true;}else pendingRewards=Mathf.Max(0,pendingRewards-1);
        if(!launch&&pendingRewards>0)
        {
            service.Roll();
            if(service.OfferCount>0){view?.Refresh();return;}
            items.Economy?.Inventory?.AddBonus(3L*pendingRewards);pendingRewards=0;
        }
        IsOpen=false;view?.Show(false);movement.DiscardInput();pause.Set(RunPauseReason.ItemChoice,false);
        if(launch)hub?.RequestLaunch();else movement.ResumeAfterItemChoice();
    }
    private void OnDeath(){pendingRewards=0;IsOpen=false;view?.Show(false);pause?.Set(RunPauseReason.ItemChoice,false);}
}
