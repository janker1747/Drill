using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Reusable, safe-area fitted pilot hiring window opened from the hub portrait.</summary>
public sealed class HubPilotSelector : MonoBehaviour
{
    private HubView hubView;
    private Image hubPortrait, portrait;
    private PilotDefinition[] pilots;
    private PlayerSystem player;
    private RockEconomy economy;
    private HubController hub;
    private RunItemController items;
    private GameObject overlay;
    private RectTransform design;
    private TMP_FontAsset font;
    private RectTransform portraitFrame;
    private TMP_Text heading, nameLabel, description, actionLabel, wallet, count, funds;
    private Button action, closeButton, previous, next, opener;
    private CanvasGroup hubGroup;
    private bool previousHubInteraction;
    private int index;
    private Vector3 portraitScale;
    private float idlePhase;
    private bool ready;
    public bool IsOpen => overlay != null && overlay.activeSelf;

    public void Initialize(HubView view, Image image, RectTransform badge, PilotDefinition[] entries, PlayerSystem owner, RockEconomy coins, HubController controller)
    {
        hubView=view; pilots=entries; player=owner; economy=coins; hub=controller;
        hubGroup=view.GetComponent<CanvasGroup>();
        items=owner!=null?owner.GetComponent<RunItemController>():null;
        var sample=view.GetComponentInChildren<TMP_Text>(true); font=sample!=null?sample.font:null;
        var button=image.GetComponent<Button>() ?? image.gameObject.AddComponent<Button>();
        button.transition=Selectable.Transition.None; button.targetGraphic=image; image.raycastTarget=true;
        button.onClick.AddListener(()=>Open(button));
        if(badge!=null&&badge.TryGetComponent<Graphic>(out var badgeGraphic))
        {
            var contact=badge.GetComponent<Button>()??badge.gameObject.AddComponent<Button>();
            contact.targetGraphic=badgeGraphic;
            badgeGraphic.raycastTarget=true;
            contact.onClick.AddListener(()=>Open(contact));
        }
        var art=new GameObject("Animated pilot art",typeof(RectTransform),typeof(Image));
        var artRect=(RectTransform)art.transform;artRect.SetParent(image.transform,false);
        artRect.pivot=new Vector2(.5f,0);
        artRect.anchorMin=Vector2.zero;artRect.anchorMax=Vector2.one;
        artRect.offsetMin=Vector2.zero;artRect.offsetMax=Vector2.down*8;
        hubPortrait=art.GetComponent<Image>();hubPortrait.sprite=image.sprite;hubPortrait.preserveAspect=true;
        hubPortrait.color=image.color;hubPortrait.raycastTarget=false;image.color=Color.clear;portraitScale=artRect.localScale;
        Build(); ready=true; RefreshSelected();
    }

    private void Build()
    {
        overlay=new GameObject("Pilot selection",typeof(RectTransform),typeof(Image),typeof(CanvasGroup));
        overlay.GetComponent<CanvasGroup>().ignoreParentGroups=true;
        var root=(RectTransform)overlay.transform; root.SetParent(transform,false); root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
        var shade=overlay.GetComponent<Image>();shade.color=WorkstationPalette.Scrim;shade.raycastTarget=true;
        design=Rect("Pilot console",root,Vector2.zero,new Vector2(440,690));
        var panel=design.gameObject.AddComponent<HubPanelGraphic>();panel.Style=HubPanelGraphic.PanelStyle.Frame;
        heading=Label(design,"ПИЛОТЫ",new Vector2(-115,313),new Vector2(190,44),30);
        wallet=Label(design,"",new Vector2(88,313),new Vector2(180,38),17);
        wallet.color=WorkstationPalette.Amber;
        closeButton=MakeButton(design,"X",new Vector2(190,313),new Vector2(44,40),Close);
        portraitFrame=Rect("Portrait frame",design,new Vector2(0,80),new Vector2(330,400));
        var bg=portraitFrame.gameObject.AddComponent<HubPanelGraphic>();bg.Style=HubPanelGraphic.PanelStyle.Inset;bg.raycastTarget=false;
        var imageRect=Rect("Full body",portraitFrame,Vector2.zero,new Vector2(314,390));
        imageRect.anchorMin=Vector2.zero;imageRect.anchorMax=Vector2.one;
        imageRect.offsetMin=new Vector2(8,5);imageRect.offsetMax=new Vector2(-8,-5);
        portrait=imageRect.gameObject.AddComponent<Image>();portrait.preserveAspect=true;portrait.raycastTarget=false;
        previous=MakeButton(design,"<",new Vector2(-185,80),new Vector2(46,55),()=>Change(-1));
        next=MakeButton(design,">",new Vector2(185,80),new Vector2(46,55),()=>Change(1));
        count=Label(design,"",new Vector2(0,-134),new Vector2(150,26),16);
        nameLabel=Label(design,"",new Vector2(0,-166),new Vector2(380,36),26);
        description=Label(design,"",new Vector2(0,-224),new Vector2(368,74),18);
        funds=Label(design,"",new Vector2(0,-273),new Vector2(368,22),15);
        funds.color=WorkstationPalette.Amber;
        action=MakeButton(design,"",new Vector2(0,-312),new Vector2(300,46),Confirm);
        actionLabel=action.GetComponentInChildren<TMP_Text>();
        WorkstationPalette.ApplyHubPanels(design);
        SetNavigation(closeButton,previous,next,action);
        SetNavigation(previous,closeButton,next,action);
        SetNavigation(next,previous,closeButton,action);
        SetNavigation(action,previous,next,closeButton);
        overlay.SetActive(false);
    }
    private static RectTransform Rect(string n,Transform parent,Vector2 pos,Vector2 size)
    {
        var g=new GameObject(n,typeof(RectTransform));var r=(RectTransform)g.transform;r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=pos;r.sizeDelta=size;return r;
    }
    private TMP_Text Label(Transform parent,string value,Vector2 pos,Vector2 size,float fontSize)
    {
        var r=Rect("Label",parent,pos,size);var t=r.gameObject.AddComponent<TextMeshProUGUI>();
        if(font!=null)t.font=font;t.text=value;t.fontSize=fontSize;t.enableAutoSizing=true;t.fontSizeMin=fontSize*.65f;t.fontSizeMax=fontSize;
        t.alignment=TextAlignmentOptions.Center;t.color=WorkstationPalette.Cream;t.raycastTarget=false;return t;
    }
    private Button MakeButton(Transform parent,string value,Vector2 pos,Vector2 size,UnityEngine.Events.UnityAction callback)
    {
        var r=Rect("Button "+value,parent,pos,size);var graphic=r.gameObject.AddComponent<HubPanelGraphic>();graphic.Style=HubPanelGraphic.PanelStyle.Panel;
        var button=r.gameObject.AddComponent<Button>();button.targetGraphic=graphic;button.onClick.AddListener(callback);
        Label(r,value,Vector2.zero,size-Vector2.one*8,20);return button;
    }
    private static void SetNavigation(Button button,Button left,Button right,Button vertical)
    {
        button.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=left,selectOnRight=right,
            selectOnUp=vertical,selectOnDown=vertical};
    }

    private void Open(Button source)
    {
        if(!ready||IsOpen||player==null||!player.CanUpgrade||(hub!=null&&hub.IsLaunching))return;
        opener=source;
        previousHubInteraction=hubGroup.interactable;
        hubGroup.interactable=false;
        var selected=economy?.Progression?.SelectedPilot;for(int i=0;i<pilots.Length;i++)if(pilots[i]!=null&&pilots[i].Id==selected)index=i;
        overlay.transform.SetAsLastSibling();overlay.SetActive(true);Layout();RefreshWindow();
        EventSystem.current?.SetSelectedGameObject(closeButton.gameObject);
    }
    public void Close()
    {
        if(!IsOpen)return;
        overlay.SetActive(false);
        hubGroup.interactable=previousHubInteraction;
        if(opener!=null&&opener.isActiveAndEnabled&&opener.IsInteractable())
            EventSystem.current?.SetSelectedGameObject(opener.gameObject);
        else
            EventSystem.current?.SetSelectedGameObject(null);
    }
    private void OnDisable(){if(IsOpen)Close();}
    private void Change(int delta){index=(index+delta+pilots.Length)%pilots.Length;RefreshWindow();}
    private void Confirm()
    {
        if(player==null||!player.CanUpgrade||economy?.Progression==null||pilots[index]==null)return;
        var p=economy.Progression;var selected=pilots[index];
        if(p.IsPilotHired(selected.Id)?p.SelectPilot(selected.Id):p.HirePilot(selected.Id,selected.HirePrice))
        {RefreshSelected();hubView.Refresh();Close();}
    }
    public void RefreshSelected()
    {
        if(!ready||economy?.Progression==null)return;
        string id=economy.Progression.SelectedPilot;
        foreach(var p in pilots)if(p!=null&&p.Id==id){hubPortrait.sprite=p.Portrait;items?.SetPilot(p);return;}
    }
    private void RefreshWindow()
    {
        if(!IsOpen||economy?.Progression==null||pilots[index]==null)return;
        var p=economy.Progression;var entry=pilots[index];bool hired=p.IsPilotHired(entry.Id);
        portrait.sprite=entry.FullPortrait;nameLabel.text=entry.DisplayName;description.text=entry.PassiveDescription;
        count.text=(index+1)+" / "+pilots.Length;wallet.text="МОНЕТЫ: "+p.Balance;
        bool chosen=p.SelectedPilot==entry.Id;
        long missing=entry.HirePrice-p.Balance;
        actionLabel.text=chosen?"ВЫБРАНА":hired?"ВЫБРАТЬ":"НАНЯТЬ ЗА "+entry.HirePrice;
        funds.text=!hired&&missing>0?DrillLanguage.Choose("НЕ ХВАТАЕТ МОНЕТ: ","COINS NEEDED: ")+missing:"";
        action.interactable=!chosen&&(hired||missing<=0);
        action.GetComponent<HubPanelGraphic>().Style=action.interactable?HubPanelGraphic.PanelStyle.Primary:HubPanelGraphic.PanelStyle.Inset;
        actionLabel.color=action.interactable?WorkstationPalette.Ink:WorkstationPalette.Cream;
        SetNavigation(closeButton,previous,next,action.interactable?action:previous);
        SetNavigation(previous,closeButton,next,action.interactable?action:closeButton);
        SetNavigation(next,previous,closeButton,action.interactable?action:closeButton);
    }
    private void Layout()
    {
        if(!IsOpen)return;var host=(RectTransform)transform;
        var safe=MenuViewport.Inset(MenuViewport.SafeRect(host),8);
        bool wide=safe.width>safe.height*1.15f;
        MenuViewport.Fit(design,safe,wide?new Vector2(760,448):new Vector2(440,690));
        Place(heading.rectTransform,wide?-256:-115,wide?192:313);
        Place(wallet.rectTransform,wide?210:88,wide?192:313);
        Place((RectTransform)closeButton.transform,wide?346:190,wide?192:313);
        portraitFrame.sizeDelta=wide?new Vector2(260,326):new Vector2(330,400);
        Place(portraitFrame,wide?-194:0,wide?-13:80);
        Place((RectTransform)previous.transform,wide?-346:-185,wide?-14:80);
        Place((RectTransform)next.transform,wide?-42:185,wide?-14:80);
        Place(count.rectTransform,wide?-194:0,wide?-194:-134);
        Place(nameLabel.rectTransform,wide?175:0,wide?104:-166);
        Place(description.rectTransform,wide?175:0,wide?26:-224);
        Place(funds.rectTransform,wide?175:0,wide?-78:-273);
        Place((RectTransform)action.transform,wide?175:0,wide?-122:-312);
    }
    private static void Place(RectTransform rect,float x,float y)=>rect.anchoredPosition=new Vector2(x,y);
    private void LateUpdate()
    {
        if(!ready)return;
        if(IsOpen)
        {
            if(player==null||!player.CanUpgrade||(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame))Close();
            else Layout();
        }
        // The art breathes from its lower edge while the contact button stays in place.
        if(hubPortrait!=null && player!=null && player.CanUpgrade &&
           (hub==null || !hub.IsLaunching) && !hubView.DockWindowOpen && Time.deltaTime>0)
        {
            idlePhase=Mathf.Repeat(idlePhase+Time.deltaTime*1.4f,2*Mathf.PI);
            float breath=(1-Mathf.Cos(idlePhase))*.5f;
            hubPortrait.rectTransform.localScale=new Vector3(
                portraitScale.x*(1+.004f*breath),portraitScale.y*(1+.016f*breath),portraitScale.z);
        }
    }
}
