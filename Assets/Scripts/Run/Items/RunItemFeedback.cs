using UnityEngine;

/// <summary>Short pixel animations for run equipment. World impacts stay on the rock while pickups and repairs follow the rig.</summary>
internal sealed class RunItemFeedback
{
    internal enum Art { Strike, Charge, Repair, Guard, Thrust, Coins, Experience, Scan, Signal, Jet, Shards, Echo, Cooling, Blast, Spring, Corners }
    private enum Motion { Attached, World, Collect, Travel }
    private const int FrameCount = 6;
    private const float Lifetime = .36f;
    private static Sprite[,] atlas;

    private sealed class Burst
    {
        public SpriteRenderer View;
        public Transform Anchor;
        public Vector3 Origin, Offset, Travel;
        public Quaternion Rotation;
        public Motion Motion;
        public Art Art;
        public float Age;
    }

    private readonly Transform rig;
    private readonly PlayerMovement movement;
    private readonly Transform[] mounts = new Transform[42];
    private readonly float[] nextProc = new float[42];
    private readonly Burst[] bursts = new Burst[12];
    private int cursor;

    internal RunItemFeedback(PlayerMovement movement)
    {
        this.movement = movement;
        rig = movement.transform;
        foreach (var mount in rig.GetComponentsInChildren<PassiveItemVisual>(true))
            if ((uint)mount.ItemNumber < mounts.Length) mounts[mount.ItemNumber] = mount.EffectOrigin;
        for (int i = 0; i < bursts.Length; i++)
        {
            var child = new GameObject("Item feedback " + i, typeof(SpriteRenderer));
            child.transform.SetParent(rig, false);
            var view = child.GetComponent<SpriteRenderer>();
            view.sortingOrder = 65;
            view.enabled = false;
            bursts[i] = new Burst { View = view };
        }
    }

    internal static Sprite Frame(Art artwork, float progress)
    {
        if (atlas == null)
        {
            atlas = new Sprite[System.Enum.GetValues(typeof(Art)).Length, FrameCount];
            foreach (var sprite in Resources.LoadAll<Sprite>("Effects/RunItemFeedback"))
            {
                string label = sprite.name;
                int split = label.LastIndexOf('_');
                if (split > 0 && System.Enum.TryParse(label.Substring(0, split), out Art art)
                    && int.TryParse(label.Substring(split + 1), out int frame) && (uint)frame < FrameCount)
                    atlas[(int)art, frame] = sprite;
            }
        }
        return atlas[(int)artwork, Mathf.Clamp((int)(progress * FrameCount), 0, FrameCount - 1)];
    }

    private static Art Artwork(int n)
    {
        switch (n)
        {
            case 1: case 2: case 3: case 4: case 11: case 15: case 25: return Art.Strike;
            case 5: case 8: case 9: case 12: case 24: case 37: case 38: return Art.Charge;
            case 10: return Art.Cooling;
            case 14: return Art.Spring;
            case 13: case 28: return Art.Repair;
            case 26: case 29: return Art.Guard;
            case 23: case 30: case 34: return Art.Thrust;
            case 17: case 20: return Art.Coins;
            case 18: case 19: case 39: return Art.Experience;
            case 16: return Art.Scan;
            case 41: return Art.Signal;
            case 7: case 35: return Art.Jet;
            case 22: case 31: return Art.Shards;
            case 32: return Art.Corners;
            case 21: case 27: return Art.Blast;
            default: return Art.Echo; // delayed hit, echo, stabilizer and effect copy
        }
    }

    internal void Play(int number, Vector3 at, Vector2Int direction, bool pickup)
    {
        if (number <= 0 || number >= mounts.Length) return;
        // Several rocks or item handlers can contribute to one strike. Coalesce only the same item.
        if (!pickup && Time.time < nextProc[number]) return;
        nextProc[number] = Time.time + (number == 1 || number == 23 || number == 16 ? .24f : .10f);
        if (!pickup && (number == 21 || number == 27)) return; // The hit already emitted a ground wave.

        var b = bursts[cursor];
        cursor = (cursor + 1) % bursts.Length;
        float cell = Mathf.Min(movement.CellSize.x, movement.CellSize.y);
        var mount = mounts[number];
        b.Anchor = mount != null && mount.gameObject.activeInHierarchy ? mount : rig;
        b.Art = Artwork(number);
        b.Motion = Motion.Attached;
        b.Offset = b.Anchor == rig ? Vector3.up * cell * .48f : Vector3.zero;
        b.Travel = Vector3.zero;
        b.Origin = at;
        b.Rotation = Quaternion.identity;
        b.Age = 0f;
        Vector3 forward = direction == Vector2Int.zero ? -rig.up : (Vector3)(Vector2)direction;
        float size = cell * (pickup ? 1.08f : .84f);
        if (!pickup)
        {
            switch (b.Art)
            {
                case Art.Coins: case Art.Experience:
                    b.Motion = Motion.Collect;
                    if (number == 20) b.Origin += Vector3.up * cell * .85f;
                    break;
                case Art.Jet:
                    if (direction == Vector2Int.zero) forward = Vector3.down;
                    b.Motion = Motion.Travel;
                    b.Travel = Vector3.Scale(forward, (Vector3)movement.CellSize) * (number == 35 ? 3f : 1f);
                    b.Rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, forward));
                    break;
                case Art.Strike:
                    b.Motion = Motion.World;
                    b.Origin -= forward * cell * .32f;
                    b.Rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, forward));
                    break;
                case Art.Scan: case Art.Shards: case Art.Blast: case Art.Corners:
                    b.Motion = Motion.World;
                    b.Rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, forward));
                    if (number == 32) b.Rotation = Quaternion.identity;
                    if (number == 32) size = cell * 1.9f;
                    break;
                case Art.Echo:
                    if (number == 6 || number == 33 || number == 40) b.Motion = Motion.World;
                    break;
                case Art.Guard:
                    b.Anchor = rig;
                    b.Offset = Vector3.zero;
                    size = cell * 1.4f;
                    break;
                case Art.Thrust:
                    b.Rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.down, -forward));
                    b.Motion = Motion.World;
                    b.Origin = b.Anchor.position - forward * cell * .35f;
                    break;
            }
        }
        b.View.transform.localScale = Vector3.one * size;
        b.View.enabled = true;
        Draw(b);
    }

    private void Draw(Burst b)
    {
        float t = b.Age / Lifetime;
        Vector3 pos = b.Origin;
        switch (b.Motion)
        {
            case Motion.Attached: pos = b.Anchor.position + b.Offset; break;
            case Motion.Collect:
                pos = Vector3.Lerp(b.Origin, b.Anchor.position, t * t)
                    + Vector3.up * (Mathf.Sin(t * Mathf.PI) * movement.CellSize.y * .26f);
                break;
            case Motion.Travel: pos += b.Travel * Mathf.Clamp01(t * 1.25f); break;
        }
        b.View.transform.SetPositionAndRotation(pos + Vector3.back * .45f, b.Rotation);
        b.View.sprite = Frame(b.Art, t);
    }

    internal void Advance(float dt)
    {
        foreach (var b in bursts)
        {
            if (!b.View.enabled) continue;
            b.Age += dt;
            if (b.Age >= Lifetime) b.View.enabled = false;
            else Draw(b);
        }
    }

    internal void Clear()
    {
        foreach (var b in bursts) b.View.enabled = false;
        System.Array.Clear(nextProc, 0, nextProc.Length);
    }
}
