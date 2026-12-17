using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ShopItemCard : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private CrusherPixelPanel frame, slot;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text itemName, status;
    [SerializeField] private Material hologram;
    private Action<ShopItemCard> selected;
    public RockTypeDefinition Rock { get; private set; }
    public ArtifactDefinition Artifact { get; private set; }
    public bool IsRock => Rock!=null;
    public Button Button => button;
    public string Status => status.text;
    public void Bind(RockTypeDefinition rock, ArtifactDefinition artifact, Action<ShopItemCard> callback)
    {
        Rock=rock;Artifact=artifact;selected=callback;
        itemName.text=IsRock?rock.DisplayName:artifact.DisplayName;
        // Names live inside the card, including two-line artifact names.
        itemName.enableAutoSizing=true;
        itemName.fontSizeMax=9;itemName.fontSizeMin=5.5f;
        itemName.textWrappingMode=TextWrappingModes.Normal;
        itemName.overflowMode=TextOverflowModes.Ellipsis;
        itemName.margin=new Vector4(3,1,3,1);
        icon.sprite=IsRock?(rock.RockSprites!=null&&rock.RockSprites.Length>0?rock.RockSprites[0]:null):artifact.Icon;
        slot.Style=IsRock?CrusherPixelPanel.PanelStyle.ScanSlot:CrusherPixelPanel.PanelStyle.Slot;
        button.onClick.AddListener(Select);
    }
    private void Select()=>selected?.Invoke(this);
    public void Refresh(bool isSelected,bool owned,bool included)
    {
        itemName.text=IsRock?Rock.DisplayName:Artifact.DisplayName;
        frame.Style=isSelected?CrusherPixelPanel.PanelStyle.SelectedCard:CrusherPixelPanel.PanelStyle.Card;
        icon.material=!IsRock&&isSelected&&!PassiveModuleCatalog.Contains(Artifact.ItemNumber)?hologram:null;
        status.text=owned?(IsRock?(Rock.RequiredInPool?"БАЗОВАЯ":"ИЗУЧЕНО"):"ОТКРЫТ"):
            IsRock?(!Rock.Purchasable?"СКОРО":"АНАЛИЗ: "+Rock.UnlockPrice):Artifact.UnlockPrice+" МОНЕТ";
    }
}
