using UnityEngine;

/// <summary>One reusable rock type. Add definitions to RockGridSpawner in the Inspector.</summary>
[CreateAssetMenu(menuName = "Drill/Rock Type", fileName = "Rock Type")]
public sealed class RockTypeDefinition : ScriptableObject
{
    public enum BlockKind { Rock, DashPanel }
    public enum PanelDirection { Down, Left, Right }
    [SerializeField, Min(1), Tooltip("Permanent, unique ID. Keep this ID when renaming the rock.")]
    private int typeId = 1;
    [SerializeField] private GameObject prefab;
    [SerializeField, Min(0f)] private float spawnWeight = 1f;
    [SerializeField, Min(1)] private int minimumDepth = 1;
    [SerializeField, Min(0), Tooltip("Maximum depth in cells. 0 means no upper limit.")]
    private int maximumDepth;
    [Header("Block Behaviour")]
    [SerializeField] private BlockKind kind;
    [SerializeField, Range(1, 5)] private int maxHealth = 1;
    [SerializeField, Min(0), Tooltip("0 uses health. Otherwise every damaging hit removes exactly one of these hits, regardless of damage.")]
    private int hitsToBreak;
    [SerializeField] private PanelDirection dashDirection;
    [Header("Destruction")]
    [SerializeField, Tooltip("Shared fragment sprites from the same sheet, used only when the rock is destroyed.")]
    private Sprite[] destructionFragments;

    [Header("Economy and Shop")]
    [SerializeField] private string displayName;
    [SerializeField, Range(0, 5)] private int coinValue;
    [SerializeField, Min(0)] private int unlockPrice;
    [SerializeField] private bool unlockedByDefault = true;
    [SerializeField] private bool enabledByDefault = true;
    [SerializeField] private bool purchasable = true;
    [SerializeField, Tooltip("Always available and included; does not occupy an optional research slot.")]
    private bool requiredInPool;
    [SerializeField, Tooltip("Stable variant order. Never reorder existing entries after shipping.")]
    private Sprite[] rockSprites;
    [SerializeField, Tooltip("All available pieces for the death-screen crusher. Remove unused pieces here.")]
    private Sprite[] crusherFragments;
    [Header("Geological research")]
    [SerializeField, TextArea(1,3)] private string researchSignature;
    [SerializeField] private string scanLabel;
    [Header("Run effect")]
    [SerializeField] private RockEffectKind effect;
    [SerializeField, TextArea(2,4)] private string effectDescription;
    [SerializeField, Min(0)] private int baseExperience;
    [SerializeField] private bool useDefinitionExperience;
    [SerializeField,HideInInspector] private int effectsSetupVersion;
    public RockEffectKind Effect=>effect;
    public string EffectDescription=>DrillLanguage.IsEnglish ? EnglishNames.RockDescription(typeId, effectDescription) : effectDescription;
    public int BaseExperience=>Mathf.Max(0,baseExperience);
    public bool UseDefinitionExperience=>useDefinitionExperience;

    public string DisplayName => DrillLanguage.IsEnglish ? EnglishNames.Rock(typeId, displayName) : (string.IsNullOrWhiteSpace(displayName) ? name : displayName);
    public int CoinValue => Mathf.Clamp(coinValue, 0, 5);
    public int UnlockPrice => Mathf.Max(0, unlockPrice);
    public bool UnlockedByDefault => unlockedByDefault;
    public bool EnabledByDefault => enabledByDefault;
    public bool Purchasable => purchasable;
    public bool RequiredInPool => requiredInPool;
    public Sprite[] RockSprites => rockSprites;
    public Sprite[] CrusherFragments => crusherFragments;
    public string ResearchSignature => DrillLanguage.IsEnglish || string.IsNullOrWhiteSpace(researchSignature) ? DisplayName : researchSignature;
    public string ScanLabel => DrillLanguage.IsEnglish || string.IsNullOrWhiteSpace(scanLabel) ? DisplayName : scanLabel;
    public bool CanSpawn => prefab != null && spawnWeight > 0f;
    public int VariantCount => Mathf.Max(1, rockSprites != null ? rockSprites.Length : 0);
    public int TypeId => typeId;
    public GameObject Prefab => prefab;
    public float SpawnWeight => spawnWeight;
    public int MinimumDepth => minimumDepth;
    public int MaximumDepth => maximumDepth;
    public BlockKind Kind => kind;
    public int HitsToBreak => Mathf.Max(0, hitsToBreak);
    public int MaxHealth => HitsToBreak > 0 ? HitsToBreak : Mathf.Clamp(maxHealth, 1, 5);
    public Vector2Int DashDirection => dashDirection == PanelDirection.Left ? Vector2Int.left
        : dashDirection == PanelDirection.Right ? Vector2Int.right : Vector2Int.down;
    public Sprite[] DestructionFragments => destructionFragments;
}
