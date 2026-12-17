using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ScanRockOption : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text itemName,status,effectDescription;
    [SerializeField] private HubPanelGraphic frame;
    public RockTypeDefinition Type{get;private set;}
    public Button Button=>button;
    public string Description=>effectDescription!=null?effectDescription.text:"";
    public void ConfigureDescription(TMP_Text label)
    {
        effectDescription=label;
        MenuViewport.Pin(icon.rectTransform,new Vector2(0,1),new Vector2(.5f,.5f),new Vector2(38,-39),new Vector2(48,48));
        TextRect(itemName,8,24);itemName.fontSizeMin=10;itemName.fontSizeMax=12;itemName.fontSize=12;
        TextRect(status,32,12);status.fontSizeMin=status.fontSizeMax=status.fontSize=8;
        TextRect(effectDescription,48,72);effectDescription.fontSizeMin=9;effectDescription.fontSizeMax=11;effectDescription.fontSize=11;
    }
    private static void TextRect(TMP_Text text,float top,float height)
    {
        var r=text.rectTransform;r.anchorMin=new Vector2(0,1);r.anchorMax=Vector2.one;r.pivot=new Vector2(0,1);
        r.anchoredPosition=new Vector2(74,-top);r.sizeDelta=new Vector2(-84,height);
        text.alignment=TextAlignmentOptions.TopLeft;text.enableAutoSizing=true;text.raycastTarget=false;
        text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Truncate;
    }
    public void Bind(RockTypeDefinition type,Action<int> choose)
    {
        // The card surface receives the pointer; its labels and icon do not.
        frame.raycastTarget=true;button.targetGraphic=frame;
        Type=type;itemName.text=type.DisplayName;
        if(effectDescription!=null)effectDescription.text=string.IsNullOrWhiteSpace(type.EffectDescription)?"У породы нет дополнительного эффекта.":type.EffectDescription;
        icon.sprite=type.RockSprites!=null&&type.RockSprites.Length>0?type.RockSprites[0]:null;
        icon.material=null;button.onClick.AddListener(()=>choose(type.TypeId));
    }
    public void Refresh(RockProgression profile,int slot)
    {
        int assigned=profile.FindScanSlot(Type.TypeId);
        frame.Style=assigned==slot?HubPanelGraphic.PanelStyle.Selected:HubPanelGraphic.PanelStyle.Inset;
        status.color=assigned==slot?WorkstationPalette.Amber:WorkstationPalette.Olive;
        status.text=assigned==slot?"ВЫБРАНО":assigned>=0?"ЯЧЕЙКА "+(assigned+1):"";
    }
}
