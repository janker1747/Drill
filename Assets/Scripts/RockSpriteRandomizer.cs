using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class RockSpriteRandomizer : MonoBehaviour, IRockPoolLifecycle
{
    [SerializeField] private SpriteRenderer targetRenderer;
    [SerializeField] private List<Sprite> sprites = new List<Sprite>();

    public int CurrentSpriteIndex { get; private set; }
    public int SpriteCount => sprites?.Count ?? 0;

    private void Awake()
    {
        if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
    }

    public void OnRockSpawned(Vector2Int cell, int typeId)
    {
        SelectRandomSprite();
    }

    public void OnRockDespawned()
    {
    }

    public void SelectRandomSprite()
    {
        if (targetRenderer == null || sprites == null || sprites.Count == 0) return;

        int startIndex = Random.Range(0, sprites.Count);
        for (int offset = 0; offset < sprites.Count; offset++)
        {
            Sprite sprite = sprites[(startIndex + offset) % sprites.Count];
            if (sprite == null) continue;

            CurrentSpriteIndex = (startIndex + offset) % sprites.Count;
            targetRenderer.sprite = sprite;
            return;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
    }
#endif
}
