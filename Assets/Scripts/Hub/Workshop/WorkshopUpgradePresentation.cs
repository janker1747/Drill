using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Upgrade selectors and one purchase action, backed by the persistent upgrade model.
public sealed class WorkshopUpgradePresentation : MonoBehaviour
{
    [Serializable] public sealed class Selector
    {
        public PlayerUpgradeStat stat;
        public Button button;
        public CrusherPixelPanel frame;
        public WorkshopStatIcon icon;
        public TMP_Text label,level,price;
    }
    [SerializeField] private PlayerSystem player;
    [SerializeField] private RockEconomy economy;
    [SerializeField] private Selector[] selectors;
    [SerializeField] private TMP_Text upgradeTitle,upgradeLevel,description,currentValue,nextValue,purchaseLabel,priceLabel;
    [SerializeField] private TMP_Text benefit,purchaseHint;
    [SerializeField] private Button purchase;
    [SerializeField] private GameObject priceGroup;
    [SerializeField] private Image moduleIndicator;
    [SerializeField] private WorkshopMechanicAnimation mechanic;
    [SerializeField] private PlayerUpgradeStat selected=PlayerUpgradeStat.Damage;
    private MetaProgressionMenu menu;
    private bool initialized;
    private float flash;
    private static readonly Color Ink=new Color32(29,26,32,255),Pale=new Color32(238,228,206,255),Gold=new Color32(255,199,99,255);
    private static readonly CultureInfo Culture=CultureInfo.GetCultureInfo("ru-RU");
    public PlayerUpgradeStat Selected=>selected;
    public Selector[] Selectors=>selectors;
    public Button PurchaseButton=>purchase;
    internal int SelectionRevision { get; private set; }
    public string CurrentText=>currentValue.text;
    public string NextText=>nextValue.text;
    public string PriceText=>priceLabel.text;
    public string BenefitText=>benefit!=null?benefit.text:"";
    public void Initialize(MetaProgressionMenu owner)
    {
        menu=owner;if(initialized)return;initialized=true;
        AddSlotSelectors();
        foreach(var selector in selectors)
        {
            var stat=selector.stat;selector.button.onClick.AddListener(()=>Select(stat));
            if(selector.price!=null)DepthTokenIcon.Apply(selector.price.transform.parent.Find("Coin"));
        }
        if(priceGroup!=null)DepthTokenIcon.Apply(priceGroup.transform.Find("Coin"));
        purchase.onClick.AddListener(UsePurchaseButton);
    }
    private void UsePurchaseButton()
    {
        if(menu.CanBeginNextDescent)menu.BeginNextDescent();
        else menu.Purchase(selected);
    }

    internal void RecommendDamage() => selected=PlayerUpgradeStat.Damage;
    private void AddSlotSelectors()
    {
        if(selectors.Length!=5)return;
        var template=selectors[0];
        Array.Resize(ref selectors,7);
        for(int i=5;i<7;i++)
        {
            var button=Instantiate(template.button,template.button.transform.parent);
            button.name=i==5?"Bonus slots":"Attachment slots";
            var selector=new Selector
            {
                stat=i==5?PlayerUpgradeStat.BonusSlots:PlayerUpgradeStat.AttachmentSlots,
                button=button,
                frame=button.GetComponent<CrusherPixelPanel>(),
                icon=button.GetComponentInChildren<WorkshopStatIcon>()
            };
            foreach(var text in button.GetComponentsInChildren<TMP_Text>())
            {
                if(text.name==template.label.name)selector.label=text;
                if(text.name==template.level.name)selector.level=text;
                if(template.price!=null&&text.name==template.price.name)selector.price=text;
            }
            selector.label.text=DrillLanguage.IsEnglish?(i==5?"BONUSES":"MOUNTS"):(i==5?"БОНУСЫ":"ОБВЕСЫ");
            selector.icon.Configure(selector.stat);
            selectors[i]=selector;
        }
        GetComponentInParent<MetaUpgradeWindowLayout>()?.Invalidate();
    }
    public void Select(PlayerUpgradeStat stat)
    {
        if(menu==null||!menu.IsOpen||menu.IsTransitioning||player==null||!player.CanUpgrade)return;
        selected=stat;SelectionRevision++;Refresh(true);mechanic?.Question();
    }
    private static string Number(float value)=>value.ToString("0.###",DrillLanguage.IsEnglish?CultureInfo.InvariantCulture:Culture);
    private static string Unit(PlayerUpgradeStat stat)=>stat==PlayerUpgradeStat.Recovery?DrillLanguage.Choose(" с"," s"):stat==PlayerUpgradeStat.Speed?DrillLanguage.Choose(" кл/с"," cells/s"):"";
    internal static string DescribeInstallation(PlayerUpgradeStat stat,float before,float after) =>
        $"{StatLabel(stat)}  {Number(before)} > {Number(after)}{Unit(stat)}";
    private static string StatLabel(PlayerUpgradeStat stat)=>stat switch
    {
        PlayerUpgradeStat.Moves=>DrillLanguage.Choose("ХОДЫ","MOVES"),
        PlayerUpgradeStat.Recovery=>DrillLanguage.Choose("ВОССТАНОВЛЕНИЕ","RECOVERY"),
        PlayerUpgradeStat.Damage=>DrillLanguage.Choose("УРОН","DAMAGE"),
        PlayerUpgradeStat.Health=>DrillLanguage.Choose("ЗДОРОВЬЕ","HEALTH"),
        PlayerUpgradeStat.Speed=>DrillLanguage.Choose("СКОРОСТЬ","SPEED"),
        PlayerUpgradeStat.BonusSlots=>DrillLanguage.Choose("БОНУСЫ","BONUSES"),
        _=>DrillLanguage.Choose("ОБВЕСЫ","MOUNTS")
    };
    private bool AtLimit(PlayerUpgradeCatalog.Entry entry,int level)=>entry.IsAtLevelLimit(level)||
        (Application.isPlaying&&player.CanUpgrade&&!player.CanBuyUpgrade(entry));
    private string Benefit(PlayerUpgradeCatalog.Entry entry)
    {
        float difference=player.NextUpgradeValue(entry)-player.UpgradeValue(entry.stat);
        string amount=Number(Mathf.Abs(difference));
        return entry.stat switch
        {
            PlayerUpgradeStat.Moves=>DrillLanguage.Choose("+"+amount+" к запасу ходов","+"+amount+" maximum moves"),
            PlayerUpgradeStat.Recovery=>DrillLanguage.Choose("−"+amount+" с на восстановление хода","−"+amount+" s move recovery"),
            PlayerUpgradeStat.Damage=>DrillLanguage.Choose("+"+amount+" урона за удар","+"+amount+" damage per hit"),
            PlayerUpgradeStat.Health=>DrillLanguage.Choose("+"+amount+" к здоровью на старте","+"+amount+" starting health"),
            PlayerUpgradeStat.Speed=>DrillLanguage.Choose("+"+amount+" кл/с к скорости","+"+amount+" cells/s move speed"),
            PlayerUpgradeStat.BonusSlots=>DrillLanguage.Choose("+"+amount+" слот для бонуса","+"+amount+" bonus slot"),
            _=>DrillLanguage.Choose("+"+amount+" крепление обвеса","+"+amount+" attachment slot")
        };
    }
    public void Refresh(bool available)
    {
        if(player==null||player.UpgradeCatalog==null||selectors==null)return;
        var profile=economy!=null?economy.Progression:null;
        foreach(var selector in selectors)
        {
            bool active=selector.stat==selected;
            bool pixel=selector.frame.WorkshopTheme;
            selector.frame.Style=active?(pixel?CrusherPixelPanel.PanelStyle.SelectedCard:CrusherPixelPanel.PanelStyle.Button):CrusherPixelPanel.PanelStyle.Card;
            selector.label.color=active?(pixel?Gold:Ink):Pale;selector.level.color=pixel?(active?Gold:new Color32(177,180,137,255)):(active?Ink:Gold);
            int selectorLevel=profile!=null?profile.UpgradeLevel(selector.stat):0;
            selector.label.text=StatLabel(selector.stat);
            selector.level.text=DrillLanguage.Choose("Ур. ","Lv. ")+selectorLevel;
            if(selector.price!=null)
            {
                var option=player.UpgradeCatalog.Find(selector.stat);
                bool limit=option==null||AtLimit(option,selectorLevel);
                long cost=profile?.DepthTokenUpgradePrice(selector.stat)??0;
                selector.price.text=limit?DrillLanguage.Choose("МАКС.","MAX"):cost.ToString(Culture);
                selector.price.color=limit?new Color32(150,148,134,255):profile!=null&&profile.DepthTokenBalance<cost?new Color32(239,145,112,255):Pale;
                var coin=selector.price.transform.parent.Find("Coin");if(coin!=null)coin.gameObject.SetActive(!limit);
            }
            selector.icon.Selected=active&&!pixel;selector.button.interactable=available;
        }
        var entry=player.UpgradeCatalog.Find(selected);if(entry==null){purchase.interactable=false;return;}
        int level=profile!=null?profile.UpgradeLevel(selected):0;
        bool capped=AtLimit(entry,level);
        upgradeTitle.text=entry.title.ToUpperInvariant();
        upgradeLevel.text=capped?DrillLanguage.Choose("МАКСИМАЛЬНЫЙ УРОВЕНЬ","MAXIMUM LEVEL"):DrillLanguage.Choose("УРОВЕНЬ ","LEVEL ")+level+" → "+(level+1);
        description.text=entry.description;
        currentValue.text=Number(player.UpgradeValue(selected))+Unit(selected);
        nextValue.text=capped?currentValue.text:Number(player.NextUpgradeValue(entry))+Unit(selected);
        long price=profile?.DepthTokenUpgradePrice(selected)??0;
        bool enough=profile!=null&&profile.DepthTokenBalance>=price;
        bool nextDescent=menu!=null&&menu.CanBeginNextDescent;
        priceLabel.text=price.ToString(Culture);priceGroup.SetActive(!capped&&!nextDescent);
        purchaseLabel.text=nextDescent?DrillLanguage.Choose("СЛЕДУЮЩИЙ СПУСК","NEXT DESCENT"):
            capped?DrillLanguage.Choose("МАКСИМУМ","MAXIMUM"):
            enough||!Application.isPlaying?DrillLanguage.Choose("УЛУЧШИТЬ","UPGRADE"):
            DrillLanguage.Choose("НУЖЕН ЖЕТОН","TOKEN REQUIRED");
        if(benefit!=null)benefit.text=capped?DrillLanguage.Choose("Улучшено до предела","Fully upgraded"):Benefit(entry);
        if(purchaseHint!=null)
        {
            if(nextDescent||flash>0)purchaseHint.text=DrillLanguage.Choose("Улучшение установлено","Upgrade installed");
            else if(!capped&&!enough&&profile!=null)
                purchaseHint.text=DrillLanguage.Choose("Жетонов не хватает · ","Tokens needed · ")+(price-profile.DepthTokenBalance).ToString(Culture);
            else purchaseHint.text=DrillLanguage.Choose("Сохраняется между забегами","Persists between runs");
        }
        var labelRect=purchaseLabel.rectTransform;
        labelRect.anchorMin=new Vector2(0,0);labelRect.anchorMax=new Vector2(capped||nextDescent?1:.68f,1);
        labelRect.offsetMin=new Vector2(7,3);labelRect.offsetMax=new Vector2(-3,-3);
        purchase.interactable=available&&(nextDescent||!capped&&enough);
        if(purchase.targetGraphic!=null)purchase.targetGraphic.SetVerticesDirty();
        if(moduleIndicator!=null&&flash<=0)moduleIndicator.color=ModuleColor(selected);
    }
    private static Color ModuleColor(PlayerUpgradeStat stat)=>stat switch
    {
        PlayerUpgradeStat.Damage=>new Color32(224,126,38,255),PlayerUpgradeStat.Health=>new Color32(226,104,80,255),
        PlayerUpgradeStat.Recovery=>new Color32(177,180,137,255),_=>new Color32(255,199,99,255)
    };
    public void Installed(PlayerUpgradeStat stat){if(stat==selected)flash=1.2f;mechanic?.Installed();}
    public void DisableInteraction()
    {
        flash=0;if(selectors!=null)foreach(var selector in selectors)selector.button.interactable=false;
        if(purchase!=null)purchase.interactable=false;
    }
    private void Update()
    {
        if(flash<=0)return;
        flash=Mathf.Max(0,flash-Time.unscaledDeltaTime);
        if(moduleIndicator!=null)moduleIndicator.color=Color.Lerp(ModuleColor(selected),Color.white,Mathf.Sin(Mathf.Clamp01(flash/.45f)*Mathf.PI)*.8f);
        if(flash<=0&&purchaseHint!=null)Refresh(menu!=null&&menu.IsOpen&&!menu.IsTransitioning);
    }
}
