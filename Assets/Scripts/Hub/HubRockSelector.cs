using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// One reusable modal. Research stays in the shop; loadout changes stay in the hub.
public sealed class HubRockSelector : MonoBehaviour
{
    [SerializeField] private RockEconomy economy;
    [SerializeField] private PlayerSystem player;
    [SerializeField] private HubController hub;
    [SerializeField] private HubView hubView;
    [SerializeField] private RockShopView shop;
    [SerializeField] private MetaProgressionMenu workshop;
    [SerializeField] private RectTransform design,header,titleRect,walletRect,closeRect,hintRect,viewport,content,lockedBody,unlockRect,clearRect,shopRect;
    [SerializeField] private GameObject ownedBody;
    [SerializeField] private TMP_Text title,wallet,hint,lockDescription,unlockLabel,emptyMessage;
    [SerializeField] private Button close,unlock,clear,openShop;
    [SerializeField] private ScanRockOption cardTemplate;
    [SerializeField] private GridLayoutGroup grid;
    [SerializeField] private HubScanSlotState lockGraphic;
    private readonly List<ScanRockOption> options=new();
    private int slot,visibleCount;
    private Vector2 previousSize;
    private Rect previousSafe;
    private FirstRunTutorialView tutorial;
    public bool IsOpen=>gameObject.activeSelf;
    public int SelectedSlot=>slot;
    public IReadOnlyList<ScanRockOption> Options=>options;
    internal RectTransform TutorialCloseTarget=>(RectTransform)close.transform;
    private bool CanEdit=>economy?.Progression!=null&&player!=null&&player.CanUpgrade&&(hub==null||!hub.IsLaunching);
    private void Awake()
    {
        WorkstationPalette.ApplyHubPanels(design);
        WorkstationPalette.ApplyText(design);
        wallet.color=WorkstationPalette.Amber;
        design.GetComponent<HubPanelGraphic>().Style=HubPanelGraphic.PanelStyle.Frame;
        if(TryGetComponent<Image>(out var shade))shade.color=WorkstationPalette.Scrim;
        if(viewport.TryGetComponent<Image>(out var listSurface))listSurface.color=WorkstationPalette.Well;
        if(unlock.targetGraphic is HubPanelGraphic unlockFace)unlockFace.Style=HubPanelGraphic.PanelStyle.Selected;
        tutorial=FindFirstObjectByType<FirstRunTutorialView>(FindObjectsInactive.Include);
        close.onClick.AddListener(Close);unlock.onClick.AddListener(Unlock);clear.onClick.AddListener(Clear);
        openShop.onClick.AddListener(()=>{Close();if(shop!=null){shop.Open();shop.SelectTab(true);}});
    }
    private void SyncOwnedOptions(RockProgression profile)
    {
        for(int i=0;i<economy.Catalog.Count;i++)
        {
            var type=economy.Catalog.Get(i);
            if(type==null||type.RequiredInPool||!type.CanSpawn||type.Kind!=RockTypeDefinition.BlockKind.Rock||!profile.IsOwned(type))continue;
            bool exists=false;foreach(var current in options)if(current.Type.TypeId==type.TypeId){exists=true;break;}
            if(exists)continue;
            var option=Instantiate(cardTemplate,content,false);option.name="Scan choice "+type.TypeId;
            option.Bind(type,Choose);options.Add(option);
        }
    }
    private void OnEnable()
    {
        Canvas.willRenderCanvases+=LayoutNow;
        economy.Progression.Changed+=Refresh;player.RunPhaseChanged+=OnPhase;
        previousSize=Vector2.zero;Refresh();
    }
    private void OnDisable()
    {
        Canvas.willRenderCanvases-=LayoutNow;
        if(economy?.Progression!=null)economy.Progression.Changed-=Refresh;
        if(player!=null)player.RunPhaseChanged-=OnPhase;
    }
    private void OnPhase(RunPhase phase){if(phase!=RunPhase.WaitingForStart)Close();}
    private void Update()
    {
        if(!CanEdit||(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame&&FirstRunTutorial.AllowsShortcut(TutorialCloseTarget)))Close();
    }
    private void LateUpdate()=>LayoutNow();
    public void Open(int index)
    {
        if(!CanEdit||index<0||index>=RockProgression.MaxOptionalRocks)return;
        slot=index;if(shop!=null)shop.Close();if(workshop!=null)workshop.CloseMenu();
        transform.SetAsLastSibling();gameObject.SetActive(true);Refresh();
    }
    public void Close()=>gameObject.SetActive(false);
    private void Unlock()
    {
        if(CanEdit&&economy.Progression.TryUnlockScanSlot(slot)){if(hubView!=null)hubView.Refresh();Refresh();}
    }
    private void Choose(int id)
    {
        if(CanEdit&&economy.Progression.TryAssignScanSlot(slot,id)){if(hubView!=null)hubView.Refresh();Close();}
    }
    private void Clear()=>Choose(0);
    public void Refresh()
    {
        if(!IsOpen||economy?.Progression==null)return;
        var p=economy.Progression;bool locked=slot>=p.UnlockedScanSlots;
        if(lockGraphic!=null)lockGraphic.Show(locked,true,p.ScanSlotPrice(slot));
        title.text="ЯЧЕЙКА "+(slot+1);wallet.text="МОНЕТЫ: "+p.Balance;
        lockedBody.gameObject.SetActive(locked);ownedBody.SetActive(!locked);unlockRect.gameObject.SetActive(locked);
        clearRect.gameObject.SetActive(!locked);shopRect.gameObject.SetActive(!locked);
        if(locked)
        {
            int price=p.ScanSlotPrice(slot);bool next=slot==p.UnlockedScanSlots;
            hint.text="ДОПОЛНИТЕЛЬНАЯ ПОРОДА ДЛЯ ЗАБЕГА";
            lockDescription.text=next?DrillLanguage.Choose("Откройте ячейку навсегда,\nчтобы добавить ещё одну породу.\n\n","Permanently unlock this slot\nto add another rock.\n\n")+price+DrillLanguage.Choose(" МОНЕТ"," COINS"):DrillLanguage.Choose("Сначала откройте ячейку ","First unlock slot ")+(p.UnlockedScanSlots+1)+DrillLanguage.Choose(".\nЯчейки открываются по порядку.\n\n",".\nSlots unlock in order.\n\n")+price+DrillLanguage.Choose(" МОНЕТ"," COINS");
            unlockLabel.text=!next?"ОТКРОЙТЕ ПРЕДЫДУЩУЮ":p.Balance<price?"НЕ ХВАТАЕТ МОНЕТ":"ОТКРЫТЬ ЗА "+price;
            unlock.interactable=CanEdit&&next&&p.Balance>=price;
        }
        else
        {
            hint.text="ИЗУЧЕННЫЕ ПОРОДЫ — НАЖМИТЕ ДЛЯ ВЫБОРА";visibleCount=0;
            SyncOwnedOptions(p);
            foreach(var option in options)
            {
                bool owned=p.IsOwned(option.Type);option.gameObject.SetActive(owned);
                if(owned){visibleCount++;option.Refresh(p,slot);}
            }
            emptyMessage.gameObject.SetActive(visibleCount==0);
            emptyMessage.text="Пока нет изученных пород.\nОткройте их в георазведке.";
            clear.interactable=CanEdit&&p.GetScanSlot(slot)!=0;
        }
        previousSize=Vector2.zero;LayoutNow();
    }
    public void LayoutNow()
    {
        if(design==null||grid==null)return;
        var host=(RectTransform)transform;Rect safe=MenuViewport.SafeRect(host);
        if(tutorial!=null&&tutorial.FooterVisible)safe=FirstRunTutorialView.ReserveFooter(safe);
        if(host.rect.size==previousSize&&safe==previousSafe)return;
        previousSize=host.rect.size;previousSafe=safe;
        bool wide=safe.width>safe.height*1.15f;float width=wide?600:360,height=wide?360:440;
        MenuViewport.Fit(design,MenuViewport.Inset(safe,12),new Vector2(width,height));
        float top=height*.5f;
        Place(header,0,top-29,width-12,44);Place(titleRect,-width*.5f+86,top-29,152,30);
        Place(walletRect,width*.5f-91,top-29,112,24);Place(closeRect,width*.5f-24,top-29,24,28);
        Place(hintRect,0,top-63,width-30,20);
        Place(viewport,0,-7,width-28,height-153);Place(lockedBody,0,0,width-36,height-146);
        Place(unlockRect,0,-top+35,width-36,36);
        Place(clearRect,-width*.25f+6,-top+35,width*.5f-26,36);
        Place(shopRect,width*.25f-6,-top+35,width*.5f-26,36);
        int columns=wide?2:1;grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=columns;
        grid.cellSize=new Vector2((width-28-(columns-1)*6)/columns,128);grid.spacing=new Vector2(6,6);
        int rows=Mathf.CeilToInt(visibleCount/(float)columns);content.sizeDelta=new Vector2(0,rows==0?0:rows*134-6);
    }
    private static void Place(RectTransform r,float x,float y,float w,float h)=>MenuViewport.Pin(r,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(x,y),new Vector2(w,h));
}
