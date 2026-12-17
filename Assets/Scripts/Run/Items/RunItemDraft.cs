using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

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
    public void Roll() => RollFeatured(false, false);

    // Reserve one of the ordinary, eligible choices. This never grants an item,
    // bypasses requirements or turns a reroll into another guaranteed offer.
    internal bool RollFeatured(bool capsule, bool support)
    {
        items.RefreshCapacity();
        OfferCount=0;Array.Clear(Offers,0,Offers.Length);int count=0;ItemBuildTags tags=ItemBuildTags.None;
        for(int i=0;i<items.Inventory.Count;i++)tags|=items.Inventory.Get(i).Definition.BuildTags;
        for(int i=0;i<candidates.Length;i++)
        {
            var d=catalog.Get(i);
            if(d!=null&&items.Inventory.CanTake(d)&&items.MeetsRequirements(d)&&
                (d.UnlockedByDefault||items.Economy?.Progression?.IsArtifactOwned(d.Id)==true))candidates[count++]=d;
        }
        int featured = -1;
        if (capsule || support)
        {
            int matches = 0;
            for (int i = 0; i < count; i++)
            {
                var candidate = candidates[i];
                if (capsule)
                {
                    if (candidate.Id != RockProgression.TutorialArtifactId) continue;
                    featured = i;
                    break;
                }
                // Damage, move capacity, emergency reserve, refund or recovery.
                if (candidate.ItemNumber is 1 or 5 or 8 or 9 or 10 && random.Next(++matches) == 0)
                    featured = i;
            }
        }
        if (featured >= 0)
        {
            Offers[OfferCount++] = candidates[featured];
            candidates[featured] = candidates[--count];
            candidates[count] = null;
        }
        for(int slot=0;OfferCount<Offers.Length&&count>0;slot++)
        {
            int selected=-1;
            if(tags!=ItemBuildTags.None&&items.Inventory.Count<items.Inventory.AvailableCapacity&&slot<2)
                selected=Pick(count,tags,slot==0);
            if(selected<0)selected=Pick(count,ItemBuildTags.None,false);
            Offers[OfferCount++]=candidates[selected];candidates[selected]=candidates[--count];candidates[count]=null;
        }
        Array.Clear(candidates,0,candidates.Length);
        return featured >= 0;
    }
    private int Pick(int count,ItemBuildTags tags,bool synergy)
    {
        double total=0;
        for(int i=0;i<count;i++)if(tags==ItemBuildTags.None||Matches(candidates[i],tags)==synergy)total+=candidates[i].SelectionWeight;
        if(total<=0)return -1;double roll=random.NextDouble()*total;int last=-1;
        for(int i=0;i<count;i++)
        {
            if(tags!=ItemBuildTags.None&&Matches(candidates[i],tags)!=synergy)continue;
            last=i;roll-=candidates[i].SelectionWeight;if(roll<0)return i;
        }
        return last;
    }
    // Repeated antenna pickups remain weighted drops instead of becoming a
    // guaranteed synergy offer after the first stack.
    private static bool Matches(ArtifactDefinition item,ItemBuildTags tags)=>!item.Stackable&&(item.BuildTags&tags)!=0;
}

[DisallowMultipleComponent]
public sealed class RunItemDraft:MonoBehaviour
{
    [SerializeField] private RunItemController items;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private HubController hub;
    [SerializeField] private RunPauseController pause;
    [SerializeField] private RunItemView view;
    [SerializeField,Min(0)] private float inputDelay=.65f;
    private RockGridSpawner grid;
    private FirstRunTutorial tutorial;
    private ItemDraftService service;
    private int pendingRewards,lastRewardedLevel;
    private bool starterDone,starterPending,choosing;
    private bool supportOffered;
    public bool IsOpen {get;private set;}
    private int rerollsUsed;
    private float inputReadyAt;
    public long RerollPrice=>100L*(rerollsUsed+1L);
    public bool InputReady=>Time.unscaledTime>=inputReadyAt;
    public bool CanReroll=>InputReady&&(items?.Economy?.Progression?.Balance??0)>=RerollPrice;
    public int PendingRewards=>pendingRewards;
    public ItemDraftService Service=>service;
    internal bool HasEarnedFirstRunDraft { get; private set; }
    private void Awake()
    {
        if(items==null)items=GetComponent<RunItemController>();if(movement==null)movement=GetComponent<PlayerMovement>();
        if(hub==null)hub=GetComponent<HubController>();if(pause==null)pause=GetComponent<RunPauseController>();
        tutorial=GetComponent<FirstRunTutorial>();
    }
    private void Start()
    {
        grid=FindFirstObjectByType<RockGridSpawner>();
        service=new ItemDraftService(items,items.Economy?.Artifacts,unchecked((int)(items.Economy?.Inventory?.RunNumber??0)*7919+Environment.TickCount));
        lastRewardedLevel=items.Player.Level;items.Player.LevelChanged+=LevelChanged;items.Player.Died+=OnDeath;items.Player.RunPhaseChanged+=OnPhase;
        view?.Bind(this,items);
    }
    private void OnDestroy()
    {if(items!=null&&items.Player!=null){items.Player.LevelChanged-=LevelChanged;items.Player.Died-=OnDeath;items.Player.RunPhaseChanged-=OnPhase;}}
    private void OnPhase(RunPhase phase)
    {
        if(phase!=RunPhase.WaitingForStart)return;
        rerollsUsed=0;
        supportOffered=false;
        HasEarnedFirstRunDraft=false;
    }
    private void OnDisable(){IsOpen=false;if(pause!=null)pause.Set(RunPauseReason.ItemChoice,false);}
    private void LevelChanged(int level)
    {
        if(level<=lastRewardedLevel)return;
        pendingRewards+=level-lastRewardedLevel;
        lastRewardedLevel=level;
        HasEarnedFirstRunDraft=true;
    }
    private void Update()
    {
        if(!IsOpen&&pendingRewards>0&&items.Player.IsPlaying){TryOpenPending();return;}
        if(!IsOpen||!InputReady||(view!=null&&!view.KeyboardReady))return;
        var keyboard=Keyboard.current;if(keyboard==null)return;
        var selected=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
        if(selected!=null&&(selected.GetComponent<TMPro.TMP_InputField>()!=null||selected.GetComponent<UnityEngine.UI.InputField>()!=null))return;
        if(keyboard.digit1Key.wasPressedThisFrame||keyboard.numpad1Key.wasPressedThisFrame){Choose(0);return;}
        if(keyboard.digit2Key.wasPressedThisFrame||keyboard.numpad2Key.wasPressedThisFrame){Choose(1);return;}
        if(keyboard.digit3Key.wasPressedThisFrame||keyboard.numpad3Key.wasPressedThisFrame){Choose(2);return;}
        if(keyboard.tabKey.wasPressedThisFrame)view?.SelectNextControl(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed);
        // Arrows / WASD and Enter / Space use the scene's existing EventSystem.
    }
    public bool InterceptLaunch()
    {
        if(starterDone)return false;
        if(tutorial!=null&&tutorial.DefersStarterDraft)
        {
            starterDone=true;
            return false;
        }
        if(service==null||items.Player.IsDead)return true;
        starterPending=true;
        if(!IsOpen)Open();return true;
    }
    public bool TryOpenPending()
    {
        if(grid!=null&&grid.TunnelDefersChoices)return false;
        if(items!=null&&items.Opponent is { IsSpinning: true, IsQuickSpin: false })return false;
        if(IsOpen)return true;
        if(service==null||pendingRewards<=0||items.IsResolving||movement.IsMoving||items.Player.IsDead)return false;
        Open();return IsOpen;
    }
    internal void AwardDeferredStarterIfNeeded()
    {
        var player=items.Player;
        if(HasEarnedFirstRunDraft||!player.IsPlaying||player.IsHubLaunching||player.IsDead)return;
        // A normal level reward covers the deferred starter, so natural XP cannot queue the same reward again.
        player.AddExperience(player.ExperienceToNextLevel-player.CurrentExperience,player.transform.position,null);
    }
    private void RollNewReward()
    {
        var profile = items.Economy?.Progression;
        bool capsule = profile?.PendingCapsuleDemo == true;
        if (profile?.PendingMoveRockDemo == true && profile.FindScanSlot(RockProgression.TutorialRockId) >= 0)
            supportOffered = true; // The guided pickup is this run's opportunity.
        bool support = !supportOffered && profile != null && profile.TutorialCompleted && profile.AssistTier == 2;
        if (!service.RollFeatured(capsule, support)) return;
        supportOffered = true;
        if (capsule) profile.MarkCapsuleOffered();
    }

    private void Open()
    {
        RollNewReward();
        if(service.OfferCount==0)
        {
            if(starterPending){starterPending=false;starterDone=true;hub?.RequestLaunch();}
            else{items.Economy?.Inventory?.AddBonus(3L*pendingRewards);pendingRewards=0;}
            return;
        }
        IsOpen=true;inputReadyAt=Time.unscaledTime+inputDelay;movement.DiscardInput();pause.Set(RunPauseReason.ItemChoice,true);view?.Show(true);view?.Refresh();
    }
    public bool Choose(int index)
    {
        if(!IsOpen||!InputReady||choosing||index<0||index>=service.OfferCount||items.Player.IsDead)return false;
        choosing=true;
        bool success=items.TryTake(service.Offers[index]);
        if(success)ConsumeReward();choosing=false;return success;
    }
    public void Skip(){if(IsOpen&&InputReady&&!choosing&&!items.Player.IsDead){choosing=true;ConsumeReward();choosing=false;}}
    public void Reroll(){if(!IsOpen||choosing||!CanReroll||items.Economy?.Progression?.TrySpend(RerollPrice)!=true)return;rerollsUsed++;service.Roll();inputReadyAt=Time.unscaledTime+inputDelay;view?.Refresh();}
    private void ConsumeReward()
    {
        bool launch=starterPending;
        if(launch){starterPending=false;starterDone=true;}else pendingRewards=Mathf.Max(0,pendingRewards-1);
        if(!launch&&pendingRewards>0)
        {
            RollNewReward();
            if(service.OfferCount>0){inputReadyAt=Time.unscaledTime+inputDelay;view?.Refresh();return;}
            items.Economy?.Inventory?.AddBonus(3L*pendingRewards);pendingRewards=0;
        }
        IsOpen=false;view?.Show(false);movement.DiscardInput();pause.Set(RunPauseReason.ItemChoice,false);
        if(launch)hub?.RequestLaunch();else movement.ResumeAfterItemChoice();
    }
    private void OnDeath(){pendingRewards=0;IsOpen=false;view?.Show(false);pause?.Set(RunPauseReason.ItemChoice,false);}
}
