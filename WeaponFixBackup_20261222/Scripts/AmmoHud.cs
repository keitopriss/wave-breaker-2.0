using UnityEngine;

/// <summary>
/// Indikator ammo bergaya pixel di bawah bar HP (kiri atas layar):
/// satu ikon peluru besar lalu angka "sekarang/kapasitas", tanpa panel.
/// Semua gambar dibuat runtime ke satu Texture2D kecil (Point filter),
/// jadi tidak butuh aset art atau prefab tambahan.
/// </summary>
public class AmmoHud : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private WeaponController weapon;

    [Header("Tata Letak")]
    [SerializeField, Min(1f)] private float pixelsPerUnit = ScreenHud.DefaultPixelsPerUnit;
    [SerializeField, Min(0f)] private float gapBelowHealthBar = 0.14f;
    [SerializeField] private int sortingOrder = 105;

    [Header("Reload")]
    [SerializeField, Min(0.1f)] private float blinkSpeed = 8f;

    private const int Padding = 2;
    private const int TextGap = 3;
    private const int PipWidth = 5;
    private const int PipHeight = 9;
    private const int PipScale = 2;
    private const int GlyphWidth = 3;
    private const int GlyphHeight = 5;
    private const int GlyphAdvance = GlyphWidth + 1;
    private const int TextScale = 2;
    private const int HintGap = 2;
    private const string HintText = "TAB = BUFF";

    private static readonly string[] DigitGlyphs =
    {
        "111101101101111", // 0
        "010110010010111", // 1
        "111001111100111", // 2
        "111001111001111", // 3
        "101101111001001", // 4
        "111100111001111", // 5
        "111100111101111", // 6
        "111001001001001", // 7
        "111101111101111", // 8
        "111101111001111"  // 9
    };

    private const string SlashGlyph = "001001010100100";

    private static readonly string[] PipMask =
    {
        "00100",
        "01310",
        "01310",
        "12321",
        "12321",
        "12321",
        "12241",
        "01210",
        "00100"
    };

    private static readonly Color32 BulletOutline = new Color32(92, 58, 26, 255);
    private static readonly Color32 BulletBody = new Color32(232, 179, 60, 255);
    private static readonly Color32 BulletLight = new Color32(255, 240, 172, 255);
    private static readonly Color32 BulletShadow = new Color32(168, 112, 40, 255);

    private static readonly Color32 EmptyOutline = new Color32(74, 60, 50, 160);
    private static readonly Color32 EmptyOutlineBlink = new Color32(158, 126, 82, 220);
    private static readonly Color32 EmptyFill = new Color32(52, 42, 37, 120);

    private static readonly Color32 TextColor = new Color32(246, 232, 200, 255);
    private static readonly Color32 TextReloadColor = new Color32(255, 214, 120, 255);
    private static readonly Color32 TextShadow = new Color32(18, 14, 12, 230);
    private static readonly Color32 HintColor = new Color32(216, 202, 174, 150);
    private static readonly Color32 Transparent = new Color32(0, 0, 0, 0);

    private SpriteRenderer canvasRenderer;
    private Camera hudCamera;
    private Texture2D texture;
    private Sprite sprite;
    private Color32[] pixels;
    private int textureWidth;
    private int textureHeight;
    private int builtCapacity = -1;
    private int lastFilled = -1;
    private bool lastReloading;
    private bool lastBlink;
    private float builtPixelsPerUnit = -1f;

    private void Awake()
    {
        if (weapon == null) weapon = GetComponentInParent<WeaponController>();

        hudCamera = GetComponentInParent<Camera>();
        if (hudCamera == null) hudCamera = Camera.main;

        if (hudCamera != null && transform.parent != hudCamera.transform)
            transform.SetParent(hudCamera.transform, false);

        var canvas = new GameObject("AmmoHudCanvas");
        canvas.transform.SetParent(transform, false);

        canvasRenderer = canvas.AddComponent<SpriteRenderer>();
        canvasRenderer.sortingOrder = sortingOrder;
    }

    /// <summary>Dipakai WeaponController saat HUD dibuat otomatis.</summary>
    public void Configure(WeaponController owner)
    {
        weapon = owner;
    }

    private void LateUpdate()
    {
        if (weapon == null) return;

        if (hudCamera == null) hudCamera = Camera.main;

        // Jaga-jaga kalau HUD dibuat sebelum kamera siap (scene lama / parent player).
        if (hudCamera != null && transform.parent != hudCamera.transform)
            transform.SetParent(hudCamera.transform, false);

        ScreenHud.HudLayout layout = ScreenHud.GetLayout(hudCamera);
        pixelsPerUnit = Mathf.Max(1f, layout.PixelsPerUnit);

        if (canvasRenderer == null) return;

        int capacity = weapon.MagazineSize;
        bool reloading = weapon.IsReloading;

        int filled = reloading
            ? Mathf.Clamp(Mathf.FloorToInt(weapon.ReloadProgress * capacity + 0.0001f), 0, capacity)
            : Mathf.Clamp(weapon.CurrentAmmo, 0, capacity);

        bool blink = Mathf.Sin(Time.time * blinkSpeed * Mathf.PI * 2f) > 0f;

        if (capacity != builtCapacity || filled != lastFilled || reloading != lastReloading ||
            (!reloading || blink != lastBlink) || !Mathf.Approximately(pixelsPerUnit, builtPixelsPerUnit))
        {
            Redraw(filled, capacity, reloading, blink);
        }

        Position(layout);
    }

    /// <summary>Tempatkan panel ammo: rata kiri dengan HP bar, tepat di bawahnya.</summary>
    private void Position(ScreenHud.HudLayout layout)
    {
        canvasRenderer.sortingOrder = sortingOrder;

        float width = textureWidth / pixelsPerUnit;
        float height = textureHeight / pixelsPerUnit;

        float x = layout.LeftEdge + width * 0.5f;
        float top = layout.HpCenterY - layout.HpHeight * 0.5f - gapBelowHealthBar;
        float y = top - height * 0.5f;

        transform.localPosition = new Vector3(x, y, 1f);
    }

    private void Redraw(int filled, int capacity, bool reloading, bool blink)
    {
        string ammoText = filled + "/" + capacity;
        int textWidth = MeasureText(ammoText, TextScale);
        int textHeight = GlyphHeight * TextScale;

        // Satu ikon peluru besar (pip diskala 2x) lalu teks angka,
        // jadi lebarnya tidak tergantung kapasitas magazine.
        int iconWidth = PipWidth * PipScale;
        int iconHeight = PipHeight * PipScale;
        int contentHeight = Mathf.Max(iconHeight, textHeight);

        int contentWidth = iconWidth + TextGap + textWidth;
        int hintWidth = MeasureText(HintText, 1);
        int width = Mathf.Max(contentWidth, hintWidth) + Padding * 2;

        int hintY = 1;
        int contentBase = hintY + GlyphHeight + HintGap;
        int height = contentBase + contentHeight + 1;

        EnsureCanvas(width, height);

        for (int i = 0; i < pixels.Length; i++) pixels[i] = Transparent;

        int iconY = contentBase + (contentHeight - iconHeight) / 2;
        bool iconFilled = reloading ? blink : filled > 0;
        DrawBulletIcon(Padding, iconY, iconFilled, reloading && blink);

        int textY = contentBase + (contentHeight - textHeight) / 2;
        DrawText(ammoText, Padding + iconWidth + TextGap, textY, reloading);

        DrawHint(Padding, hintY);

        texture.SetPixels32(pixels);
        texture.Apply(false, false);

        builtCapacity = capacity;
        lastFilled = filled;
        lastReloading = reloading;
        lastBlink = blink;
        builtPixelsPerUnit = pixelsPerUnit;
    }

    private void EnsureCanvas(int width, int height)
    {
        bool ppuChanged = !Mathf.Approximately(builtPixelsPerUnit, pixelsPerUnit);

        if (texture != null && width == textureWidth && height == textureHeight && !ppuChanged)
        {
            if (pixels == null || pixels.Length != width * height)
                pixels = new Color32[width * height];
            return;
        }

        textureWidth = width;
        textureHeight = height;
        pixels = new Color32[width * height];

        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);

        texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "AmmoHudTexture",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0u, SpriteMeshType.FullRect);
        sprite.name = "AmmoHudSprite";

        canvasRenderer.sprite = sprite;
        builtPixelsPerUnit = pixelsPerUnit;
    }

    private void DrawText(string text, int x, int y, bool reloading)
    {
        // Bayangan dulu supaya angka tetap terbaca walau tanpa panel.
        DrawTextPass(text, x, y, TextShadow, 1, TextScale);
        DrawTextPass(text, x, y, reloading ? TextReloadColor : TextColor, 0, TextScale);
    }

    private void DrawTextPass(string text, int x, int y, Color32 color, int offset, int scale)
    {
        for (int i = 0; i < text.Length; i++)
        {
            string glyph = GlyphFor(text[i]);
            if (glyph != null) DrawGlyph(glyph, x, y, color, offset, scale);
            x += GlyphAdvance * scale;
        }
    }

    private void DrawGlyph(string glyph, int x, int y, Color32 color, int offset, int scale)
    {
        for (int row = 0; row < GlyphHeight; row++)
        {
            for (int col = 0; col < GlyphWidth; col++)
            {
                if (glyph[row * GlyphWidth + col] != '1') continue;

                int px = x + col * scale + offset;
                int py = y + (GlyphHeight - 1 - row) * scale - offset;
                FillPx(px, py, color, scale);
            }
        }
    }

    private void FillPx(int x, int y, Color32 color, int scale)
    {
        for (int yy = 0; yy < scale; yy++)
        {
            for (int xx = 0; xx < scale; xx++)
                Px(x + xx, y + yy, color);
        }
    }

    private void DrawHint(int x, int y)
    {
        DrawTextPass(HintText, x, y, TextShadow, 1, 1);
        DrawTextPass(HintText, x, y, HintColor, 0, 1);
    }

    /// <summary>Satu ikon peluru besar (mask pip diskala PipScale).</summary>
    private void DrawBulletIcon(int x, int y, bool filled, bool emptyBlink)
    {
        Color32 emptyOutline = emptyBlink ? EmptyOutlineBlink : EmptyOutline;

        for (int row = 0; row < PipHeight; row++)
        {
            string maskRow = PipMask[row];

            for (int col = 0; col < PipWidth; col++)
            {
                char cell = maskRow[col];
                if (cell == '0') continue;

                Color32 color;
                if (filled)
                {
                    switch (cell)
                    {
                        case '1': color = BulletOutline; break;
                        case '2': color = BulletBody; break;
                        case '3': color = BulletLight; break;
                        default: color = BulletShadow; break;
                    }
                }
                else
                {
                    color = cell == '1' ? emptyOutline : EmptyFill;
                }

                int px = x + col * PipScale;
                int py = y + (PipHeight - 1 - row) * PipScale;
                FillPx(px, py, color, PipScale);
            }
        }
    }

    private void Px(int x, int y, Color32 color)
    {
        if (x < 0 || y < 0 || x >= textureWidth || y >= textureHeight) return;
        pixels[y * textureWidth + x] = color;
    }

    private static int MeasureText(string text, int scale)
    {
        return text.Length * GlyphAdvance * scale - scale;
    }

    private static string GlyphFor(char c)
    {
        if (c >= '0' && c <= '9') return DigitGlyphs[c - '0'];

        switch (c)
        {
            case '/': return SlashGlyph;
            case 'A': return "111101111101101";
            case 'B': return "111101110101111";
            case 'F': return "111100111100100";
            case 'T': return "111010010010010";
            case 'U': return "101101101101111";
            case '=': return "000111000111000";
            default: return null;
        }
    }

    private void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);
    }
}
