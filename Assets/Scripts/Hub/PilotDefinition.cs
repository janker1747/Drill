using UnityEngine;

[CreateAssetMenu(menuName = "Drill/Pilot", fileName = "Pilot")]
public sealed class PilotDefinition : ScriptableObject
{
    public enum PanelKind { Dash, Charge, Explosion }
    [SerializeField] private string pilotId = "engineer";
    [SerializeField] private string displayName = "Пилот";
    [SerializeField] private Sprite portrait;
    [SerializeField] private Sprite fullPortrait;
    [SerializeField, TextArea] private string passiveDescription;
    [SerializeField] private bool hasDashPanels;
    [SerializeField] private PanelKind panelKind;
    [SerializeField, Min(0)] private int hirePrice;
    public PanelKind Panel => panelKind;
    public int HirePrice => hirePrice;
    public bool HasDashPanels=>hasDashPanels;
    public string Id => pilotId;
    public string DisplayName => DrillLanguage.IsEnglish ? (panelKind==PanelKind.Dash?"Engineer":panelKind==PanelKind.Charge?"Electrician":"Demolitionist") : displayName;
    public Sprite Portrait => portrait;
    public Sprite FullPortrait => fullPortrait != null ? fullPortrait : portrait;
    public string PassiveDescription => DrillLanguage.IsEnglish ? (panelKind==PanelKind.Dash?"Dash panels push the drill 3 cells forward.":panelKind==PanelKind.Charge?"Charge panels build up energy. At 3 charges, dash 5 cells through any rock.":"Explosion panels blast nearby rocks.") : passiveDescription;
}
