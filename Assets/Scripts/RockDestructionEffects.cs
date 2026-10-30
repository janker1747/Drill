using UnityEngine;

/// <summary>Bounded, reusable bursts assembled from the original sheet's rock fragments.</summary>
[DisallowMultipleComponent]
public sealed class RockDestructionEffects : MonoBehaviour
{
    [SerializeField, Range(1, 32)] private int maxBursts = 16;
    [SerializeField, Range(3, 8)] private int fragmentsPerBurst = 6;
    [SerializeField, Min(0.05f)] private float duration = 0.32f;

    private sealed class Fragment
    {
        public Transform Transform;
        public SpriteRenderer Renderer;
        public Vector3 Velocity;
        public Vector3 Offset;
        public Vector2 SpriteCenter;
        public float Angle;
        public float Spin;
    }

    private sealed class Burst
    {
        public GameObject Root;
        public Fragment[] Fragments;
        public Vector3 Origin;
        public Vector3 Scale;
        public Color Color;
        public float Elapsed;
        public float Size;
        public bool Active;
    }

    private Burst[] bursts;
    private int nextBurst;
    public int ActiveBurstCount { get; private set; }
    public int CreatedBurstCount { get; private set; }
    public int BurstLimit => bursts != null ? bursts.Length : maxBursts;
    public float Duration => duration;

    public void Play(RockBreakStyle style, Vector3 position, Quaternion rotation,
        Vector3 scale, SpriteRenderer source, uint seed, int sortingOrderOffset = 0)
    {
        if (!isActiveAndEnabled || style == null || style.Count == 0 || source == null) return;
        bursts ??= new Burst[Mathf.Clamp(maxBursts, 1, 32)];
        int slot = nextBurst;
        nextBurst = (nextBurst + 1) % bursts.Length;
        Burst burst = bursts[slot] ??= CreateBurst(slot);
        if (!burst.Active) ActiveBurstCount++;
        burst.Active = true;
        burst.Elapsed = 0f;
        burst.Origin = position;
        burst.Scale = scale;
        burst.Color = source.color;
        burst.Size = Mathf.Max(0.001f, (Mathf.Abs(scale.x) + Mathf.Abs(scale.y)) * 0.5f);
        burst.Root.SetActive(true);
        float startAngle = Next(ref seed) * 360f;
        int startSprite = (int)(seed % (uint)style.Count);
        for (int i = 0; i < burst.Fragments.Length; i++)
        {
            Fragment fragment = burst.Fragments[i];
            int spriteIndex = (i + startSprite) % style.Count;
            fragment.Renderer.sprite = style.Sprites[spriteIndex];
            fragment.SpriteCenter = style.Centers[spriteIndex];
            fragment.Renderer.sharedMaterial = source.sharedMaterial;
            fragment.Renderer.sortingLayerID = source.sortingLayerID;
            fragment.Renderer.sortingOrder = source.sortingOrder + sortingOrderOffset;
            fragment.Renderer.flipX = source.flipX;
            fragment.Renderer.flipY = source.flipY;
            // Match flipped sprite geometry when recentering off-center sheet fragments.
            if (source.flipX) fragment.SpriteCenter.x = -fragment.SpriteCenter.x;
            if (source.flipY) fragment.SpriteCenter.y = -fragment.SpriteCenter.y;
            float angle = (startAngle + i * 360f / burst.Fragments.Length + Next(ref seed) * 18f) * Mathf.Deg2Rad;
            Vector3 direction = new(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            fragment.Offset = direction * burst.Size * 0.06f;
            fragment.Velocity = direction * burst.Size * (1.2f + Next(ref seed) * 0.8f);
            fragment.Angle = rotation.eulerAngles.z + Next(ref seed) * 90f;
            fragment.Spin = (Next(ref seed) - 0.5f) * 540f;
        }
        UpdateBurst(burst);
    }

    private Burst CreateBurst(int slot)
    {
        var root = new GameObject("Rock Break " + slot);
        root.transform.SetParent(transform, false);
        var fragments = new Fragment[Mathf.Clamp(fragmentsPerBurst, 3, 8)];
        for (int i = 0; i < fragments.Length; i++)
        {
            var piece = new GameObject("Fragment " + i, typeof(SpriteRenderer));
            piece.transform.SetParent(root.transform, false);
            fragments[i] = new Fragment { Transform = piece.transform, Renderer = piece.GetComponent<SpriteRenderer>() };
        }
        CreatedBurstCount++;
        return new Burst { Root = root, Fragments = fragments };
    }

    private static float Next(ref uint seed)
    {
        unchecked { seed = seed * 1664525u + 1013904223u; }
        return (seed & 0x00FFFFFFu) / 16777216f;
    }

    private void LateUpdate() => Advance(Time.deltaTime);

    private void Advance(float deltaTime)
    {
        if (bursts == null || deltaTime <= 0f) return;
        for (int i = 0; i < bursts.Length; i++)
        {
            Burst burst = bursts[i];
            if (burst == null || !burst.Active) continue;
            burst.Elapsed += deltaTime;
            if (burst.Elapsed >= duration)
            {
                burst.Active = false;
                burst.Root.SetActive(false);
                ActiveBurstCount--;
            }
            else UpdateBurst(burst);
        }
    }

    private void UpdateBurst(Burst burst)
    {
        float progress = Mathf.Clamp01(burst.Elapsed / Mathf.Max(0.05f, duration));
        float shrink = Mathf.Lerp(1f, 0.4f, progress);
        Color color = burst.Color;
        color.a *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, progress));
        Vector3 scale = burst.Scale * shrink;
        Vector3 parentScale = transform.lossyScale;
        Vector3 localScale = new(scale.x / SafeScale(parentScale.x), scale.y / SafeScale(parentScale.y),
            scale.z / SafeScale(parentScale.z));
        Vector3 fall = Vector3.down * (3f * burst.Size * burst.Elapsed * burst.Elapsed);
        foreach (Fragment fragment in burst.Fragments)
        {
            Quaternion rotation = Quaternion.Euler(0f, 0f, fragment.Angle + fragment.Spin * burst.Elapsed);
            Vector3 center = Vector3.Scale((Vector3)fragment.SpriteCenter, scale);
            fragment.Transform.SetPositionAndRotation(burst.Origin + fragment.Offset +
                fragment.Velocity * burst.Elapsed + fall - rotation * center, rotation);
            fragment.Transform.localScale = localScale;
            fragment.Renderer.color = color;
        }
    }

    private static float SafeScale(float value) => Mathf.Abs(value) > 0.0001f ? value : 1f;

    private void OnDisable()
    {
        if (bursts != null)
            foreach (Burst burst in bursts)
            {
                if (burst == null) continue;
                burst.Active = false;
                burst.Root.SetActive(false);
            }
        ActiveBurstCount = 0;
    }

    private void OnValidate()
    {
        maxBursts = Mathf.Clamp(maxBursts, 1, 32);
        fragmentsPerBurst = Mathf.Clamp(fragmentsPerBurst, 3, 8);
        duration = Mathf.Max(0.05f, duration);
    }
}

/// <summary>Sprite geometry is cached once per type, never allocated for each hit.</summary>
public sealed class RockBreakStyle
{
    public Sprite[] Sprites { get; }
    public Vector2[] Centers { get; }
    public int Count => Sprites.Length;

    public RockBreakStyle(Sprite[] source)
    {
        int count = 0;
        if (source != null) foreach (Sprite sprite in source) if (sprite != null) count++;
        Sprites = new Sprite[count];
        Centers = new Vector2[count];
        int index = 0;
        if (source == null) return;
        foreach (Sprite sprite in source)
        {
            if (sprite == null) continue;
            Sprites[index] = sprite;
            Vector2[] vertices = sprite.vertices;
            Vector2 minimum = vertices.Length > 0 ? vertices[0] : Vector2.zero;
            Vector2 maximum = minimum;
            foreach (Vector2 vertex in vertices)
            {
                minimum = Vector2.Min(minimum, vertex);
                maximum = Vector2.Max(maximum, vertex);
            }
            Centers[index++] = (minimum + maximum) * 0.5f;
        }
    }
}
