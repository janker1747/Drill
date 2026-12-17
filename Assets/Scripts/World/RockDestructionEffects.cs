using UnityEngine;

/// <summary>Pooled drill impacts, explosions and fragments from each rock's original sprite sheet.</summary>
[DisallowMultipleComponent]
public sealed class RockDestructionEffects : MonoBehaviour
{
    [SerializeField, Range(1, 32)] private int maxBursts = 16;
    [SerializeField, Range(3, 8)] private int fragmentsPerBurst = 6;
    [SerializeField, Min(0.05f)] private float duration = 0.32f;
    [SerializeField] private Sprite[] contactFrames;
    [SerializeField] private SparkVariant[] additionalContactVariants;
    [SerializeField] private Sprite[] explosionFrames;

    [System.Serializable]
    private struct SparkVariant
    {
        public Sprite[] frames;
    }

    private FlipbookPool contacts, explosions, rocketImpacts, groundPulses, lavaSpills;
    private readonly System.Random sparkRandom = new System.Random();
    private Sprite[][] contactDeck;
    private int nextContact;
    private Sprite[] lastContact;
    private readonly RockChips chips = new();

    private void Awake()
    {
        var clips = new System.Collections.Generic.List<Sprite[]>();
        if (contactFrames != null && contactFrames.Length > 0) clips.Add(contactFrames);
        if (additionalContactVariants != null)
            foreach (var variant in additionalContactVariants)
                if (variant.frames != null && variant.frames.Length > 0) clips.Add(variant.frames);
        contactDeck = clips.ToArray();
        nextContact = contactDeck.Length;
        contacts = new FlipbookPool(transform, "Drill contact", clips.Count > 0 ? clips[0] : null, 5, 24f);
        explosions = new FlipbookPool(transform, "Rock explosion", explosionFrames, 3, 18f);
        chips.Initialize(transform);
    }

    internal void PlayContact(Vector3 cellCenter, Vector2Int direction, Vector2 cellSize)
    {
        if (!isActiveAndEnabled || direction == Vector2Int.zero || contactDeck.Length == 0) return;
        Vector2 towardRock = direction;
        Vector3 face = cellCenter - (Vector3)Vector2.Scale(towardRock, cellSize) * .43f;
        // The contact sheet is drawn for a downward strike. Quarter turns keep its pixels square.
        float angle = Vector2.SignedAngle(Vector2.down, towardRock);
        contacts.Play(face, angle, Vector2.one * Mathf.Min(cellSize.x, cellSize.y), Color.white, clip: DrawContact());
    }

    private Sprite[] DrawContact()
    {
        if (nextContact == contactDeck.Length)
        {
            for (int i = contactDeck.Length - 1; i > 0; i--)
            {
                int j = sparkRandom.Next(i + 1);
                (contactDeck[i], contactDeck[j]) = (contactDeck[j], contactDeck[i]);
            }
            if (contactDeck.Length > 1 && contactDeck[0] == lastContact)
            {
                int other = sparkRandom.Next(1, contactDeck.Length);
                (contactDeck[0], contactDeck[other]) = (contactDeck[other], contactDeck[0]);
            }
            nextContact = 0;
        }
        lastContact = contactDeck[nextContact++];
        return lastContact;
    }

    internal void PlayExplosion(Vector3 position, float cellWidth)
    {
        if (isActiveAndEnabled) explosions.Play(position, 0f, Vector2.one * cellWidth, Color.white);
    }

    internal void PlayGroundPulse(Vector3 position, Vector2 size)
    {
        if (!isActiveAndEnabled) return;
        if (groundPulses == null)
        {
            var frames = Resources.LoadAll<Sprite>("Effects/GroundPulse");
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            groundPulses = new FlipbookPool(transform, "Ground pulse", frames, 4, 22f, 0, 0f);
        }
        groundPulses.Play(position, 0f, size, Color.white);
    }

    internal void PlayRocketImpact(Vector3 center, Vector2 size, Color tint, Sprite[] frames)
    {
        if (!isActiveAndEnabled || frames == null || frames.Length == 0) return;
        rocketImpacts ??= new FlipbookPool(transform, "Rocket blast", frames, 8, 20f, 82);
        // Each rocket frame spans one local unit. Its corner pixels mark the hit boundary.
        rocketImpacts.Play(center, 0f, size, tint, keepActive: true);
    }

    internal void PlayLavaSpill(Vector3 source, float angle, Vector2 size)
    {
        if (!isActiveAndEnabled) return;
        if (lavaSpills == null)
        {
            var frames = Resources.LoadAll<Sprite>("Effects/LavaSpill");
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            lavaSpills = new FlipbookPool(transform, "Lava spill", frames, 4, 20f, 0, 0f);
        }
        lavaSpills.Play(source, angle, size, Color.white);
    }

    private sealed class FlipbookPool
    {
        private SpriteRenderer[] slots;
        private float[] ages;
        private Sprite[][] playingClips;
        private readonly Sprite[] frames;
        private readonly float framesPerSecond;
        private readonly Transform parent;
        private readonly string name;
        private readonly int sortingOrder;
        private readonly float depthOffset;
        private int next;
        private bool flip;

        public FlipbookPool(Transform parent, string name, Sprite[] frames, int count, float framesPerSecond, int sortingOrder = 18, float depthOffset = -.4f)
        {
            this.parent = parent;
            this.name = name;
            this.sortingOrder = sortingOrder;
            this.depthOffset = depthOffset;
            this.frames = frames;
            this.framesPerSecond = framesPerSecond;
            slots = new SpriteRenderer[frames != null && frames.Length > 0 ? count : 0];
            ages = new float[slots.Length];
            playingClips = new Sprite[slots.Length][];
            CreateSlots(0);
        }

        private void CreateSlots(int first)
        {
            for (int i = first; i < slots.Length; i++)
            {
                var child = new GameObject(name + " " + i, typeof(SpriteRenderer));
                child.transform.SetParent(parent, false);
                var renderer = child.GetComponent<SpriteRenderer>();
                renderer.sortingOrder = sortingOrder;
                renderer.enabled = false;
                slots[i] = renderer;
            }
        }

        public void Play(Vector3 position, float angle, Vector2 scale, Color tint, bool keepActive = false, Sprite[] clip = null)
        {
            if (slots.Length == 0) return;
            if (keepActive && slots[next].enabled)
            {
                // A mine chain can light several distinct areas on the same animation frame.
                int first = next;
                do { next = (next + 1) % slots.Length; }
                while (next != first && slots[next].enabled);
                if (slots[next].enabled)
                {
                    next = slots.Length;
                    System.Array.Resize(ref slots, next * 2);
                    System.Array.Resize(ref ages, slots.Length);
                    System.Array.Resize(ref playingClips, slots.Length);
                    CreateSlots(next);
                }
            }
            var renderer = slots[next];
            position.z += depthOffset;
            renderer.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 0, angle));
            renderer.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            renderer.color = tint;
            renderer.flipX = flip;
            playingClips[next] = clip ?? frames;
            renderer.sprite = playingClips[next][0];
            renderer.enabled = true;
            ages[next] = 0f;
            next = (next + 1) % slots.Length;
            flip = !flip;
        }

        public void Advance(float dt)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var renderer = slots[i];
                if (!renderer.enabled) continue;
                ages[i] += dt;
                int frame = Mathf.FloorToInt(ages[i] * framesPerSecond);
                var clip = playingClips[i];
                if (frame < clip.Length) renderer.sprite = clip[frame];
                else renderer.enabled = false;
            }
        }

        public void Clear()
        {
            foreach (var renderer in slots) renderer.enabled = false;
        }
    }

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
        public float Fall;
        public bool Active;
    }

    private Burst[] bursts;
    private int nextBurst;
    public int ActiveBurstCount { get; private set; }
    public int CreatedBurstCount { get; private set; }
    public int BurstLimit => bursts != null ? bursts.Length : maxBursts;
    public float Duration => duration;

    public void Play(RockBreakStyle style, Vector3 position, Quaternion rotation,
        Vector3 scale, SpriteRenderer source, uint seed, int sortingOrderOffset = 0, int typeId = 0)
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
        var material = RockChips.ForRock(typeId);
        burst.Fall = material.Fall;
        if (typeId > 0) chips.Emit(material, position, burst.Size, source, sortingOrderOffset, seed);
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
            fragment.Velocity = direction * burst.Size * (1.2f + Next(ref seed) * 0.8f) * material.Speed;
            fragment.Velocity.y += material.Lift * burst.Size;
            fragment.Angle = rotation.eulerAngles.z + Next(ref seed) * 90f;
            fragment.Spin = (Next(ref seed) - 0.5f) * 540f * material.Spin;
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
        if (deltaTime <= 0f) return;
        contacts.Advance(deltaTime);
        explosions.Advance(deltaTime);
        rocketImpacts?.Advance(deltaTime);
        groundPulses?.Advance(deltaTime);
        lavaSpills?.Advance(deltaTime);
        chips.Advance(deltaTime);
        if (bursts == null) return;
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
        Vector3 fall = Vector3.down * (burst.Fall * burst.Size * burst.Elapsed * burst.Elapsed);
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
        contacts?.Clear();
        explosions?.Clear();
        rocketImpacts?.Clear();
        groundPulses?.Clear();
        lavaSpills?.Clear();
        chips.Clear();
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
