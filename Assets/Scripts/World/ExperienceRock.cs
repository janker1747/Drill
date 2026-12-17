using UnityEngine;

/// <summary>Marks a rock prefab as a source of experience.</summary>
[DisallowMultipleComponent]
public sealed class ExperienceRock : MonoBehaviour
{
    [SerializeField, Min(1)] private int baseExperience = 1;

    public int BaseExperience => Mathf.Max(1, baseExperience);
}

public readonly struct RockDestroyedInfo
{
    public RockDestroyedInfo(Vector3 worldPosition, int typeId, Sprite sprite, int baseExperience, int variantIndex = 0,bool secondary=false,Vector2Int direction=default,int bonusCoins=0,bool rewardsResolved=false)
    {
        WorldPosition = worldPosition;
        TypeId = typeId;
        Sprite = sprite;
        BaseExperience = baseExperience;
        VariantIndex = variantIndex;
        Secondary=secondary;Direction=direction;
        BonusCoins=bonusCoins;
        RewardsResolved=rewardsResolved;
    }

    public Vector3 WorldPosition { get; }
    public int TypeId { get; }
    public int VariantIndex { get; }
    public Sprite Sprite { get; }
    public int BaseExperience { get; }
    public bool GrantsExperience => BaseExperience > 0;
    public bool Secondary {get;}
    public Vector2Int Direction {get;}
    public int BonusCoins {get;}
    public bool RewardsResolved {get;}
}
