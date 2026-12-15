using UnityEngine;

/// <summary>
/// Font pixel 3x5 (huruf besar, angka, dan beberapa simbol).
/// Digambar ke PixelSurface dengan origin kiri bawah.
/// </summary>
public static class PixelFont
{
    public const int GlyphWidth = 3;
    public const int GlyphHeight = 5;
    public const int Advance = 4;

    private static readonly string[] Glyphs =
    {
        // 0-9
        "111101101101111",
        "010110010010111",
        "111001111100111",
        "111001111001111",
        "101101111001001",
        "111100111001111",
        "111100111101111",
        "111001001001001",
        "111101111101111",
        "111101111001111",
        // A-Z
        "111101111101101", // A
        "111101110101111", // B
        "111100100100111", // C
        "110101101101110", // D
        "111100111100111", // E
        "111100111100100", // F
        "111100101101111", // G
        "101101111101101", // H
        "111010010010111", // I
        "001001001101111", // J
        "101101110101101", // K
        "100100100100111", // L
        "101111111101101", // M
        "110101101101101", // N
        "111101101101111", // O
        "111101111100100", // P
        "111101101111001", // Q
        "111101110101101", // R
        "111100111001111", // S
        "111010010010010", // T
        "101101101101111", // U
        "101101101101010", // V
        "101101111111101", // W
        "101101010101101", // X
        "101101010010010", // Y
        "111001010100111"  // Z
    };

    private static readonly string Slash = "001001010100100";
    private static readonly string Plus = "000010111010000";
    private static readonly string Minus = "000000111000000";
    private static readonly string Percent = "101001010100101";
    private static readonly string Colon = "000010000010000";
    private static readonly string Dot = "000000000000110";
    private static readonly string EqualsGlyph = "000111000111000";
    private static readonly string Blank = "000000000000000";

    public static int Measure(string text, int scale = 1)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return text.Length * Advance * scale - scale;
    }

    public static int MeasureHeight(int scale = 1)
    {
        return GlyphHeight * scale;
    }

    public static void Draw(PixelSurface surface, string text, int x, int y, Color32 color, int scale = 1)
    {
        if (string.IsNullOrEmpty(text)) return;

        int cursorX = x;

        for (int i = 0; i < text.Length; i++)
        {
            string glyph = GlyphFor(text[i]);
            if (glyph != null) DrawGlyph(surface, glyph, cursorX, y, color, scale);
            cursorX += Advance * scale;
        }
    }

    public static void DrawShadowed(PixelSurface surface, string text, int x, int y, Color32 color, Color32 shadow, int scale = 1)
    {
        Draw(surface, text, x + scale, y - scale, shadow, scale);
        Draw(surface, text, x, y, color, scale);
    }

    public static void DrawCentered(PixelSurface surface, string text, int centerX, int y, Color32 color, int scale = 1, bool shadowed = false, Color32? shadow = null)
    {
        int width = Measure(text, scale);
        int x = centerX - width / 2;

        if (shadowed)
            DrawShadowed(surface, text, x, y, color, shadow ?? PixelPalette.TextShadow, scale);
        else
            Draw(surface, text, x, y, color, scale);
    }

    private static void DrawGlyph(PixelSurface surface, string glyph, int x, int y, Color32 color, int scale)
    {
        for (int row = 0; row < GlyphHeight; row++)
        {
            for (int col = 0; col < GlyphWidth; col++)
            {
                if (glyph[row * GlyphWidth + col] != '1') continue;

                surface.Fill(
                    x + col * scale,
                    y + (GlyphHeight - 1 - row) * scale,
                    scale,
                    scale,
                    color);
            }
        }
    }

    private static string GlyphFor(char c)
    {
        c = char.ToUpperInvariant(c);

        if (c >= '0' && c <= '9') return Glyphs[c - '0'];
        if (c >= 'A' && c <= 'Z') return Glyphs[10 + (c - 'A')];

        switch (c)
        {
            case '/': return Slash;
            case '+': return Plus;
            case '-': return Minus;
            case '%': return Percent;
            case ':': return Colon;
            case '.': return Dot;
            case '=': return EqualsGlyph;
            case ' ': return Blank;
            default: return Blank;
        }
    }
}

/// <summary>Palet warna HUD bergaya pixel.</summary>
public static class PixelPalette
{
    public static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    public static readonly Color32 Panel = new Color32(26, 21, 19, 225);
    public static readonly Color32 PanelLight = new Color32(48, 38, 32, 235);
    public static readonly Color32 Border = new Color32(201, 151, 63, 255);
    public static readonly Color32 BorderBright = new Color32(255, 221, 130, 255);
    public static readonly Color32 Gold = new Color32(246, 196, 78, 255);
    public static readonly Color32 Text = new Color32(246, 232, 200, 255);
    public static readonly Color32 TextShadow = new Color32(18, 14, 12, 230);
    public static readonly Color32 Cyan = new Color32(140, 235, 220, 255);
    public static readonly Color32 CyanDark = new Color32(34, 62, 58, 255);
    public static readonly Color32 BarBack = new Color32(40, 22, 20, 255);
    public static readonly Color32 Red = new Color32(214, 48, 42, 255);
    public static readonly Color32 RedLight = new Color32(255, 132, 108, 255);
    public static readonly Color32 Orange = new Color32(232, 122, 40, 255);
    public static readonly Color32 DarkRed = new Color32(146, 22, 28, 255);
    public static readonly Color32 White = new Color32(255, 255, 255, 255);
}
