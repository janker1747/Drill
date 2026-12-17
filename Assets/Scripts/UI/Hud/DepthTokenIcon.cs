using UnityEngine;
using UnityEngine.UI;

internal static class DepthTokenIcon
{
    private static Sprite sprite;

    internal static void Apply(Transform target)
    {
        if (target == null || !target.TryGetComponent<Image>(out var image)) return;
        if (sprite == null) sprite = CreateSprite();
        image.sprite = sprite;
        image.color = Color.white;
        image.preserveAspect = true;
    }

    private static Sprite CreateSprite()
    {
        string[] rows =
        {
            "   ######   ",
            "  #++++++#  ",
            " #++++++++# ",
            "#++######++#",
            "#++++++++++#",
            "#++######++#",
            "#++++++++++#",
            " #========# ",
            "  ########  "
        };
        int width = rows[0].Length;
        var pixels = new Color32[width * rows.Length];
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < width; x++)
            {
                pixels[(rows.Length - y - 1) * width + x] = rows[y][x] switch
                {
                    '#' => WorkstationPalette.Ink,
                    '+' => WorkstationPalette.Cream,
                    '=' => WorkstationPalette.Amber,
                    _ => new Color32(0, 0, 0, 0)
                };
            }
        }

        var texture = new Texture2D(width, rows.Length, TextureFormat.RGBA32, false)
        {
            name = "Depth token pixels",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var icon = Sprite.Create(texture, new Rect(0, 0, width, rows.Length), Vector2.one * .5f,
            1f, 0, SpriteMeshType.FullRect);
        icon.name = "Depth token";
        icon.hideFlags = HideFlags.HideAndDontSave;
        return icon;
    }
}
