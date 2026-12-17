using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class RockShopView : MonoBehaviour
{
    [SerializeField] private RockEconomy economy;
    [SerializeField] private PlayerSystem player;
    [SerializeField] private GameObject panel;
    [SerializeField] private Button openButton, closeButton, rocksButton, artifactsButton, purchaseButton;
    [SerializeField] private Toggle included;
    [SerializeField] private TMP_Text balance, shopBalance, title, hint, message, selectedName, description, source, purchaseLabel;
    [SerializeField] private CrusherPixelPanel rocksTabGraphic, artifactsTabGraphic;
    [SerializeField] private ShopItemCard cardTemplate;
    [SerializeField] private RectTransform content;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private ShopWindowLayout layout;
    [SerializeField] private SurveyorAnimation surveyor;
    private readonly List<ShopItemCard> cards=new();
    private ShopItemCard selectedRock,selectedArtifact;
    private bool rocksTab=true;
    private string notification="";
    private TMP_Text rocksLabel,artifactsLabel;
    private MetaProgressionMenu workshop;
    [SerializeField] private HubRockSelector scanSelection;
    public bool IsOpen => panel!=null&&panel.activeSelf;
    public bool IsResearchTab => rocksTab;
    public IReadOnlyList<ShopItemCard> Cards => cards;
    public ShopItemCard Selected => rocksTab?selectedRock:selectedArtifact;
    internal RectTransform TutorialOpenTarget=>(RectTransform)openButton.transform;
    internal RectTransform TutorialCloseTarget=>(RectTransform)closeButton.transform;
    internal RectTransform TutorialPurchaseTarget=>(RectTransform)purchaseButton.transform;
    internal RectTransform TutorialTabTarget(bool research)=>(RectTransform)(research?rocksButton:artifactsButton).transform;
    internal ShopItemCard TutorialOffer(bool research)
    {
        foreach(var card in cards)
            if(research?card.Rock?.TypeId==RockProgression.TutorialRockId:
                card.Artifact?.Id==RockProgression.TutorialArtifactId)return card;
        return null;
    }
    private bool CanEdit => economy?.Progression!=null && player!=null && player.CanUpgrade;

    private void Awake()
    {
        if(economy==null)economy=FindFirstObjectByType<RockEconomy>();
        if(player==null)player=FindFirstObjectByType<PlayerSystem>();
        workshop=FindFirstObjectByType<MetaProgressionMenu>();
        rocksLabel=rocksButton.GetComponentInChildren<TMP_Text>();artifactsLabel=artifactsButton.GetComponentInChildren<TMP_Text>();
        if(included!=null)included.gameObject.SetActive(false);
        openButton.onClick.AddListener(Open);closeButton.onClick.AddListener(Close);
        rocksButton.onClick.AddListener(()=>SelectTab(true));artifactsButton.onClick.AddListener(()=>SelectTab(false));
        purchaseButton.onClick.AddListener(PurchaseSelected);
        // Instantiate once from a scene-owned template, never on each open/tab switch.
        if(economy?.Catalog!=null)
            for(int i=0;i<economy.Catalog.Count;i++)
            {
                var rock=economy.Catalog.Get(i);
                if(rock==null||rock.Kind!=RockTypeDefinition.BlockKind.Rock||!rock.CanSpawn||rock.RequiredInPool||rock.UnlockedByDefault)continue;
                var card=Instantiate(cardTemplate,content,false);card.name="Research "+rock.TypeId;card.Bind(rock,null,SelectCard);cards.Add(card);
                if(selectedRock==null)selectedRock=card;
            }
        if(economy?.Artifacts!=null)
            for(int i=0;i<economy.Artifacts.Count;i++)
            {
                var artifact=economy.Artifacts.Get(i);if(artifact==null)continue;
                var card=Instantiate(cardTemplate,content,false);card.name="Artifact "+artifact.Id;card.Bind(null,artifact,SelectCard);cards.Add(card);
                if(selectedArtifact==null)selectedArtifact=card;
            }
        if(economy?.Progression!=null)economy.Progression.Changed+=Refresh;
        if(player!=null)player.RunPhaseChanged+=OnPhase;
        SelectTab(true);Close();
    }
    private void OnDestroy()
    {
        if(economy?.Progression!=null)economy.Progression.Changed-=Refresh;
        if(player!=null)player.RunPhaseChanged-=OnPhase;
    }
    private void Update(){if(IsOpen&&Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame&&FirstRunTutorial.AllowsShortcut(TutorialCloseTarget))Close();}
    private void OnPhase(RunPhase phase)
    {
        if(phase!=RunPhase.WaitingForStart)Close();
        if(phase==RunPhase.Finished){gameObject.SetActive(false);return;}
        Refresh();
    }
    public void Open()
    {
        if(!CanEdit||panel==null)return;
        var loader=FindFirstObjectByType<DeferredWorkstationArt>();
        if(loader!=null){loader.RequestShop(OpenLoaded);return;}
        OpenLoaded();
    }
    private void OpenLoaded()
    {
        if(!CanEdit||panel==null)return;
        if(scanSelection!=null)scanSelection.Close();
        if(workshop!=null)workshop.CloseMenu();
        panel.SetActive(true);transform.SetAsLastSibling();panel.transform.SetAsLastSibling();
        layout.Refresh();Refresh();
    }
    public void Close(){if(panel!=null)panel.SetActive(false);}
    public void SelectTab(bool research)
    {
        rocksTab=research;notification="";int visible=0;
        foreach(var card in cards){bool show=card.IsRock==research;card.gameObject.SetActive(show);if(show)visible++;}
        layout.SetItemCount(visible);scroll.StopMovement();scroll.horizontalNormalizedPosition=0;
        Refresh();
        if(Selected!=null)layout.Focus((RectTransform)Selected.transform);
    }
    public void SelectCard(ShopItemCard card)
    {
        if(card==null||!cards.Contains(card)||card.IsRock!=rocksTab)return;
        if(card!=Selected)surveyor?.Inspect();
        if(rocksTab)selectedRock=card;else selectedArtifact=card;
        notification="";Refresh();layout.Focus((RectTransform)card.transform);
    }
    public void SelectAdjacent(int direction)
    {
        if(!IsOpen||direction==0)return;
        var adjacent=FindAdjacent(direction);
        if(adjacent!=null)SelectCard(adjacent);
    }

    public bool CanSelectAdjacent(int direction)=>direction!=0&&FindAdjacent(direction)!=null;

    private ShopItemCard FindAdjacent(int direction)
    {
        int current=cards.IndexOf(Selected),step=direction>0?1:-1;
        for(int i=current+step;i>=0&&i<cards.Count;i+=step)
            if(cards[i].IsRock==rocksTab)return cards[i];
        return null;
    }
    public void PurchaseSelected()
    {
        if(!CanEdit||Selected==null)return;
        bool success=rocksTab?economy.Progression.TryResearch(Selected.Rock.TypeId):economy.Progression.TryUnlockArtifact(Selected.Artifact.Id);
        if(success)surveyor?.Confirm();
        notification=success?(rocksTab?"ПОРОДА ИЗУЧЕНА":"Артефакт открыт для будущих находок."):"Открытие недоступно или монет недостаточно.";
        Refresh();
    }
    private void Refresh()
    {
        if(economy?.Progression==null)return;
        scroll.GetComponent<ShopCarousel>()?.Refresh();
        var profile=economy.Progression;
        balance.text=profile.Balance.ToString();shopBalance.text="МОНЕТЫ: "+profile.Balance;
        openButton.gameObject.SetActive(player!=null&&player.CanUpgrade);
        title.text=rocksTab?"ГЕОРАЗВЕДКА":"МАГАЗИН";
        hint.text=rocksTab?"ОБРАЗЦЫ ПОРОД":"ОБРАЗЦЫ АРТЕФАКТОВ";
        var active=rocksTabGraphic.WorkshopTheme?CrusherPixelPanel.PanelStyle.SelectedCard:CrusherPixelPanel.PanelStyle.Button;
        var idle=rocksTabGraphic.WorkshopTheme?CrusherPixelPanel.PanelStyle.Card:CrusherPixelPanel.PanelStyle.Metal;
        rocksTabGraphic.Style=rocksTab?active:idle;
        artifactsTabGraphic.Style=rocksTab?idle:active;
        if(!rocksTabGraphic.WorkshopTheme)
        {
            rocksLabel.color=rocksTab?new Color32(24,20,37,255):new Color32(192,203,220,255);
            artifactsLabel.color=rocksTab?new Color32(192,203,220,255):new Color32(24,20,37,255);
        }
        foreach(var card in cards)
        {
            bool owned=card.IsRock?profile.IsOwned(card.Rock):profile.IsArtifactOwned(card.Artifact.Id);
            card.Refresh(card==Selected,owned,card.IsRock&&profile.IsEnabled(card.Rock));
        }
        if(Selected==null){selectedName.text="Каталог пуст";description.text="";source.text="";purchaseButton.interactable=false;included.gameObject.SetActive(false);return;}
        bool researched=rocksTab?profile.IsOwned(Selected.Rock):profile.IsArtifactOwned(Selected.Artifact.Id);
        int price=rocksTab?Selected.Rock.UnlockPrice:Selected.Artifact.UnlockPrice;
        bool purchasable=rocksTab?Selected.Rock.Purchasable:Selected.Artifact.Purchasable;
        selectedName.text=rocksTab?Selected.Rock.DisplayName:Selected.Artifact.DisplayName;
        description.text=rocksTab?(string.IsNullOrEmpty(Selected.Rock.EffectDescription)?"Признак: "+Selected.Rock.ResearchSignature+". Прочность: "+Selected.Rock.MaxHealth+". Ценность: "+Selected.Rock.CoinValue+" монет.":Selected.Rock.EffectDescription):Selected.Artifact.Description;
        source.text=rocksTab?(Selected.Rock.RequiredInPool?"БАЗОВАЯ ПОРОДА":researched?"ИЗУЧЕНО":"НЕ ИЗУЧЕНО"):
            researched?"ОТКРЫТ ДЛЯ ЗАБЕГОВ":"ОТКРОЙТЕ ДЛЯ ЗАБЕГОВ";
        purchaseButton.gameObject.SetActive(!(rocksTab&&researched));
        purchaseButton.interactable=CanEdit&&!researched&&purchasable&&profile.Balance>=price;
        purchaseLabel.text=researched?"ОТКРЫТ":!purchasable?"СКОРО":(rocksTab?"ИССЛЕДОВАТЬ ЗА ":"ОТКРЫТЬ ЗА ")+price;
        if(!researched&&purchasable&&price>profile.Balance)
            source.text=DrillLanguage.Choose("НЕ ХВАТАЕТ МОНЕТ: ","COINS NEEDED: ")+(price-profile.Balance);
        if(included!=null)included.gameObject.SetActive(false);
        if(message!=null){message.text=notification;message.gameObject.SetActive(!string.IsNullOrEmpty(notification));}
    }
}
