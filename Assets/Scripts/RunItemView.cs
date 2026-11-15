using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class RunItemView:MonoBehaviour
{
    [Serializable] public sealed class Card
    {public RectTransform root;public Button button;public Image icon;public TMP_Text title,description,rank,tags;}
    [Serializable] public sealed class HudSlot
    {public Image icon;public TMP_Text rank,status;public HubPanelGraphic frame;}
    [SerializeField] private GameObject modal;
    [SerializeField] private RectTransform design,hud;
    [SerializeField] private TMP_Text title,hint,rerollLabel;
    [SerializeField] private TMP_Text keyboardHint;
    [SerializeField] private Button reroll,skip;
    [SerializeField] private Card[] cards;
    [SerializeField] private HudSlot[] slots;
    [SerializeField] private CanvasGroup modalGroup;
    [SerializeField] private CanvasGroup[] cardGroups;
    private RunItemDraft draft;
    private RunItemController items;
    private RectTransform canvasRect;
    private FirstRunTutorialView tutorialView;
    private bool lastTutorialFooter;
    private Vector2 lastSize;
    private Rect lastSafe;
    private RunLoadoutHud schematic;
    private bool bound;
    private float revealTime=-1,designScale=1;
    private bool revealActive;
    private GameObject activatedCanvas;
    private GameObject previousSelection;
    private bool ownsSelection,focusPending,lastRerollAvailable;
    public bool KeyboardReady=>draft!=null&&draft.IsOpen&&draft.InputReady&&!revealActive;
    public void Bind(RunItemDraft source,RunItemController controller)
    {
        if(bound)return;bound=true;draft=source;items=controller;canvasRect=FindCanvasRect();
        for(int i=0;i<cards.Length;i++){int index=i;cards[i].button.onClick.AddListener(()=>draft.Choose(index));}
        reroll.onClick.AddListener(draft.Reroll);skip.onClick.AddListener(draft.Skip);
        hud.gameObject.SetActive(false);
        var diagram=new GameObject("Machine loadout",typeof(RectTransform),typeof(RunLoadoutHud));
        diagram.transform.SetParent(hud.parent,false);
        diagram.transform.SetSiblingIndex(hud.GetSiblingIndex()+1);
        hud=(RectTransform)diagram.transform;
        schematic=diagram.GetComponent<RunLoadoutHud>();
        schematic.Initialize(items,canvasRect,title.font);
        items.Changed+=RefreshHud;items.Player.RunPhaseChanged+=PhaseChanged;Show(false);RefreshHud();Layout();
    }
    private void OnDestroy(){RestoreSelection();if(items!=null){items.Changed-=RefreshHud;if(items.Player!=null)items.Player.RunPhaseChanged-=PhaseChanged;}}
    private void OnDisable()=>RestoreSelection();
    private void PhaseChanged(RunPhase phase)=>RefreshHud();
    public void Show(bool open)
    {
        // The hub hides the run HUD, but the starter draft must be visible before departure.
        if(open&&canvasRect!=null&&!canvasRect.gameObject.activeSelf)
        {activatedCanvas=canvasRect.gameObject;activatedCanvas.SetActive(true);}
        if(modal!=null)modal.SetActive(open);
        if(open)
        {
            if(!ownsSelection)
            {previousSelection=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;ownsSelection=true;}
            ClearWindowSelection();focusPending=true;
            transform.SetAsLastSibling();Layout();BeginReveal();
        }
        else
        {
            RestoreSelection();
            revealActive=false;revealTime=-1;if(modalGroup!=null)modalGroup.alpha=1;
            if(activatedCanvas!=null)
            {if(items!=null&&items.Player.Phase==RunPhase.WaitingForStart)activatedCanvas.SetActive(false);activatedCanvas=null;}
        }
    }
    public void Refresh()
    {
        if(draft?.Service==null)return;
        bool upgrading=items.Inventory.Count>=items.Inventory.AvailableCapacity;
        title.text=DrillLanguage.IsEnglish?(upgrading?"UPGRADE EQUIPMENT":"CHOOSE AN UPGRADE"):(upgrading?"УЛУЧШИТЕ СНАРЯЖЕНИЕ":"ВЫБЕРИТЕ УЛУЧШЕНИЕ");
        hint.text=(DrillLanguage.IsEnglish?"BONUSES ":"БОНУСЫ ")+items.Inventory.GroupCount(false)+"/"+items.Inventory.BonusCapacity+
            (DrillLanguage.IsEnglish?"   MOUNTS ":"   ОБВЕСЫ ")+items.Inventory.GroupCount(true)+"/"+items.Inventory.AttachmentCapacity;
        if(keyboardHint!=null)
        {
            keyboardHint.gameObject.SetActive(!Application.isMobilePlatform);
            keyboardHint.text=DrillLanguage.IsEnglish?"ARROWS: SELECT   ENTER / SPACE: CONFIRM":"СТРЕЛКИ: ВЫБОР   ENTER / ПРОБЕЛ: ПРИНЯТЬ";
        }
        rerollLabel.text="ОБНОВИТЬ: "+draft.RerollPrice;reroll.interactable=draft.CanReroll;
        for(int i=0;i<cards.Length;i++)
        {
            var card=cards[i];bool visible=i<draft.Service.OfferCount;card.root.gameObject.SetActive(visible);if(!visible)continue;
            var item=draft.Service.Offers[i];var own=items.Inventory.Find(item.ItemNumber);int next=own!=null?own.Rank+1:1;
            bool attachment=PassiveModuleCatalog.Contains(item.ItemNumber);
            var panel=card.root.GetComponent<RunItemPanelGraphic>();if(panel!=null)panel.Style=attachment?RunItemPanelGraphic.Surface.Attachment:RunItemPanelGraphic.Surface.Item;
            card.title.color=attachment?new Color32(255,192,82,255):new Color32(130,220,239,255);
            card.rank.color=attachment?new Color32(233,176,103,255):new Color32(136,189,213,255);
            card.tags.color=item.Rarity==ArtifactDefinition.RarityKind.Medium?new Color32(188,169,234,255):attachment?new Color32(191,153,103,255):new Color32(119,174,195,255);
            string type=DrillLanguage.IsEnglish?(attachment?"ATTACHMENT":"ITEM"):(attachment?"ОБВЕС":"ПРЕДМЕТ");
            card.icon.sprite=item.Icon;card.title.text=item.DisplayName;card.rank.text="["+(i+1)+"]  "+type+" / "+(own!=null?RankLabel(item,own.Rank)+" → "+RankLabel(item,next):RankLabel(item,1));
            card.description.text=own!=null?RunItemDescriptions.DescribeUpgrade(item.ItemNumber,item.Rank(own.Rank),item.Rank(next)):item.Describe(next);
            card.description.text+=items.StatPreview(item,next);
            card.tags.text=(item.Rarity==ArtifactDefinition.RarityKind.Medium?(DrillLanguage.IsEnglish?"MEDIUM RARITY":"СРЕДНЯЯ РЕДКОСТЬ"):Category(item.Category))+" / "+Tags(item.BuildTags);card.button.interactable=true;
        }
        ClearWindowSelection();focusPending=true;Layout();BeginReveal();
    }
    private void BeginReveal()
    {
        if(modal==null||!modal.activeSelf)return;
        revealTime=0;revealActive=true;AnimateReveal();
    }
    private void AnimateReveal()
    {
        if(!revealActive)return;
        bool showActions=revealTime>=.45f;
        if(reroll.gameObject.activeSelf!=showActions)reroll.gameObject.SetActive(showActions);
        if(skip.gameObject.activeSelf!=showActions)skip.gameObject.SetActive(showActions);
        float panel=Mathf.Clamp01(revealTime/.22f);panel=1-(1-panel)*(1-panel)*(1-panel);
        if(modalGroup!=null)modalGroup.alpha=panel;
        design.localScale=Vector3.one*designScale*Mathf.Lerp(.92f,1f,panel);
        bool complete=true;
        for(int i=0;i<cards.Length;i++)
        {
            float t=Mathf.Clamp01((revealTime-.45f-i*.075f)/.24f);
            float eased=1-(1-t)*(1-t)*(1-t);
            cards[i].root.localScale=Vector3.one*(Mathf.Lerp(.84f,1f,eased)+.045f*Mathf.Sin(Mathf.PI*t)*(1-t));
            if(cardGroups!=null&&i<cardGroups.Length&&cardGroups[i]!=null)
            {cardGroups[i].alpha=eased;cardGroups[i].interactable=t>=.8f;cardGroups[i].blocksRaycasts=t>=.8f;}
            if(t<1)complete=false;
        }
        if(complete){revealActive=false;design.localScale=Vector3.one*designScale;}
    }
    public static string Roman(int rank)=>rank==1?"I":rank==2?"II":"III";
    public static string RankLabel(ArtifactDefinition item,int rank)=>item.Stackable?"×"+rank:Roman(rank);
    public static string Category(ItemCategory category)
    {if(category==(ItemCategory.Stats|ItemCategory.Gameplay))return "ХАРАКТЕРИСТИКИ + МЕХАНИКА";if(category==ItemCategory.Stats)return "ХАРАКТЕРИСТИКИ";if(category==ItemCategory.Gameplay)return "МЕХАНИКА";return "УСЛОВНОЕ УСИЛЕНИЕ";}
    public static string Tags(ItemBuildTags tags)
    {
        if((tags&ItemBuildTags.Drill)!=0)return "УДАРНЫЙ БУР";if((tags&ItemBuildTags.Mobility)!=0)return "КРЕЙСЕР";
        if((tags&ItemBuildTags.Demolition)!=0)return "ПОДРЫВНИК";if((tags&ItemBuildTags.Defence)!=0)return "БРОНИРОВАННЫЙ";
        if((tags&ItemBuildTags.Mining)!=0)return "СТАРАТЕЛЬ";return "КАТАЛИЗАТОР";
    }
    private void RefreshHud()
    {
        if(!bound||this==null||hud==null)return;
        hud.gameObject.SetActive(items.Player.IsPlaying&&!items.Player.IsDead);
        schematic.Refresh();
    }
    private void LateUpdate()
    {
        if(!bound)return;
        if(canvasRect.rect.size!=lastSize||Screen.safeArea!=lastSafe||TutorialFooter!=lastTutorialFooter)Layout();
        if(revealActive){revealTime+=Time.unscaledDeltaTime;AnimateReveal();}
        if(draft!=null&&draft.IsOpen){reroll.interactable=draft.CanReroll;skip.interactable=draft.InputReady;}
        if(draft!=null&&draft.IsOpen)
        {
            if(lastRerollAvailable!=reroll.IsInteractable()){lastRerollAvailable=reroll.IsInteractable();ConfigureNavigation();}
            if(focusPending&&KeyboardReady&&EventSystem.current!=null&&draft.Service.OfferCount>0)
            {cards[0].button.Select();focusPending=false;}
        }
    }
    private bool TutorialFooter=>modal!=null&&modal.activeSelf&&tutorialView!=null&&tutorialView.Visible;
    private void Layout()
    {
        if(canvasRect==null)canvasRect=FindCanvasRect();
        if(canvasRect==null)return;
        if(tutorialView==null)tutorialView=FindFirstObjectByType<FirstRunTutorialView>(FindObjectsInactive.Include);
        lastSize=canvasRect.rect.size;lastSafe=Screen.safeArea;
        Rect area=MenuViewport.SafeRect(canvasRect);
        lastTutorialFooter=TutorialFooter;
        if(lastTutorialFooter)area=FirstRunTutorialView.ReserveFooter(area);
        float width=area.width,height=area.height;
        bool landscape=width>height*1.25f;
        Vector2 native=landscape?new Vector2(960,360):new Vector2(360,600);
        design.sizeDelta=native;float scale=Mathf.Min(width/(native.x+24),height/(native.y+24));designScale=scale;design.localScale=Vector3.one*scale;
        design.anchoredPosition=area.center-canvasRect.rect.center;
        title.rectTransform.anchoredPosition=new Vector2(0,native.y*.5f-28);hint.rectTransform.anchoredPosition=new Vector2(0,native.y*.5f-52);
        title.rectTransform.sizeDelta=new Vector2(native.x-32,24);hint.rectTransform.sizeDelta=new Vector2(native.x-32,14);
        if(keyboardHint!=null)
        {keyboardHint.rectTransform.anchoredPosition=new Vector2(0,native.y*.5f-67);keyboardHint.rectTransform.sizeDelta=new Vector2(native.x-64,11);}
        for(int i=0;i<cards.Length;i++)
        {
            var c=cards[i];c.root.anchoredPosition=landscape?new Vector2((i-1)*304,-2):new Vector2(0,(1-i)*146);
            c.root.sizeDelta=landscape?new Vector2(292,194):new Vector2(300,136);
            float top=c.root.sizeDelta.y*.5f;
            c.icon.rectTransform.anchoredPosition=new Vector2(-c.root.sizeDelta.x*.5f+28,top-28);
            c.title.rectTransform.anchoredPosition=new Vector2(23,top-18);c.title.rectTransform.sizeDelta=new Vector2(c.root.sizeDelta.x-78,22);
            c.rank.rectTransform.anchoredPosition=new Vector2(23,top-36);c.rank.rectTransform.sizeDelta=new Vector2(c.root.sizeDelta.x-78,12);
            c.description.rectTransform.anchoredPosition=new Vector2(0,-11);c.description.rectTransform.sizeDelta=new Vector2(c.root.sizeDelta.x-24,c.root.sizeDelta.y-76);
            c.tags.rectTransform.anchoredPosition=new Vector2(0,-top+13);c.tags.rectTransform.sizeDelta=new Vector2(c.root.sizeDelta.x-24,12);
        }
        float actionLift=landscape?44:48;
        ((RectTransform)reroll.transform).anchoredPosition=new Vector2(-82,-native.y*.5f+actionLift);
        ((RectTransform)skip.transform).anchoredPosition=new Vector2(82,-native.y*.5f+actionLift);
        ConfigureNavigation();
    }
    private RectTransform FindCanvasRect()
    {
        var canvases=GetComponentsInParent<Canvas>(true);
        return canvases.Length>0?canvases[canvases.Length-1].transform as RectTransform:null;
    }
    private void ConfigureNavigation()
    {
        int count=draft?.Service!=null?Mathf.Min(cards.Length,draft.Service.OfferCount):cards.Length;
        if(count==0)return;bool landscape=design.rect.width>design.rect.height;
        var action=reroll.IsInteractable()?reroll:skip;
        for(int i=0;i<count;i++)
        {
            var before=cards[Mathf.Max(0,i-1)].button;var after=cards[Mathf.Min(count-1,i+1)].button;
            cards[i].button.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=before,selectOnRight=after,
                selectOnUp=landscape?cards[i].button:before,selectOnDown=landscape?(i==count-1?skip:action):(i<count-1?after:action)};
        }
        var last=cards[count-1].button;
        reroll.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=landscape?cards[0].button:last,selectOnLeft=skip,selectOnRight=skip};
        skip.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=last,selectOnLeft=action,selectOnRight=action};
    }
    public void SelectNextControl(bool reverse)
    {
        if(!KeyboardReady||EventSystem.current==null)return;
        int count=Mathf.Min(cards.Length,draft.Service.OfferCount),total=count+2;
        var selected=EventSystem.current.currentSelectedGameObject;int index=-1;
        for(int i=0;i<total;i++)if(Control(i,count).gameObject==selected){index=i;break;}
        for(int i=0;i<total;i++)
        {
            index=(index+(reverse?-1:1)+total)%total;var button=Control(index,count);
            if(button.gameObject.activeInHierarchy&&button.IsInteractable()){button.Select();focusPending=false;return;}
        }
    }
    private Button Control(int index,int count)=>index<count?cards[index].button:index==count?reroll:skip;
    private void ClearWindowSelection()
    {
        var events=EventSystem.current;if(events==null)return;
        var selected=events.currentSelectedGameObject;
        if(ownsSelection&&(selected==previousSelection||selected!=null&&design!=null&&selected.transform.IsChildOf(design)))events.SetSelectedGameObject(null);
    }
    private void RestoreSelection()
    {
        if(!ownsSelection)return;ownsSelection=false;focusPending=false;
        var events=EventSystem.current;
        if(events!=null&&(events.currentSelectedGameObject==null||design!=null&&events.currentSelectedGameObject.transform.IsChildOf(design)))
            events.SetSelectedGameObject(previousSelection!=null&&previousSelection.activeInHierarchy?previousSelection:null);
        previousSelection=null;
    }
}
