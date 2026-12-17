using UnityEngine;

/// <summary>Reset hooks for pooled rock appearance, damage visuals and effects.</summary>
public interface IRockPoolLifecycle
{
    // Called after activation; Awake has already initialized the component.
    void OnRockSpawned(Vector2Int cell, int typeId);
    void OnRockDespawned();
}
