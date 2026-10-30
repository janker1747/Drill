using TMPro;
using UnityEngine;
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
    private TMP_Text nameLabel, description, actionLabel, wallet, count;
    private Button action;
    private int index;
    private Vector3 portraitScale;
    private bool ready;
    public bool IsOpen => overlay != null && overlay.activeSelf;

    public void Initialize(HubView view, Image image, PilotDefinition[] entries, PlayerSystem owner, RockEconomy coins, HubController controller)
    {
        hubView=view; pilots=entries; player=owner; economy=coins; hub=controller;
        items=owner!=null?owner.GetComponent<RunItemController>():null;
        var sample=view.GetComponentInChildren<TMP_Text>(true); font=sample!=null?sample.font:null;
        var button=image.GetComponent<Button>() ?? image.gameObject.AddComponent<Button>();
        button.transition=Selectable.Transition.None; button.targetGraphic=image; image.raycastTarget=true;
        button.onClick.AddListener(Open);
        var art=new GameObject("Animated pilot art",typeof(RectTransform),typeof(Image));
        var artRect=(RectTransform)art.transform;artRect.SetParent(image.transform,false);
        artRect.anchorMin=Vector2.zero;artRect.anchorMax=Vector2.one;artRect.offsetMin=artRect.offsetMax=Vector2.zero;
        hubPortrait=art.GetComponent<Image>();hubPortrait.sprite=image.sprite;hubPortrait.preserveAspect=image.preserveAspect;
        hubPortrait.color=image.color;hubPortrait.raycastTarget=false;image.color=Color.clear;portraitScale=artRect.localScale;
        Build(); ready=true; RefreshSelected();
    }

    private void Build()
    {
        overlay=new GameObject("Pilot selection",typeof(RectTransform),typeof(Image));
        var root=(RectTransform)overlay.transform; root.SetParent(transform,false); root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
        var shade=overlay.GetComponent<Image>();shade.color=new Color(0,0,0,.8f);shade.raycastTarget=true;
        design=Rect("Pilot console",root,Vector2.zero,new Vector2(440,690));
        var panel=design.gameObject.AddComponent<HubPanelGraphic>();panel.Style=HubPanelGraphic.PanelStyle.Panel;
        Label(design,"ПИЛОТЫ",new Vector2(-115,313),new Vector2(190,44),30);
        wallet=Label(design,"",new Vector2(88,313),new Vector2(180,38),17);
        MakeButton(design,"X",new Vector2(190,313),new Vector2(44,40),Close);
        var frame=Rect("Portrait frame",design,new Vector2(0,80),new Vector2(330,400));
        var bg=frame.gameObject.AddComponent<HubPanelGraphic>();bg.Style=HubPanelGraphic.PanelStyle.Inset;bg.raycastTarget=false;
        var imageRect=Rect("Full body",frame,Vector2.zero,new Vector2(314,390));
        portrait=imageRect.gameObject.AddComponent<Image>();portrait.preserveAspect=true;portrait.raycastTarget=false;
        MakeButton(design,"<",new Vector2(-185,80),new Vector2(46,55),()=>Change(-1));
        MakeButton(design,">",new Vector2(185,80),new Vector2(46,55),()=>Change(1));
        count=Label(design,"",new Vector2(0,-134),new Vector2(150,26),16);
        nameLabel=Label(design,"",new Vector2(0,-166),new Vector2(380,36),26);
        description=Label(design,"",new Vector2(0,-224),new Vector2(368,74),18);
        action=MakeButton(design,"",new Vector2(0,-298),new Vector2(300,46),Confirm);
        actionLabel=action.GetComponentInChildren<TMP_Text>();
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
        t.alignment=TextAlignmentOptions.Center;t.color=new Color(.83f,.94f,1);t.raycastTarget=false;return t;
    }
    private Button MakeButton(Transform parent,string value,Vector2 pos,Vector2 size,UnityEngine.Events.UnityAction callback)
    {
        var r=Rect("Button "+value,parent,pos,size);var graphic=r.gameObject.AddComponent<HubPanelGraphic>();graphic.Style=HubPanelGraphic.PanelStyle.Panel;
        var button=r.gameObject.AddComponent<Button>();button.targetGraphic=graphic;button.onClick.AddListener(callback);
        Label(r,value,Vector2.zero,size-Vector2.one*8,20);return button;
    }
    private void Open()
    {
        if(!ready||player==null||!player.CanUpgrade||(hub!=null&&hub.IsLaunching))return;
        var selected=economy?.Progression?.SelectedPilot;for(int i=0;i<pilots.Length;i++)if(pilots[i]!=null&&pilots[i].Id==selected)index=i;
        overlay.transform.SetAsLastSibling();overlay.SetActive(true);Layout();RefreshWindow();
    }
    public void Close(){if(overlay!=null)overlay.SetActive(false);}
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
        bool chosen=p.SelectedPilot==entry.Id;actionLabel.text=chosen?"ВЫБРАНА":hired?"ВЫБРАТЬ":p.Balance<entry.HirePrice?"НЕ ХВАТАЕТ МОНЕТ":"НАНЯТЬ ЗА "+entry.HirePrice;
        action.interactable=!chosen&&(hired||p.Balance>=entry.HirePrice);
    }
    private void Layout()
    {
        if(!IsOpen)return;var host=(RectTransform)transform;
        MenuViewport.Fit(design,MenuViewport.Inset(MenuViewport.SafeRect(host),8),new Vector2(440,690));
    }
    private void LateUpdate()
    {
        if(!ready)return;
        if(IsOpen){if(player==null||!player.CanUpgrade)Close();else Layout();}
        // Breathing uses only a tiny transform change, independent of the authored hub layout.
        if(hubPortrait!=null && hubPortrait.gameObject.activeInHierarchy && !IsOpen)
        {
            var r=hubPortrait.rectTransform;float t=Time.unscaledTime;
            r.localScale=new Vector3(portraitScale.x,portraitScale.y*(1+.003f*Mathf.Sin(t*1.3f)),portraitScale.z);
            r.localRotation=Quaternion.identity;
        }
    }
}
