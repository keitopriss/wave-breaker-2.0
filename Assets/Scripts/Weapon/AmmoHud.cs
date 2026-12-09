using UnityEngine;

/// <summary>
/// Indikator ammo bergaya pixel di atas kepala player:
/// panel gelap + angka "sekarang/kapasitas" + ikon peluru.
/// Semua gambar dibuat runtime ke satu Texture2D kecil (Point filter),
/// jadi tidak butuh aset art atau prefab tambahan.
/// </summary>
public class AmmoHud : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private WeaponController weapon;
    [SerializeField] private Transform followTarget;

    [Header("Tata Letak")]
    [SerializeField] private Vector3 offset = new Vector3(0f, 1.3f, 0f);
    [SerializeField, Min(1f)] private float pixelsPerUnit = 20f;
    [SerializeField] private int sortingOrder = 25;

    [Header("Reload")]
    [SerializeField, Min(0.1f)] private float blinkSpeed = 8f;

    private const int Padding = 2;
    private const int TextGap = 3;
    private const int PipGap = 1;
    private const int PipWidth = 5;
    private const int PipHeight = 9;
    private const int GlyphWidth = 3;
    private const int GlyphHeight = 5;
    private const int GlyphAdvance = GlyphWidth + 1;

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

    private static readonly Color32 PanelFill = new Color32(26, 21, 19, 215);
    private static readonly Color32 PanelBorder = new Color32(201, 151, 63, 255);
    private static readonly Color32 PanelBorderBlink = new Color32(255, 208, 100, 255);
    private static readonly Color32 PanelBorderDim = new Color32(122, 88, 40, 255);

    private static readonly Color32 BulletOutline = new Color32(92, 58, 26, 255);
    private static readonly Color32 BulletBody = new Color32(232, 179, 60, 255);
    private static readonly Color32 BulletLight = new Color32(255, 240, 172, 255);
    private static readonly Color32 BulletShadow = new Color32(168, 112, 40, 255);

    private static readonly Color32 EmptyOutline = new Color32(74, 60, 50, 150);
    private static readonly Color32 EmptyFill = new Color32(52, 42, 37, 110);

    private static readonly Color32 TextColor = new Color32(246, 232, 200, 255);
    private static readonly Color32 TextReloadColor = new Color32(255, 214, 120, 255);
    private static readonly Color32 TextShadow = new Color32(18, 14, 12, 220);
    private static readonly Color32 Transparent = new Color32(0, 0, 0, 0);

    private SpriteRenderer canvasRenderer;
    private Texture2D texture;
    private Sprite sprite;
    private Color32[] pixels;
    private int textureWidth;
    private int textureHeight;
    private int builtCapacity = -1;
    private int lastFilled = -1;
    private bool lastReloading;
    private bool lastBlink;

    private void Awake()
    {
        if (weapon == null) weapon = GetComponentInParent<WeaponController>();
        if (followTarget == null) followTarget = transform.parent;
        if (followTarget == null && weapon != null) followTarget = weapon.transform.root;

        var canvas = new GameObject("AmmoHudCanvas");
        canvas.transform.SetParent(transform, false);

        canvasRenderer = canvas.AddComponent<SpriteRenderer>();
        canvasRenderer.sortingOrder = sortingOrder;
    }

    /// <summary>Dipakai WeaponController saat HUD belum ada di scene.</summary>
    public void Configure(WeaponController owner, Transform target)
    {
        weapon = owner;
        followTarget = target;
    }

    private void LateUpdate()
    {
        if (weapon == null || canvasRenderer == null) return;

        if (followTarget != null)
            transform.position = followTarget.position + offset;

        int capacity = weapon.MagazineSize;
        bool reloading = weapon.IsReloading;

        int filled = reloading
            ? Mathf.Clamp(Mathf.FloorToInt(weapon.ReloadProgress * capacity + 0.0001f), 0, capacity)
            : Mathf.Clamp(weapon.CurrentAmmo, 0, capacity);

        bool blink = Mathf.Sin(Time.time * blinkSpeed * Mathf.PI * 2f) > 0f;

        if (capacity == builtCapacity && filled == lastFilled && reloading == lastReloading && (!reloading || blink == lastBlink))
            return;

        Redraw(filled, capacity, reloading, blink);
    }

    private void Redraw(int filled, int capacity, bool reloading, bool blink)
    {
        string ammoText = filled + "/" + capacity;
        int textWidth = MeasureText(ammoText);
        int pipWidth = capacity * PipWidth + Mathf.Max(0, capacity - 1) * PipGap;
        int width = Padding * 2 + textWidth + TextGap + pipWidth;
        int height = PipHeight + Padding * 2;

        EnsureCanvas(width, height);

        for (int i = 0; i < pixels.Length; i++) pixels[i] = Transparent;

        DrawPanel(width, height, reloading, blink);

        int textY = Padding + (PipHeight - GlyphHeight) / 2;
        DrawText(ammoText, Padding, textY, reloading);

        int pipX = Padding + textWidth + TextGap;
        int pipY = Padding;
        for (int i = 0; i < capacity; i++)
            DrawPip(pipX + i * (PipWidth + PipGap), pipY, i < filled);

        texture.SetPixels32(pixels);
        texture.Apply(false, false);

        builtCapacity = capacity;
        lastFilled = filled;
        lastReloading = reloading;
        lastBlink = blink;
    }

    private void EnsureCanvas(int width, int height)
    {
        if (texture != null && width == textureWidth && height == textureHeight)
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
    }

    private void DrawPanel(int width, int height, bool reloading, bool blink)
    {
        Color32 border = !reloading ? PanelBorder : (blink ? PanelBorderBlink : PanelBorderDim);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool edgeX = x == 0 || x == width - 1;
                bool edgeY = y == 0 || y == height - 1;
                bool corner = edgeX && edgeY;

                if (corner) continue;

                Px(x, y, edgeX || edgeY ? border : PanelFill);
            }
        }
    }

    private void DrawText(string text, int x, int y, bool reloading)
    {
        // Bayangan dulu supaya angka tetap terbaca di atas panel.
        DrawTextPass(text, x, y, TextShadow, 1);
        DrawTextPass(text, x, y, reloading ? TextReloadColor : TextColor, 0);
    }

    private void DrawTextPass(string text, int x, int y, Color32 color, int offset)
    {
        for (int i = 0; i < text.Length; i++)
        {
            string glyph = GlyphFor(text[i]);
            if (glyph != null) DrawGlyph(glyph, x, y, color, offset);
            x += GlyphAdvance;
        }
    }

    private void DrawGlyph(string glyph, int x, int y, Color32 color, int offset)
    {
        for (int row = 0; row < GlyphHeight; row++)
        {
            for (int col = 0; col < GlyphWidth; col++)
            {
                if (glyph[row * GlyphWidth + col] != '1') continue;

                int px = x + col + offset;
                int py = y + (GlyphHeight - 1 - row) - offset;
                Px(px, py, color);
            }
        }
    }

    private void DrawPip(int x, int y, bool filled)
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

                Px(x + col, y + (PipHeight - 1 - row), color);
            }
        }
    }

    private void Px(int x, int y, Color32 color)
    {
        if (x < 0 || y < 0 || x >= textureWidth || y >= textureHeight) return;
        pixels[y * textureWidth + x] = color;
    }

    private static int MeasureText(string text)
    {
        return text.Length * GlyphAdvance - 1;
    }

    private static string GlyphFor(char c)
    {
        if (c >= '0' && c <= '9') return DigitGlyphs[c - '0'];
        if (c == '/') return SlashGlyph;
        return null;
    }

    private void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);
    }
}
