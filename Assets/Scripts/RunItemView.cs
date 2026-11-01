using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class RunItemView:MonoBehaviour
{
    [Serializable] public sealed class Card
    {public RectTransform root;public Button button;public Image icon;public TMP_Text title,description,rank,tags;}
    [Serializable] public sealed class HudSlot
    {public Image icon;public TMP_Text rank,status;public HubPanelGraphic frame;}
    [SerializeField] private GameObject modal;
    [SerializeField] private RectTransform design,hud;
    [SerializeField] private TMP_Text title,hint,rerollLabel;
    [SerializeField] private Button reroll,skip;
    [SerializeField] private Card[] cards;
    [SerializeField] private HudSlot[] slots;
    [SerializeField] private CanvasGroup modalGroup;
    [SerializeField] private CanvasGroup[] cardGroups;
    private RunItemDraft draft;
    private RunItemController items;
    private RectTransform canvasRect;
    private Vector2 lastSize;
    private Rect lastSafe;
    private readonly int[] displayedStatus={int.MinValue,int.MinValue,int.MinValue,int.MinValue,int.MinValue,int.MinValue};
    private bool bound;
    private float revealTime=-1,designScale=1;
    private bool revealActive;
    public void Bind(RunItemDraft source,RunItemController controller)
    {
        if(bound)return;bound=true;draft=source;items=controller;canvasRect=GetComponentInParent<Canvas>().rootCanvas.transform as RectTransform;
        for(int i=0;i<cards.Length;i++){int index=i;cards[i].button.onClick.AddListener(()=>draft.Choose(index));}
        reroll.onClick.AddListener(draft.Reroll);skip.onClick.AddListener(draft.Skip);
        items.Changed+=RefreshHud;items.Player.RunPhaseChanged+=PhaseChanged;Show(false);RefreshHud();Layout();
    }
    private void OnDestroy(){if(items!=null){items.Changed-=RefreshHud;if(items.Player!=null)items.Player.RunPhaseChanged-=PhaseChanged;}}
    private void PhaseChanged(RunPhase phase)=>RefreshHud();
    public void Show(bool open)
    {
        if(modal!=null)modal.SetActive(open);
        if(open){transform.SetAsLastSibling();Layout();BeginReveal();}
        else{revealActive=false;revealTime=-1;if(modalGroup!=null)modalGroup.alpha=1;}
    }
    public void Refresh()
    {
        if(draft?.Service==null)return;
        bool upgrading=items.Inventory.Count==6;
        title.text=upgrading?"УЛУЧШИТЕ ПРЕДМЕТ":"ВЫБЕРИТЕ ПРЕДМЕТ";
        hint.text=upgrading?"ЧИСЛА: БЫЛО → СТАНЕТ":"СЛОТЫ: "+items.Inventory.Count+" / 6 — ВЫБЕРИТЕ ОДИН";
        rerollLabel.text="ОБНОВИТЬ: "+draft.RerollPrice;reroll.interactable=draft.CanReroll;
        for(int i=0;i<cards.Length;i++)
        {
            var card=cards[i];bool visible=i<draft.Service.OfferCount;card.root.gameObject.SetActive(visible);if(!visible)continue;
            var item=draft.Service.Offers[i];var own=items.Inventory.Find(item.ItemNumber);int next=own!=null?own.Rank+1:1;
            card.icon.sprite=item.Icon;card.title.text=item.DisplayName;card.rank.text=own!=null?Roman(own.Rank)+" → "+Roman(next):"УРОВЕНЬ I";
            card.description.text=own!=null?RunItemDescriptions.DescribeUpgrade(item.ItemNumber,item.Rank(own.Rank),item.Rank(next)):item.Describe(next);
            card.tags.text=Category(item.Category)+" / "+Tags(item.BuildTags);card.button.interactable=true;
        }
        Layout();BeginReveal();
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
        if(!bound)return;
        hud.gameObject.SetActive(items.Player.IsPlaying&&!items.Player.IsDead);
        for(int i=0;i<slots.Length;i++)
        {
            var s=items.Inventory.Get(i);var h=slots[i];bool filled=s!=null;h.frame.SetPopulated(filled);h.icon.enabled=filled;
            if(filled){h.icon.sprite=s.Definition.Icon;h.rank.text=Roman(s.Rank);}else h.rank.text="";
            displayedStatus[i]=int.MinValue;h.status.text="";
        }
    }
    private void LateUpdate()
    {
        if(!bound)return;
        if(canvasRect.rect.size!=lastSize||Screen.safeArea!=lastSafe)Layout();
        if(revealActive){revealTime+=Time.unscaledDeltaTime;AnimateReveal();}
        if(draft!=null&&draft.IsOpen){reroll.interactable=draft.CanReroll;skip.interactable=draft.InputReady;}
        if(!hud.gameObject.activeSelf)return;
        for(int i=0;i<items.Inventory.Count;i++)
        {
            var s=items.Inventory.Get(i);int status=s.Used?-1:s.Cooldown>0?Mathf.CeilToInt(s.Cooldown):s.Settings.every>0?1000+s.Counter:0;
            if(status==displayedStatus[i])continue;displayedStatus[i]=status;
            slots[i].status.text=status<0?"×":status>=1000?s.Counter+"/"+s.Settings.every:status>0?status.ToString():"";
        }
    }
    private void Layout()
    {
        if(canvasRect==null)canvasRect=GetComponentInParent<Canvas>().rootCanvas.transform as RectTransform;
        if(canvasRect==null)return;
        Vector2 size=canvasRect.rect.size;Rect safe=Screen.safeArea;lastSize=size;lastSafe=safe;
        float width=size.x*safe.width/Mathf.Max(1,Screen.width),height=size.y*safe.height/Mathf.Max(1,Screen.height);
        bool landscape=width>height*1.25f;
        Vector2 native=landscape?new Vector2(960,360):new Vector2(360,600);
        design.sizeDelta=native;float scale=Mathf.Min(width/(native.x+24),height/(native.y+24));designScale=scale;design.localScale=Vector3.one*scale;
        design.anchoredPosition=new Vector2((safe.center.x/Mathf.Max(1,Screen.width)-.5f)*size.x,(safe.center.y/Mathf.Max(1,Screen.height)-.5f)*size.y);
        title.rectTransform.anchoredPosition=new Vector2(0,native.y*.5f-28);hint.rectTransform.anchoredPosition=new Vector2(0,native.y*.5f-52);
        title.rectTransform.sizeDelta=new Vector2(native.x-32,24);hint.rectTransform.sizeDelta=new Vector2(native.x-32,20);
        for(int i=0;i<cards.Length;i++)
        {
            var c=cards[i];c.root.anchoredPosition=landscape?new Vector2((i-1)*310,0):new Vector2(0,150-i*150);
            c.root.sizeDelta=landscape?new Vector2(292,230):new Vector2(328,140);
            float top=c.root.sizeDelta.y*.5f;
            c.icon.rectTransform.anchoredPosition=new Vector2(-c.root.sizeDelta.x*.5f+28,top-28);
            c.title.rectTransform.anchoredPosition=new Vector2(23,top-20);c.title.rectTransform.sizeDelta=new Vector2(c.root.sizeDelta.x-78,27);
            c.rank.rectTransform.anchoredPosition=new Vector2(23,top-41);c.rank.rectTransform.sizeDelta=new Vector2(c.root.sizeDelta.x-78,16);
            c.description.rectTransform.anchoredPosition=new Vector2(0,-6);c.description.rectTransform.sizeDelta=new Vector2(c.root.sizeDelta.x-24,c.root.sizeDelta.y-76);
            c.tags.rectTransform.anchoredPosition=new Vector2(0,-top+13);c.tags.rectTransform.sizeDelta=new Vector2(c.root.sizeDelta.x-24,14);
        }
        ((RectTransform)reroll.transform).anchoredPosition=new Vector2(-82,-native.y*.5f+30);
        ((RectTransform)skip.transform).anchoredPosition=new Vector2(82,-native.y*.5f+30);
        float hudScale=Mathf.Min(3f,Mathf.Min(width*.14f/64,height*.65f/360));
        hud.anchorMin=hud.anchorMax=hud.pivot=new Vector2(1,1);
        hud.sizeDelta=new Vector2(64,360);hud.localScale=Vector3.one*hudScale;
        float rightInset=(Screen.width-safe.xMax)/Mathf.Max(1,Screen.width)*size.x;
        float topInset=(Screen.height-safe.yMax)/Mathf.Max(1,Screen.height)*size.y;
        hud.anchoredPosition=new Vector2(-rightInset-8*hudScale,-topInset-75*hudScale);
        for(int i=0;i<slots.Length;i++)
        {
            var slot=slots[i].frame.rectTransform;
            slot.anchorMin=slot.anchorMax=slot.pivot=new Vector2(.5f,.5f);
            slot.anchoredPosition=new Vector2(0,(2.5f-i)*56);
            slots[i].rank.rectTransform.sizeDelta=new Vector2(20,12);
            slots[i].rank.rectTransform.anchoredPosition=new Vector2(-12,-17);
            slots[i].status.fontSize=8;
            slots[i].status.rectTransform.sizeDelta=new Vector2(26,12);
            slots[i].status.rectTransform.anchoredPosition=new Vector2(12,-17);
        }
    }
}
