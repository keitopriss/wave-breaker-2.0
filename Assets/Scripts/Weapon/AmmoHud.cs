using UnityEngine;

/// <summary>
/// Indikator senjata + ammo bergaya pixel di bawah bar HP (kiri atas layar),
/// sejajar dengan bar HP: ikon mini senjata aktif + namanya, satu ikon peluru
/// besar + angka "sekarang/kapasitas", dan petunjuk TAB. Bar progres reload
/// tidak lagi digambar di sini — itu urusan ReloadIndicator di atas kepala.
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
    private const int RowGap = 3;
    private const int WeaponIconWidth = 19;
    private const int WeaponIconHeight = 7;

    private static readonly string[] WeaponNames = { "PISTOL", "SHOTGUN", "RIFLE", "SNIPER" };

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
    private static readonly Color32 EmptyFill = new Color32(52, 42, 37, 120);

    private static readonly Color32 TextColor = new Color32(246, 232, 200, 255);
    private static readonly Color32 WeaponNameColor = new Color32(232, 179, 60, 255);
    private static readonly Color32 IconMetal = new Color32(190, 200, 214, 255);
    private static readonly Color32 IconMetalDark = new Color32(110, 118, 132, 255);
    private static readonly Color32 IconWood = new Color32(168, 112, 60, 255);
    private static readonly Color32 IconWoodDark = new Color32(120, 76, 38, 255);
    private static readonly Color32 IconScope = new Color32(92, 200, 220, 255);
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
    private int lastWeaponIndex = -1;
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
        int filled = Mathf.Clamp(weapon.CurrentAmmo, 0, capacity);
        int weaponIndex = Mathf.Clamp(weapon.CurrentWeaponIndex, 0, WeaponNames.Length - 1);

        // HUD amunisi hanya berubah saat jumlah peluru / senjata berubah.
        // Progres reload ditampilkan ReloadIndicator di atas kepala player.
        if (capacity != builtCapacity || filled != lastFilled ||
            weaponIndex != lastWeaponIndex ||
            !Mathf.Approximately(pixelsPerUnit, builtPixelsPerUnit))
        {
            Redraw(filled, capacity, weaponIndex);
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

    private void Redraw(int filled, int capacity, int weaponIndex)
    {
        string ammoText = filled + "/" + capacity;
        string weaponName = WeaponNames[weaponIndex];
        int textWidth = MeasureText(ammoText, TextScale);
        int textHeight = GlyphHeight * TextScale;

        // Baris ammo: satu ikon peluru besar (pip diskala 2x) + angka,
        // persis seperti tampilan aslinya sebelum ditambah baris senjata.
        int iconWidth = PipWidth * PipScale;
        int iconHeight = PipHeight * PipScale;
        int ammoRowWidth = iconWidth + TextGap + textWidth;
        int ammoRowHeight = Mathf.Max(iconHeight, textHeight);

        // Baris senjata: ikon mini senjata aktif + namanya.
        int weaponRowWidth = WeaponIconWidth + TextGap + MeasureText(weaponName, TextScale);
        int weaponRowHeight = Mathf.Max(WeaponIconHeight, textHeight);

        int hintWidth = MeasureText(HintText, 1);
        int contentWidth = Mathf.Max(Mathf.Max(ammoRowWidth, weaponRowWidth), hintWidth);
        int width = contentWidth + Padding * 2;

        // Tata letak dari bawah ke atas: hint, ammo, senjata.
        int hintY = 1;
        int ammoY = hintY + GlyphHeight + HintGap;
        int weaponY = ammoY + ammoRowHeight + RowGap;
        int height = weaponY + weaponRowHeight + 1;

        EnsureCanvas(width, height);

        for (int i = 0; i < pixels.Length; i++) pixels[i] = Transparent;

        DrawHint(Padding, hintY);

        int iconY = ammoY + (ammoRowHeight - iconHeight) / 2;
        DrawBulletIcon(Padding, iconY, filled > 0);

        int textY = ammoY + (ammoRowHeight - textHeight) / 2;
        DrawText(ammoText, Padding + iconWidth + TextGap, textY, TextColor);

        int weaponIconY = weaponY + (weaponRowHeight - WeaponIconHeight) / 2;
        DrawWeaponIcon(Padding, weaponIconY, weaponIndex);
        int weaponTextY = weaponY + (weaponRowHeight - textHeight) / 2;
        DrawText(weaponName, Padding + WeaponIconWidth + TextGap, weaponTextY, WeaponNameColor);

        texture.SetPixels32(pixels);
        texture.Apply(false, false);

        builtCapacity = capacity;
        lastFilled = filled;
        lastWeaponIndex = weaponIndex;
        builtPixelsPerUnit = pixelsPerUnit;
    }

    private void FillRect(int x, int y, int w, int h, Color32 color)
    {
        for (int yy = 0; yy < h; yy++)
            for (int xx = 0; xx < w; xx++)
                Px(x + xx, y + yy, color);
    }

    /// <summary>Ikon mini senjata aktif (19x7), mengarah ke kanan.</summary>
    private void DrawWeaponIcon(int x, int y, int weaponIndex)
    {
        void Block(int dx, int dy, int w, int h, Color32 color) =>
            FillRect(x + dx, y + dy, w, h, color);

        switch (weaponIndex)
        {
            case 1: // Shotgun: laras ganda panjang + popor kayu.
                Block(2, 3, 16, 2, IconMetal);
                Block(2, 5, 12, 1, IconMetalDark);
                Block(18, 3, 1, 2, BulletBody);
                Block(11, 2, 5, 2, IconWood);
                Block(0, 1, 4, 2, IconWood);
                Block(0, 1, 1, 2, IconWoodDark);
                Block(3, 0, 3, 3, IconWoodDark);
                break;

            case 2: // Rifle: laras panjang + scope + magasin tengah.
                Block(1, 3, 17, 2, IconMetal);
                Block(1, 5, 15, 1, IconMetalDark);
                Block(7, 6, 5, 1, IconMetalDark);
                Block(10, 6, 2, 1, IconScope);
                Block(18, 3, 1, 2, BulletBody);
                Block(9, 0, 3, 3, IconMetalDark);
                Block(0, 2, 4, 2, IconWood);
                Block(3, 0, 3, 3, IconWoodDark);
                break;

            default: // Pistol: laras pendek + grip kayu.
                Block(4, 3, 12, 2, IconMetal);
                Block(4, 5, 9, 1, IconMetalDark);
                Block(16, 3, 1, 2, BulletBody);
                Block(5, 0, 3, 3, IconWoodDark);
                Block(5, 0, 1, 3, IconWood);
                Block(8, 2, 3, 1, IconMetalDark);
                break;
        }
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

    private void DrawText(string text, int x, int y, Color32 color)
    {
        // Bayangan dulu supaya teks tetap terbaca walau tanpa panel.
        DrawTextPass(text, x, y, TextShadow, 1, TextScale);
        DrawTextPass(text, x, y, color, 0, TextScale);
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
    private void DrawBulletIcon(int x, int y, bool filled)
    {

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
                    color = cell == '1' ? EmptyOutline : EmptyFill;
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
            case 'D': return "110101101101110";
            case 'E': return "111100110100111";
            case 'F': return "111100111100100";
            case 'G': return "111100101101111";
            case 'H': return "101101111101101";
            case 'I': return "111010010010111";
            case 'L': return "100100100100111";
            case 'N': return "101111111101101";
            case 'O': return "111101101101111";
            case 'P': return "111101111100100";
            case 'R': return "111101111110101";
            case 'S': return "111100111001111";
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
