using UnityEngine;

/// <summary>Short mineral accents on top of the original sheet fragments. No gameplay or shared RNG state.</summary>
internal sealed class RockChips
{
    internal enum Shape { Flake, Dust, Glint, Coin, Shard }
    internal readonly struct Material
    {
        internal readonly Shape Mark;
        internal readonly Color32 Tint;
        internal readonly float Speed, Lift, Fall, Spin;
        internal Material(Shape mark, uint rgb, float speed, float lift, float fall, float spin)
        {
            Mark = mark;
            Tint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            Speed = speed; Lift = lift; Fall = fall; Spin = spin;
        }
    }

    // Speed and gravity apply to the large fragments. Highlights have a separate, faster trajectory.
    internal static Material ForRock(int typeId) => typeId switch
    {
        1  => new(Shape.Flake, 0xD4DEEA, 1.05f, .05f, 3f, 1.15f),
        2  => new(Shape.Glint, 0xFFF793, 1.17f, .43f, 1.5f, 1.6f),
        3  => new(Shape.Shard, 0xFF9973, 1.48f, .36f, 5.6f, .64f),
        7  => new(Shape.Glint, 0xFFB5DB, .94f, .86f, 1f, 1.32f),
        8  => new(Shape.Flake, 0x73A5FF, 1.18f, .25f, 6f, .71f),
        9  => new(Shape.Dust,  0xDA955D, .74f, .09f, 5.2f, .48f),
        10 => new(Shape.Coin,  0xFFFFFF, 1.13f, .78f, 3.2f, 1.24f),
        11 => new(Shape.Shard, 0x88FFEE, 1.34f, .23f, 2.5f, 1.66f),
        12 => new(Shape.Glint, 0xFFB2F0, .87f, .14f, 2.2f, .45f),
        13 => new(Shape.Shard, 0xACFF6A, 1.55f, .03f, 2.5f, 1.8f),
        14 => new(Shape.Glint, 0xFFE557, 1.15f, .53f, 1.5f, 1.4f),
        15 => new(Shape.Shard, 0xEEF4FF, 1.42f, .05f, 3.1f, .62f),
        16 => new(Shape.Shard, 0xFFA6FF, 1.58f, .19f, 4f, 1.77f),
        17 => new(Shape.Coin,  0xFFFFFF, 1.05f, .93f, 4.3f, 1.15f),
        18 => new(Shape.Dust,  0xFFE7AF, .88f, .36f, 1.4f, 1.1f),
        19 => new(Shape.Glint, 0x88DBFF, 1.34f, .05f, 1f, .61f),
        20 => new(Shape.Glint, 0xFFAD6C, 1.15f, .59f, 1.7f, 1.51f),
        21 => new(Shape.Flake, 0xF5FAFF, 1.02f, .26f, 2.1f, 1.26f),
        _  => new(Shape.Flake, 0xFFFFFF, 1f, 0f, 3f, 1f)
    };

    private struct Chip
    {
        internal SpriteRenderer View;
        internal Transform Pose;
        internal Vector3 Start, Travel, Fall, Scale;
        internal Color Tint;
        internal Shape Mark;
        internal float Age, Duration;
    }

    private readonly Chip[] chips = new Chip[24];
    private int cursor;

    internal void Initialize(Transform parent)
    {
        for (int i = 0; i < chips.Length; i++)
        {
            var view = new GameObject("Mineral chip", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            view.transform.SetParent(parent, false);
            view.sprite = DrillPixelArt.Chip;
            view.enabled = false;
            chips[i] = new Chip { View = view, Pose = view.transform };
        }
    }

    internal void Emit(Material material, Vector3 at, float width, SpriteRenderer source, int orderOffset, uint seed)
    {
        var shape = material.Mark;
        bool dust = shape == Shape.Dust, coin = shape == Shape.Coin, shard = shape == Shape.Shard;
        int count = coin ? 3 : shard ? 5 : shape == Shape.Flake ? 2 : 4;
        Sprite sprite = shape switch
        {
            Shape.Glint => DrillPixelArt.Spark,
            Shape.Dust => DrillPixelArt.Dust,
            Shape.Coin => DrillPixelArt.Coin,
            Shape.Shard => DrillPixelArt.Bar,
            _ => DrillPixelArt.Chip
        };
        float phase = (seed & 255) * (2f * Mathf.PI / 256f);
        for (int i = 0; i < count; i++)
        {
            ref Chip chip = ref chips[cursor];
            cursor = (cursor + 1) % chips.Length;
            float angle = coin ? .58f + i : phase + i * (2f * Mathf.PI / count);
            Vector3 outward = new(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            float size = width * (dust ? .195f : coin ? .153f : shard ? .174f : shape == Shape.Glint ? .14f : .07f);
            chip.Age = 0;
            chip.Duration = (dust ? .26f : coin ? .30f : shard ? .105f : .16f) + .023f * (i % 3);
            chip.Start = at + outward * (.23f * width);
            chip.Travel = (outward * (dust ? .33f : .48f) + Vector3.up * (coin ? .44f : dust ? .16f : .03f)) * width;
            chip.Fall = Vector3.down * width * (coin ? .71f : dust ? 0f : .08f);
            chip.Scale = new Vector3(size, shard ? size * .29f : size, 1);
            chip.Mark = shape;
            chip.Tint = material.Tint;
            if (dust) chip.Tint.a = .71f;
            chip.View.sprite = sprite;
            chip.View.sortingLayerID = source.sortingLayerID;
            chip.View.sortingOrder = source.sortingOrder + orderOffset + 5;
            chip.Pose.SetPositionAndRotation(chip.Start, shard ? Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg) : Quaternion.identity);
            chip.Pose.localScale = chip.Scale;
            chip.View.color = chip.Tint;
            chip.View.enabled = true;
        }
    }

    internal void Advance(float dt)
    {
        for (int i = 0; i < chips.Length; i++)
        {
            ref Chip chip = ref chips[i];
            if (!chip.View.enabled) continue;
            chip.Age += dt;
            float t = chip.Age / chip.Duration;
            if (t >= 1f) { chip.View.enabled = false; continue; }
            chip.Pose.position = chip.Start + chip.Travel * (t * (2f - t)) + chip.Fall * (t * t);
            Vector3 scale = chip.Scale * (chip.Mark == Shape.Dust ? 1f + .8f * t : 1f - .55f * t);
            if (chip.Mark == Shape.Coin) scale.x *= .2f + .8f * Mathf.Abs(Mathf.Cos(t * Mathf.PI * 2));
            chip.Pose.localScale = scale;
            Color color = chip.Tint;
            color.a *= 1f - Mathf.SmoothStep(0f, 1f, t);
            chip.View.color = color;
        }
    }

    internal void Clear()
    {
        foreach (var chip in chips)
            if (chip.View != null) chip.View.enabled = false;
    }
}
