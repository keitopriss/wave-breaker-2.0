using UnityEngine;

/// <summary>
/// HUD layar: garis merah HP di kiri atas, XP bar tipis di tengah atas,
/// dan teks level. Semua digambar procedural (tanpa aset).
/// </summary>
public class ScreenHud : MonoBehaviour
{
    public static ScreenHud Instance { get; private set; }

    /// <summary>
    /// Posisi acuan HUD dalam koordinat lokal kamera (titik 0 = tengah layar).
    /// Dipakai juga oleh AmmoHud supaya semua elemen kiri atas sejajar.
    /// </summary>
    public struct HudLayout
    {
        public float LeftEdge;     // x tepi kiri HP bar
        public float HpCenterY;    // y tengah HP bar
        public float HpHeight;     // tinggi HP bar (unit dunia)
        public float PixelsPerUnit;
        public float Margin;
        public int SortingOrder;
    }

    public const float DefaultMargin = 0.4f;
    public const float DefaultPixelsPerUnit = 20f;

    // Jarak baris HP dari tepi atas layar (unit dunia, sebelum margin).
    private const float HpTopOffset = 0.82f;

    [Header("Tata Letak")]
    [SerializeField, Min(0f)] private float margin = DefaultMargin;
    [SerializeField, Min(1f)] private float pixelsPerUnit = DefaultPixelsPerUnit;
    [SerializeField] private int sortingOrder = 100;

    private const int HpWidth = 150;
    private const int HpHeight = 9;
    private const int XpWidth = 260;
    private const int XpHeight = 5;

    /// <summary>
    /// Layout HUD kiri atas. Tetap mengembalikan nilai wajar walau ScreenHud
    /// belum ada di scene (mis. saat Play baru dimulai).
    /// </summary>
    public static HudLayout GetLayout(Camera cam)
    {
        var hud = Instance;

        float marginValue = hud != null ? hud.margin : DefaultMargin;
        float ppu = hud != null ? hud.pixelsPerUnit : DefaultPixelsPerUnit;
        if (cam == null && hud != null) cam = hud.cam;
        if (cam == null) cam = Camera.main;

        float ortho = cam != null ? cam.orthographicSize : 6f;
        float aspect = cam != null && cam.aspect > 0f ? cam.aspect : 16f / 9f;
        float halfWidth = ortho * aspect;

        return new HudLayout
        {
            LeftEdge = -halfWidth + marginValue,
            HpCenterY = ortho - marginValue - HpTopOffset,
            HpHeight = HpHeight / Mathf.Max(1f, ppu),
            PixelsPerUnit = ppu,
            Margin = marginValue,
            SortingOrder = hud != null ? hud.sortingOrder : 100
        };
    }

    private Camera cam;
    private PlayerHealth health;
    private PlayerLevel level;

    private SpriteRenderer hpRenderer;
    private SpriteRenderer xpRenderer;
    private SpriteRenderer levelRenderer;

    private Texture2D hpTexture;
    private Texture2D xpTexture;
    private Texture2D levelTexture;
    private Sprite hpSprite;
    private Sprite xpSprite;
    private Sprite levelSprite;

    private float lastHp = -1f;
    private float lastXp = -1f;
    private int lastLevel = -1;
    private float flashTimer;
    private int levelTextWidth = 1;

    private void Awake()
    {
        Instance = this;

        cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;

        hpRenderer = CreateRenderer("HpBar", sortingOrder);
        xpRenderer = CreateRenderer("XpBar", sortingOrder + 1);
        levelRenderer = CreateRenderer("LevelText", sortingOrder + 2);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (hpTexture != null) Destroy(hpTexture);
        if (xpTexture != null) Destroy(xpTexture);
        if (levelTexture != null) Destroy(levelTexture);
        if (hpSprite != null) Destroy(hpSprite);
        if (xpSprite != null) Destroy(xpSprite);
        if (levelSprite != null) Destroy(levelSprite);
    }

    private SpriteRenderer CreateRenderer(string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = order;
        return renderer;
    }

    private void LateUpdate()
    {
        if (cam == null) return;

        if (health == null) health = PlayerHealth.Instance;
        if (level == null) level = PlayerLevel.Instance;

        float ortho = cam.orthographicSize;
        float halfWidth = ortho * cam.aspect;
        float top = ortho - margin;

        float hpWidth = HpWidth / pixelsPerUnit;
        float xpWidth = XpWidth / pixelsPerUnit;
        float levelWidth = levelTextWidth / pixelsPerUnit;

        if (health != null)
        {
            float value = health.Normalized;

            if (lastHp >= 0f && value < lastHp - 0.0001f)
                flashTimer = 0.12f;

            bool changed = !Mathf.Approximately(value, lastHp);
            bool flashing = flashTimer > 0f;

            if (changed || flashing)
            {
                DrawHealth(value);
                lastHp = value;
            }

            if (flashing)
            {
                flashTimer = Mathf.Max(0f, flashTimer - Time.unscaledDeltaTime);
                if (flashTimer <= 0f) DrawHealth(value);
            }
        }

        if (level != null)
        {
            if (!Mathf.Approximately(level.XpNormalized, lastXp) || level.Level != lastLevel)
            {
                DrawXp(level.XpNormalized);
                DrawLevelText(level.Level);
                lastXp = level.XpNormalized;
                lastLevel = level.Level;
                levelTextWidth = Mathf.Max(1, PixelFont.Measure("LV " + level.Level, 2) + 4);
                levelWidth = levelTextWidth / pixelsPerUnit;
            }
        }

        if (hpRenderer != null)
            hpRenderer.transform.localPosition = new Vector3(-halfWidth + margin + hpWidth * 0.5f, top - HpTopOffset, 1f);

        if (xpRenderer != null)
            xpRenderer.transform.localPosition = new Vector3(0f, top - 0.13f, 1f);

        if (levelRenderer != null)
            levelRenderer.transform.localPosition = new Vector3(-xpWidth * 0.5f - 0.22f - levelWidth * 0.5f, top - 0.13f, 1f);
    }

    private void DrawHealth(float normalized)
    {
        var surface = new PixelSurface(HpWidth, HpHeight);
        surface.Clear(PixelPalette.Clear);
        surface.Panel(HpWidth, HpHeight, PixelPalette.BarBack, new Color32(20, 16, 14, 230));

        Color32 color = normalized <= 0.25f ? PixelPalette.DarkRed
            : normalized <= 0.5f ? PixelPalette.Orange
            : PixelPalette.Red;

        if (flashTimer > 0f) color = PixelPalette.White;

        int fill = Mathf.RoundToInt((HpWidth - 2) * normalized);

        if (fill > 0)
        {
            surface.Fill(1, 1, fill, HpHeight - 2, color);
            surface.Fill(1, HpHeight - 3, fill, 1, Color32.Lerp(color, PixelPalette.White, 0.35f));
        }

        Apply(ref hpTexture, ref hpSprite, hpRenderer, surface, "HpBarTexture");
    }

    private void DrawXp(float normalized)
    {
        var surface = new PixelSurface(XpWidth, XpHeight);
        surface.Clear(PixelPalette.Clear);
        surface.Panel(XpWidth, XpHeight, PixelPalette.CyanDark, new Color32(20, 16, 14, 230));

        int fill = Mathf.RoundToInt((XpWidth - 2) * normalized);

        if (fill > 0)
        {
            surface.Fill(1, 1, fill, XpHeight - 2, PixelPalette.Cyan);
            surface.Fill(1, XpHeight - 2, fill, 1, PixelPalette.White);
        }

        Apply(ref xpTexture, ref xpSprite, xpRenderer, surface, "XpBarTexture");
    }

    private void DrawLevelText(int value)
    {
        string text = "LV " + value;
        int textWidth = PixelFont.Measure(text, 2);
        int width = Mathf.Max(1, textWidth + 4);
        int height = PixelFont.MeasureHeight(2) + 4;

        var surface = new PixelSurface(width, height);
        surface.Clear(PixelPalette.Clear);
        PixelFont.DrawShadowed(surface, text, 2, 2, PixelPalette.Text, PixelPalette.TextShadow, 2);

        Apply(ref levelTexture, ref levelSprite, levelRenderer, surface, "LevelTextTexture");
    }

    private void Apply(ref Texture2D texture, ref Sprite sprite, SpriteRenderer renderer, PixelSurface surface, string name)
    {
        if (renderer == null) return;

        if (texture == null || texture.width != surface.Width || texture.height != surface.Height)
        {
            if (sprite != null) Destroy(sprite);
            if (texture != null) Destroy(texture);

            texture = surface.ToTexture(name);
            sprite = PixelSurface.ToSprite(texture, pixelsPerUnit, name);
            renderer.sprite = sprite;
            return;
        }

        texture.SetPixels32(surface.Pixels);
        texture.Apply(false, false);
    }
}
