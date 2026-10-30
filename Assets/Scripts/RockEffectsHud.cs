using System.Text;
using TMPro;
using UnityEngine;

public sealed class RockEffectsHud:MonoBehaviour
{
    [SerializeField] private PlayerRockEffects effects;
    [SerializeField] private TMP_Text label;
    [SerializeField] private UnityEngine.UI.Image shieldGlow;
    private readonly StringBuilder text=new(240);
    private int combo=-1,speed=-1,shield=-1;
    private bool hadPayout;
    private bool dirty;
    private void OnEnable(){if(effects!=null)effects.Changed+=MarkDirty;Refresh();}
    private void OnDisable(){if(effects!=null)effects.Changed-=MarkDirty;}
    private void MarkDirty()=>dirty=true;
    private void LateUpdate()
    {
        if(effects==null)return;
        int c=Mathf.CeilToInt(effects.MoneyComboSeconds),s=Mathf.CeilToInt(effects.SpeedSeconds),h=Mathf.CeilToInt(effects.ShieldSeconds);
        if(dirty||combo!=c||speed!=s||shield!=h||hadPayout!=(effects.ComboPayoutSeconds>0))Refresh();
    }
    private void Refresh()
    {
        if(effects==null||label==null)return;dirty=false;combo=Mathf.CeilToInt(effects.MoneyComboSeconds);speed=Mathf.CeilToInt(effects.SpeedSeconds);shield=Mathf.CeilToInt(effects.ShieldSeconds);hadPayout=effects.ComboPayoutSeconds>0;text.Clear();
        if(effects.MoneyComboCount>0)text.Append("ЗАРЯД ×").Append(effects.MoneyComboCount).Append("  ").Append(combo).Append(" с  +").Append(effects.PendingComboCoins).Append(" монет\n");
        if(hadPayout)text.Append("КОМБО: +").Append(effects.LastComboCoins).Append(" МОНЕТ\n");
        if(effects.HasShield)text.Append("ЩИТ ×").Append(effects.ShieldCharges).Append("  ").Append(shield).Append(" с  ");if(effects.HasMeteor)text.Append("УДАР 10  ");
        if(speed>0)text.Append("СКОРОСТЬ ").Append(speed).Append(" с  ");
        if(effects.LuckCharges>0)text.Append("ОПЫТ +1: ").Append(effects.LuckCharges).Append("  ");
        if(effects.GoldCharges>0)text.Append("МОНЕТЫ +1: ").Append(effects.GoldCharges).Append("  ");
        if(effects.FreeSteps>0)text.Append("БЕСПЛАТНЫЕ ХОДЫ: ").Append(effects.FreeSteps);
        label.SetText(text);if(shieldGlow!=null)shieldGlow.enabled=effects.HasShield;
    }
}
