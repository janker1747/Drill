using UnityEngine;

/// <summary>One tiny shared sheet. One local unit spans each sprite's width, flames pivot at the nozzle.</summary>
internal static class DrillPixelArt
{
    private static readonly Sprite[] sprites = new Sprite[9];
    internal static Sprite Bar => Get(0);
    internal static Sprite Spark => Get(1);
    internal static Sprite Dust => Get(2);
    internal static Sprite Chip => Get(3);
    internal static Sprite Coin => Get(4);
    internal static Sprite Flame(bool boost, int frame) => Get((boost ? 7 : 5) + (frame & 1));

    private static Sprite Get(int index)
    {
        if (sprites[index] == null) Bake();
        return sprites[index];
    }

    private static void Bake()
    {
        const int stride = 64;
        var texture = new Texture2D(stride, 16, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Drill hot metal"
        };
        Color32[] pixels = new Color32[stride * texture.height];
        Rect[] slices = new Rect[sprites.Length];
        void Stamp(int id, int x, int w, int h, string art, bool hot = false)
        {
            slices[id] = new Rect(x, 1, w, h);
            for (int row = 0; row < h; row++)
            for (int col = 0; col < w; col++)
            {
                pixels[(h - row) * stride + x + col] = art[w * row + col] switch
                {
                    '1' => hot ? new Color32(32, 109, 211, 255) : new Color32(216, 58, 21, 255),
                    '2' => hot ? new Color32(30, 218, 243, 255) : new Color32(255, 142, 13, 255),
                    '3' => hot ? new Color32(156, 251, 255, 255) : new Color32(255, 227, 92, 255),
                    '#' => new Color32(255, 255, 255, 255),
                    _ => default
                };
            }
        }
        const string shortJet =
            "......." + "..1...." + "....1.." + "......." + "....1.." + "...11.." + "..121.." +
            "..121.1" + ".12211." + "112321." + ".12321." + ".123321" + ".23#32." + "..3#3..";
        const string longJet =
            "....1.." + "......." + "....1.." + "...11.." + ".1.21.." + "..121.." + "..1221." +
            "1.1221." + ".123211" + ".12321." + ".12331." + "123#32." + ".23#32." + "..3#3..";
        Stamp(0, 1, 2, 2, "####");
        Stamp(1, 4, 5, 5, "..#.." + "..#.." + "#####" + "..#.." + "..#..");
        Stamp(2, 10, 5, 5, "..##." + ".####" + "#####" + "####." + ".##..");
        Stamp(3, 16, 3, 3, ".##" + "###" + "##.");
        Stamp(4, 20, 5, 5, ".222." + "23#32" + "23332" + "12321" + ".111.");
        Stamp(5, 26, 7, 14, shortJet);
        Stamp(6, 34, 7, 14, longJet);
        Stamp(7, 42, 7, 14, shortJet, true);
        Stamp(8, 50, 7, 14, longJet, true);
        texture.SetPixels32(pixels);
        texture.Apply();
        for (int id = 0; id < sprites.Length; id++)
            sprites[id] = Sprite.Create(texture, slices[id], new Vector2(.5f, id >= 5 ? 0f : .5f),
                slices[id].width, 0, SpriteMeshType.FullRect);
    }
}
