using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MetaUpgradeRow : MonoBehaviour
{
    [SerializeField] private PlayerUpgradeStat stat;
    [SerializeField] private Button purchase;
    [SerializeField] private TMP_Text title,description,value,price;
    [SerializeField] private Image icon;
    private MetaProgressionMenu menu;
    public PlayerUpgradeStat Stat=>stat;
    public Button PurchaseButton=>purchase;
    public string ValueLabel=>value.text;
    public string PriceLabel=>price.text;
    public void Bind(MetaProgressionMenu owner){menu=owner;purchase.onClick.AddListener(Buy);}
    private void Buy()=>menu.Purchase(stat);
    private static string Number(float amount)=>amount.ToString("0.###",CultureInfo.GetCultureInfo("ru-RU"));
    public void Refresh(PlayerSystem player,RockProgression profile,bool available)
    {
        var entry=player.UpgradeCatalog.Find(stat);if(entry==null)return;
        title.text=entry.title;description.text=entry.description;icon.sprite=entry.icon;
        string suffix=stat==PlayerUpgradeStat.Recovery?" с":stat==PlayerUpgradeStat.Speed?" кл/с":"";
        bool can=player.CanBuyUpgrade(entry);long cost=profile.DepthTokenUpgradePrice(stat);
        value.text=Number(player.UpgradeValue(stat))+suffix+(can?" → "+Number(player.NextUpgradeValue(entry))+suffix:"  МАКС.");
        price.text=!can?DrillLanguage.Choose("МАКС.","MAX"):DrillLanguage.Choose("ЖЕТОНЫ ","TOKENS ")+cost;
        purchase.interactable=available&&can&&profile.DepthTokenBalance>=cost;
    }
}
