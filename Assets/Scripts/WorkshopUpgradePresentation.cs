using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Fixed five selectors and one purchase action, backed by the existing upgrade model.
public sealed class WorkshopUpgradePresentation : MonoBehaviour
{
    [Serializable] public sealed class Selector
    {
        public PlayerUpgradeStat stat;
        public Button button;
        public CrusherPixelPanel frame;
        public WorkshopStatIcon icon;
        public TMP_Text label,level;
    }
    [SerializeField] private PlayerSystem player;
    [SerializeField] private RockEconomy economy;
    [SerializeField] private Selector[] selectors;
    [SerializeField] private TMP_Text upgradeTitle,upgradeLevel,description,currentValue,nextValue,purchaseLabel,priceLabel;
    [SerializeField] private Button purchase;
    [SerializeField] private GameObject priceGroup;
    [SerializeField] private Image moduleIndicator;
    [SerializeField] private PlayerUpgradeStat selected=PlayerUpgradeStat.Damage;
    private MetaProgressionMenu menu;
    private bool initialized;
    private float flash;
    private static readonly Color Ink=new Color32(3,11,22,255),Pale=new Color32(215,239,247,255),Gold=new Color32(255,193,54,255);
    private static readonly CultureInfo Culture=CultureInfo.GetCultureInfo("ru-RU");
    public PlayerUpgradeStat Selected=>selected;
    public Selector[] Selectors=>selectors;
    public Button PurchaseButton=>purchase;
    public string CurrentText=>currentValue.text;
    public string NextText=>nextValue.text;
    public string PriceText=>priceLabel.text;
    public void Initialize(MetaProgressionMenu owner)
    {
        menu=owner;if(initialized)return;initialized=true;
        foreach(var selector in selectors)
        {
            var stat=selector.stat;selector.button.onClick.AddListener(()=>Select(stat));
        }
        purchase.onClick.AddListener(()=>menu.Purchase(selected));
    }
    public void Select(PlayerUpgradeStat stat)
    {
        if(menu==null||!menu.IsOpen||menu.IsTransitioning||player==null||!player.CanUpgrade)return;
        selected=stat;Refresh(true);
    }
    private static string Number(float value)=>value.ToString("0.###",Culture);
    private static string Unit(PlayerUpgradeStat stat)=>stat==PlayerUpgradeStat.Recovery?" с":stat==PlayerUpgradeStat.Speed?" кл/с":"";
    public void Refresh(bool available)
    {
        if(player==null||player.UpgradeCatalog==null||selectors==null)return;
        var profile=economy!=null?economy.Progression:null;
        foreach(var selector in selectors)
        {
            bool active=selector.stat==selected;
            selector.frame.Style=active?CrusherPixelPanel.PanelStyle.Button:CrusherPixelPanel.PanelStyle.Card;
            selector.label.color=active?Ink:Pale;selector.level.color=active?Ink:Gold;
            selector.level.text="Ур. "+(profile!=null?profile.UpgradeLevel(selector.stat):0);
            selector.icon.Selected=active;selector.button.interactable=available;
        }
        var entry=player.UpgradeCatalog.Find(selected);if(entry==null){purchase.interactable=false;return;}
        int level=profile!=null?profile.UpgradeLevel(selected):0;
        bool capped=level>=entry.maxLevels||(Application.isPlaying&&!player.CanBuyUpgrade(entry));
        upgradeTitle.text=entry.title.ToUpperInvariant();
        upgradeLevel.text=capped?"МАКСИМАЛЬНЫЙ УРОВЕНЬ":"УРОВЕНЬ "+level+" → "+(level+1);
        description.text=entry.description;
        currentValue.text=Number(player.UpgradeValue(selected))+Unit(selected);
        nextValue.text=capped?currentValue.text:Number(player.NextUpgradeValue(entry))+Unit(selected);
        long price=entry.Price(level);bool enough=profile!=null&&profile.Balance>=price;
        priceLabel.text=price.ToString(Culture);priceGroup.SetActive(!capped);
        purchaseLabel.text=capped?"МАКСИМУМ":enough||!Application.isPlaying?"УЛУЧШИТЬ":"НЕ ХВАТАЕТ МОНЕТ";
        var labelRect=purchaseLabel.rectTransform;
        labelRect.anchorMin=new Vector2(0,0);labelRect.anchorMax=new Vector2(capped?1:.68f,1);
        labelRect.offsetMin=new Vector2(7,3);labelRect.offsetMax=new Vector2(-3,-3);
        purchase.interactable=available&&!capped&&enough;
        if(moduleIndicator!=null&&flash<=0)moduleIndicator.color=ModuleColor(selected);
    }
    private static Color ModuleColor(PlayerUpgradeStat stat)=>stat switch
    {
        PlayerUpgradeStat.Damage=>new Color32(62,221,244,255),PlayerUpgradeStat.Health=>new Color32(255,92,72,255),
        PlayerUpgradeStat.Recovery=>new Color32(121,237,163,255),_=>new Color32(255,190,44,255)
    };
    public void Installed(PlayerUpgradeStat stat){if(stat==selected)flash=.45f;}
    public void DisableInteraction()
    {
        flash=0;if(selectors!=null)foreach(var selector in selectors)selector.button.interactable=false;
        if(purchase!=null)purchase.interactable=false;
    }
    private void Update()
    {
        if(flash<=0||moduleIndicator==null)return;
        flash=Mathf.Max(0,flash-Time.unscaledDeltaTime);
        moduleIndicator.color=Color.Lerp(ModuleColor(selected),Color.white,Mathf.Sin(flash/.45f*Mathf.PI)*.8f);
    }
}
