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
    public string DisplayName => displayName;
    public Sprite Portrait => portrait;
    public Sprite FullPortrait => fullPortrait != null ? fullPortrait : portrait;
    public string PassiveDescription => passiveDescription;
}
