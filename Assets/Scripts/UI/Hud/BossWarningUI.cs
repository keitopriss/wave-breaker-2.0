using UnityEngine;

/// <summary>
/// Banner peringatan saat mini boss (fase 5) atau boss terakhir (fase 10)
/// muncul. Digambar procedural dengan gaya pixel yang sama seperti HUD lain,
/// tampil beberapa detik lalu memudar. Dipasang otomatis oleh bootstrap.
/// </summary>
public class BossWarningUI : MonoBehaviour
{
    [Header("Tata Letak")]
    [SerializeField, Min(1f)] private float pixelsPerUnit = 26f;

    // Jarak dari tepi atas layar ke tepi atas banner (unit dunia). Diletakkan
    // di bawah BossHud (top - 2.6) dan tidak menutupi player di tengah layar.
    [SerializeField, Min(0f)] private float topOffset = 3.65f;
    [SerializeField] private int sortingOrder = 112;

    [Header("Durasi")]
    [SerializeField, Min(0.2f)] private float duration = 3.2f;
    [SerializeField, Min(0f)] private float fadeIn = 0.16f;
    [SerializeField, Min(0.1f)] private float fadeOut = 0.5f;
    [SerializeField, Min(0.02f)] private float blinkInterval = 0.15f;

    private const int TitleScale = 3;
    private const int LineScale = 2;
    private const int PaddingX = 12;
    private const int PaddingY = 8;
    private const int LineGap = 7;
    private const string TitleText = "PERINGATAN";

    private Camera cam;
    private SpriteRenderer renderer;
    private Texture2D[] textures;
    private Sprite[] sprites;
    private BossSpawner spawner;

    private bool showing;
    private float timer;
    private int spriteWidth;
    private int spriteHeight;

    private void Awake()
    {
        cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;

        var go = new GameObject("BossWarning");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, 1f);

        renderer = go.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = sortingOrder;
        renderer.enabled = false;
    }

    private void Start()
    {
        spawner = BossSpawner.Instance;
        if (spawner == null) spawner = FindAnyObjectByType<BossSpawner>();
        if (spawner != null) spawner.BossSpawned += OnBossSpawned;
    }

    private void OnDestroy()
    {
        if (spawner != null) spawner.BossSpawned -= OnBossSpawned;
        ClearSprites();
    }

    private void OnBossSpawned(Spider boss)
    {
        if (boss == null) return;

        BuildSprites(boss.IsMiniBoss, boss.BossWarningText);
        timer = 0f;
        showing = true;

        if (renderer != null)
        {
            renderer.sprite = sprites[0];
            renderer.color = Color.white;
            renderer.enabled = true;
        }
    }

    private void LateUpdate()
    {
        if (!showing || renderer == null || cam == null || sprites == null) return;

        // Pakai waktu gameplay (bukan unscaled) supaya warning ikut berhenti
        // saat game dijeda atau layar level-up terbuka.
        timer += Time.deltaTime;
        if (timer >= duration)
        {
            showing = false;
            renderer.enabled = false;
            return;
        }

        float fade = 1f;
        if (fadeIn > 0f && timer < fadeIn)
            fade = timer / fadeIn;
        else if (fadeOut > 0f && timer > duration - fadeOut)
            fade = (duration - timer) / fadeOut;
        fade = Mathf.Clamp01(fade);

        // Kedip saat sudah tampil penuh; saat memudar kembali ke bingkai normal.
        bool holding = timer >= fadeIn && timer <= duration - fadeOut;
        bool bright = holding && blinkInterval > 0f &&
            Mathf.FloorToInt((timer - fadeIn) / blinkInterval) % 2 == 1;
        renderer.sprite = sprites[bright ? 1 : 0];

        // Sedikit membesar saat muncul.
        float intro = fadeIn > 0f ? Mathf.Clamp01(timer / fadeIn) : 1f;
        float pop = 1f - Mathf.Pow(1f - intro, 3f);
        float scale = Mathf.Lerp(0.9f, 1f, pop);

        float halfWidth = cam.orthographicSize * cam.aspect;
        float spriteWorldWidth = Mathf.Max(0.001f, spriteWidth / pixelsPerUnit);
        float spriteWorldHeight = spriteHeight / pixelsPerUnit;
        float fit = Mathf.Min(1f, halfWidth * 2f * 0.92f / spriteWorldWidth);

        float finalScale = fit * scale;
        float top = cam.orthographicSize - topOffset;
        float y = top - spriteWorldHeight * finalScale * 0.5f;

        renderer.transform.localPosition = new Vector3(0f, y, 1f);
        renderer.transform.localScale = new Vector3(finalScale, finalScale, 1f);

        Color color = renderer.color;
        color.a = fade;
        renderer.color = color;
    }

    private void BuildSprites(bool mini, string message)
    {
        ClearSprites();

        int titleWidth = PixelFont.Measure(TitleText, TitleScale);
        int lineWidth = PixelFont.Measure(message, LineScale);
        int width = Mathf.Max(titleWidth, lineWidth) + PaddingX * 2;

        int titleHeight = PixelFont.MeasureHeight(TitleScale);
        int lineHeight = PixelFont.MeasureHeight(LineScale);
        int height = PaddingY + titleHeight + LineGap + lineHeight + PaddingY;

        textures = new Texture2D[2];
        sprites = new Sprite[2];

        for (int i = 0; i < 2; i++)
        {
            bool bright = i == 1;

            Color32 border = mini
                ? (bright ? PixelPalette.BorderBright : PixelPalette.Border)
                : (bright ? PixelPalette.RedLight : PixelPalette.Red);
            Color32 fill = bright
                ? new Color32(56, 22, 18, 246)
                : new Color32(26, 16, 14, 238);
            Color32 titleColor = mini
                ? (bright ? PixelPalette.White : PixelPalette.Gold)
                : (bright ? PixelPalette.White : PixelPalette.RedLight);
            Color32 lineColor = bright ? PixelPalette.White : PixelPalette.Text;

            var surface = new PixelSurface(width, height);
            surface.Clear(PixelPalette.Clear);
            surface.Panel(width, height, fill, border);

            Color32 accent = mini ? PixelPalette.Gold : PixelPalette.Red;
            Color32 accentLine = new Color32(accent.r, accent.g, accent.b, 90);
            surface.Fill(3, 3, width - 6, 1, accentLine);
            surface.Fill(3, height - 4, width - 6, 1, accentLine);

            int titleY = height - PaddingY - titleHeight;
            int lineY = PaddingY;

            PixelFont.DrawCentered(surface, TitleText, width / 2, titleY,
                titleColor, TitleScale, true, PixelPalette.TextShadow);
            PixelFont.DrawCentered(surface, message, width / 2, lineY,
                lineColor, LineScale, true, PixelPalette.TextShadow);

            textures[i] = surface.ToTexture("BossWarningTexture" + i);
            sprites[i] = PixelSurface.ToSprite(textures[i], pixelsPerUnit, "BossWarningSprite" + i);
        }

        spriteWidth = width;
        spriteHeight = height;
    }

    private void ClearSprites()
    {
        if (sprites != null)
        {
            for (int i = 0; i < sprites.Length; i++)
                if (sprites[i] != null) Destroy(sprites[i]);
            sprites = null;
        }

        if (textures != null)
        {
            for (int i = 0; i < textures.Length; i++)
                if (textures[i] != null) Destroy(textures[i]);
            textures = null;
        }
    }
}
