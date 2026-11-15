using System.Text;
using TMPro;
using UnityEngine;

public sealed class RockEffectsHud:MonoBehaviour
{
    [SerializeField] private PlayerRockEffects effects;
    [SerializeField] private TMP_Text label;
    [SerializeField] private UnityEngine.UI.Image shieldGlow;
    [SerializeField] private bool showStatusText = true;
    private readonly StringBuilder text=new(240);
    private int combo=-1,speed=-1,shield=-1;
    private bool hadPayout;
    private bool dirty;
    private RectTransform host;
    private Vector2 previousSize;
    private Rect previousSafe;
    private void OnEnable(){if(effects!=null)effects.Changed+=MarkDirty;Refresh();}
    private void OnDisable(){if(effects!=null)effects.Changed-=MarkDirty;}
    private void MarkDirty()=>dirty=true;
    private void LateUpdate()
    {
        if(effects==null)return;
        if(host==null&&label!=null)host=label.transform.parent as RectTransform;
        if(host!=null){Rect safe=MenuViewport.SafeRect(host);if(previousSize!=host.rect.size||previousSafe!=safe)Layout(safe);}
        int c=Mathf.CeilToInt(effects.MoneyComboSeconds),s=Mathf.CeilToInt(effects.SpeedSeconds),h=Mathf.CeilToInt(effects.ShieldSeconds);
        if(dirty||combo!=c||speed!=s||shield!=h||hadPayout!=(effects.ComboPayoutSeconds>0))Refresh();
    }
    private void Refresh()
    {
        if(effects==null||label==null)return;dirty=false;combo=Mathf.CeilToInt(effects.MoneyComboSeconds);speed=Mathf.CeilToInt(effects.SpeedSeconds);shield=Mathf.CeilToInt(effects.ShieldSeconds);hadPayout=effects.ComboPayoutSeconds>0;text.Clear();
        if(!showStatusText)
        {
            if(hadPayout)text.Append(DrillLanguage.IsEnglish?"COMBO: +":"КОМБО: +").Append(effects.LastComboCoins).Append(DrillLanguage.IsEnglish?" COINS":" МОНЕТ");
            label.SetText(text);if(shieldGlow!=null)shieldGlow.enabled=effects.HasShield;return;
        }
        if(effects.MoneyComboCount>0)text.Append("ЗАРЯД ×").Append(effects.MoneyComboCount).Append("  ").Append(combo).Append(" с  +").Append(effects.PendingComboCoins).Append(" монет\n");
        if(hadPayout)text.Append("КОМБО: +").Append(effects.LastComboCoins).Append(" МОНЕТ\n");
        if(effects.HasShield)text.Append("ЩИТ ×").Append(effects.ShieldCharges).Append("  ").Append(shield).Append(" с\n");if(effects.HasMeteor)text.Append("УДАР 10\n");
        if(speed>0)text.Append("СКОРОСТЬ ").Append(speed).Append(" с\n");
        if(effects.LuckCharges>0)text.Append("ОПЫТ +1: ").Append(effects.LuckCharges).Append('\n');
        if(effects.GoldCharges>0)text.Append("МОНЕТЫ +1: ").Append(effects.GoldCharges).Append('\n');
        if(effects.FreeSteps>0)text.Append("БЕСПЛАТНЫЕ ХОДЫ: ").Append(effects.FreeSteps);
        label.SetText(text);if(shieldGlow!=null)shieldGlow.enabled=effects.HasShield;
    }
    private void Layout(Rect safe)
    {
        previousSize=host.rect.size;previousSafe=safe;
        GameplayHudLayout.GetEffectSlots(safe,out Rect slot,out _);
        MenuViewport.Pin(label.rectTransform,new Vector2(.5f,.5f),new Vector2(0,1),new Vector2(slot.xMin,slot.yMax),slot.size);
        float font=Mathf.Clamp(safe.width*.021f,14f,24f);
        label.enableAutoSizing=true;label.fontSizeMax=font;label.fontSizeMin=Mathf.Min(font,10f);
        label.alignment=TextAlignmentOptions.TopLeft;label.overflowMode=TextOverflowModes.Ellipsis;
    }
}
