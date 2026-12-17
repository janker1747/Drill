using UnityEngine;

[CreateAssetMenu(menuName = "Drill/Artifact", fileName = "Artifact")]
public sealed class ArtifactDefinition : ScriptableObject
{
    public enum EffectKind { FirstHitDamage, MovesOnBreak, PreventDeath, CriticalSideDamage, ExperienceOnBreak, ExtraDashCell, BonusCoin, FasterRecovery }
    [SerializeField, Tooltip("Permanent save ID. Do not change an existing ID after release.")] private string artifactId;
    [SerializeField] private string displayName;
    [SerializeField, TextArea(2,5)] private string description;
    [SerializeField] private Sprite icon;
    [SerializeField] private GameObject visualPrefab;
    [SerializeField, Min(0)] private int unlockPrice;
    [SerializeField] private bool purchasable = true;
    [Header("Legacy data (stable enum values; retained for existing assets)")]
    [SerializeField] private EffectKind effect;
    [SerializeField, Min(0)] private float magnitude = 1;
    [SerializeField, Min(0)] private int triggerEvery;
    public enum RarityKind { Common, Medium, Rare }
    [Header("Run item")]
    [SerializeField, Range(0,41)] private int itemNumber;
    [SerializeField] private bool stackable;
    [SerializeField] private RarityKind rarity;
    [SerializeField,Range(.05f,1f)] private float selectionWeight=1;
    [SerializeField] private bool unlockedByDefault;
    [SerializeField] private ItemBuildTags buildTags;
    [SerializeField] private ItemCategory category;
    [SerializeField] private ItemRequirement requirements;
    [SerializeField] private ItemRankSettings[] ranks;
    [SerializeField,HideInInspector] private int runItemsSetupVersion;
    public int ItemNumber => itemNumber;
    public bool UnlockedByDefault => unlockedByDefault;
    public ItemBuildTags BuildTags => buildTags;
    public ItemCategory Category=>category;
    public bool IsStatAttachment => category == ItemCategory.Stats && PassiveModuleCatalog.Contains(itemNumber);
    public ItemRequirement Requirements => requirements;
    public bool Stackable=>stackable;
    public RarityKind Rarity=>rarity;
    public float SelectionWeight=>selectionWeight>0?Mathf.Clamp(selectionWeight,.05f,1):1;
    public int MaxRank => ranks == null||ranks.Length==0 ? 0 : stackable?int.MaxValue:Mathf.Min(3,ranks.Length);
    public ItemRankSettings Rank(int level) => ranks != null && ranks.Length > 0 ? ranks[Mathf.Clamp(level-1,0,ranks.Length-1)] : default;
    public string Describe(int level) => itemNumber > 0 ? RunItemDescriptions.Describe(itemNumber,Rank(level)) : description;
    public string Id => artifactId;
    public string DisplayName => DrillLanguage.IsEnglish && itemNumber>0 ? EnglishNames.Item(itemNumber) : (string.IsNullOrWhiteSpace(displayName) ? name : displayName);
    public string Description => itemNumber>0?Describe(1):description;
    public Sprite Icon => icon;
    public GameObject VisualPrefab => visualPrefab;
    public int UnlockPrice => Mathf.Max(0,unlockPrice);
    public bool Purchasable => purchasable && !string.IsNullOrWhiteSpace(artifactId);
    public EffectKind Effect => effect;
    public float Magnitude => magnitude;
    public int TriggerEvery => triggerEvery;
}
