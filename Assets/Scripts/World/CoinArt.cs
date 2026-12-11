using UnityEngine;

/// <summary>
/// Gambar koin pixel yang dipakai bersama oleh pickup di dunia dan ikon HUD.
/// Satu sumber seni supaya ikon HUD sama persis dengan koin yang jatuh.
/// </summary>
public static class CoinArt
{
    public const int IconSize = 9;

    private const float PixelsPerUnit = 16f;

    private static readonly Color32 Outline = new Color32(126, 82, 22, 255);
    private static readonly Color32 Body = PixelPalette.Gold;
    private static readonly Color32 Shade = new Color32(196, 132, 36, 255);
    private static readonly Color32 Light = new Color32(255, 244, 178, 255);

    private static Sprite sharedSprite;

    /// <summary>Sprite koin bersama untuk pickup di dunia.</summary>
    public static Sprite SharedSprite
    {
        get
        {
            if (sharedSprite != null) return sharedSprite;

            var surface = new PixelSurface(IconSize, IconSize);
            surface.Clear(PixelPalette.Clear);
            Paint(surface, 0, 0);

            sharedSprite = PixelSurface.ToSprite(
                surface.ToTexture("CoinTexture"), PixelsPerUnit, "CoinSprite");

            return sharedSprite;
        }
    }

    /// <summary>Tempel ikon koin ke surface HUD dengan sudut kiri-bawah di (x, y).</summary>
    public static void DrawInto(PixelSurface surface, int x, int y)
    {
        if (surface == null) return;

        Paint(surface, x, y);
    }

    private static void Paint(PixelSurface surface, int originX, int originY)
    {
        float center = (IconSize - 1) * 0.5f;

        for (int y = 0; y < IconSize; y++)
        {
            for (int x = 0; x < IconSize; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                if (distance > 4.2f) continue;

                if (distance > 3.3f)
                {
                    surface.Px(originX + x, originY + y, Outline);
                    continue;
                }

                Color32 color = Body;
                if (dx + dy > 2.2f) color = Shade;
                else if (dx + dy < -2.0f) color = Light;

                surface.Px(originX + x, originY + y, color);
            }
        }

        // Relief kecil di tengah koin supaya terbaca sebagai koin.
        surface.Px(originX + 4, originY + 3, Outline);
        surface.Px(originX + 4, originY + 4, Outline);
        surface.Px(originX + 4, originY + 5, Outline);
    }
}
