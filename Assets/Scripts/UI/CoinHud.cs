using UnityEngine;

/// <summary>
/// Counter koin di kluster kiri atas: ikon koin + total dari
/// <see cref="CoinWallet"/>, menempel di bawah ujung kanan bar HP.
/// Digambar prosedural, tanpa panel dan tanpa aset.
/// </summary>
public class CoinHud : MonoBehaviour
{
    [Header("Tata Letak")]
    [SerializeField, Min(0f)] private float gapBelowHealthBar = 0.14f;
    [SerializeField, Min(1f)] private float pixelsPerUnit = ScreenHud.DefaultPixelsPerUnit;
    [SerializeField] private int sortingOrder = 104;

    private const int TextScale = 2;
    private const int IconGap = 3;
    private const int Padding = 2;
    private const float PulseAmount = 0.12f;
    private const float PulseTime = 0.18f;

    private SpriteRenderer canvasRenderer;
    private Camera hudCamera;
    private Texture2D texture;
    private Sprite sprite;
    private int textureWidth = 1;
    private int textureHeight = 1;
    private int lastCoins = int.MinValue;
    private float pulseTimer;
    private float builtPixelsPerUnit = -1f;

    private void Awake()
    {
        hudCamera = GetComponentInParent<Camera>();
        if (hudCamera == null) hudCamera = Camera.main;

        var canvas = new GameObject("CoinHudCanvas");
        canvas.transform.SetParent(transform, false);

        canvasRenderer = canvas.AddComponent<SpriteRenderer>();
        canvasRenderer.sortingOrder = sortingOrder;
    }

    private void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);
    }

    private void LateUpdate()
    {
        if (hudCamera == null) hudCamera = Camera.main;
        if (hudCamera != null && transform.parent != hudCamera.transform)
            transform.SetParent(hudCamera.transform, false);

        if (canvasRenderer == null) return;

        ScreenHud.HudLayout layout = ScreenHud.GetLayout(hudCamera);
        pixelsPerUnit = Mathf.Max(1f, layout.PixelsPerUnit);

        var wallet = CoinWallet.Instance;
        int coins = wallet != null ? Mathf.Max(0, wallet.Coins) : 0;

        if (coins != lastCoins || !Mathf.Approximately(builtPixelsPerUnit, pixelsPerUnit))
        {
            bool increased = lastCoins != int.MinValue && coins > lastCoins;
            lastCoins = coins;
            Redraw(coins);
            if (increased) pulseTimer = PulseTime;
        }

        if (pulseTimer > 0f)
            pulseTimer = Mathf.Max(0f, pulseTimer - Time.unscaledDeltaTime);

        float pulse = 1f;
        if (pulseTimer > 0f)
        {
            float t = pulseTimer / PulseTime;
            pulse += PulseAmount * Mathf.Sin(t * Mathf.PI);
        }

        float width = textureWidth / pixelsPerUnit;
        float height = textureHeight / pixelsPerUnit;

        // Bar HP selebar 7,5 unit dan teks FASE ada tepat di kanannya, jadi counter
        // ditempel di bawah ujung kanan bar HP supaya tidak menabrak FASE.
        float x = layout.LeftEdge + layout.HpBarWidth - width * 0.5f;
        float top = layout.HpCenterY - layout.HpHeight * 0.5f - gapBelowHealthBar;
        float y = top - height * 0.5f;

        transform.localPosition = new Vector3(x, y, 1f);
        transform.localScale = new Vector3(pulse, pulse, 1f);
    }

    private void Redraw(int coins)
    {
        string text = coins.ToString();
        int textWidth = PixelFont.Measure(text, TextScale);
        int textHeight = PixelFont.MeasureHeight(TextScale);
        int contentHeight = Mathf.Max(CoinArt.IconSize, textHeight);

        int width = Padding * 2 + CoinArt.IconSize + IconGap + textWidth;
        int height = contentHeight + Padding * 2;

        EnsureCanvas(width, height);

        var surface = new PixelSurface(width, height);
        surface.Clear(PixelPalette.Clear);

        int iconY = Padding + (contentHeight - CoinArt.IconSize) / 2;
        CoinArt.DrawInto(surface, Padding, iconY);

        int textX = Padding + CoinArt.IconSize + IconGap;
        int textY = Padding + (contentHeight - textHeight) / 2;
        PixelFont.DrawShadowed(surface, text, textX, textY,
            PixelPalette.Text, PixelPalette.TextShadow, TextScale);

        texture.SetPixels32(surface.Pixels);
        texture.Apply(false, false);

        builtPixelsPerUnit = pixelsPerUnit;
    }

    private void EnsureCanvas(int width, int height)
    {
        bool ppuChanged = !Mathf.Approximately(builtPixelsPerUnit, pixelsPerUnit);

        if (texture != null && width == textureWidth && height == textureHeight && !ppuChanged)
            return;

        textureWidth = width;
        textureHeight = height;

        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);

        texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "CoinHudTexture",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        sprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f),
            pixelsPerUnit,
            0u,
            SpriteMeshType.FullRect);
        sprite.name = "CoinHudSprite";

        canvasRenderer.sprite = sprite;
    }
}
