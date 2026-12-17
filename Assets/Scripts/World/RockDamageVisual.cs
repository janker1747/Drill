using UnityEngine;

/// <summary>Shows shared crack sprites; the spawner owns health and pool lifetime.</summary>
[DisallowMultipleComponent]
public sealed class RockDamageVisual : MonoBehaviour, IRockPoolLifecycle
{
    [SerializeField] private SpriteRenderer crackRenderer;
    [SerializeField] private Sprite[] crackStages;

    public void SetHealth(int health, int maximum)
    {
        if (crackRenderer == null) return;
        bool damaged = health > 0 && health < maximum && crackStages != null && crackStages.Length > 0;
        crackRenderer.enabled = damaged;
        if (!damaged) return;
        float fraction = (float)(maximum - health) / Mathf.Max(1, maximum - 1);
        int stage = Mathf.Clamp(Mathf.CeilToInt(fraction * crackStages.Length) - 1, 0, crackStages.Length - 1);
        crackRenderer.sprite = crackStages[stage];
    }

    public void OnRockSpawned(Vector2Int cell, int typeId) => SetHealth(1, 1);
    public void OnRockDespawned() => SetHealth(1, 1);
}

public readonly struct RockHitResult
{
    public RockHitResult(bool hadRock, bool destroyed, int remainingHealth, int maxHealth, int excessDamage = 0)
    {
        HadRock = hadRock;
        Destroyed = destroyed;
        RemainingHealth = remainingHealth;
        MaxHealth = maxHealth;
        ExcessDamage = excessDamage;
    }

    public bool HadRock { get; }
    public bool Destroyed { get; }
    public int RemainingHealth { get; }
    public int MaxHealth { get; }
    public int ExcessDamage { get; }
    public bool CanEnter => !HadRock || Destroyed;
}
