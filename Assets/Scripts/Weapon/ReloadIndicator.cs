using UnityEngine;

/// <summary>
/// Bar progres reload kecil yang melayang tepat di atas kepala player.
/// Muncul hanya saat senjata sedang reload. Sprite digambar prosedural
/// memakai PixelSurface (Point filter), tanpa aset tambahan.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class ReloadIndicator : MonoBehaviour
{
    [Header("Posisi")]
    [Tooltip("Jarak vertikal dari posisi player ke bar reload.")]
    [SerializeField, Min(0.1f)] private float headOffsetY = 0.75f;

    [Header("Ukuran")]
    [SerializeField, Min(0.2f)] private float width = 0.8f;
    [SerializeField, Min(0.03f)] private float height = 0.1f;

    [Header("Visual")]
    [SerializeField] private int sortingOrder = 20;
    [SerializeField, Min(1)] private int pixelsPerUnit = 16;

    private const int BarPixelsWide = 24;
    private const int BarPixelsHigh = 5;

    private Transform target;
    private WeaponController owner;
    private SpriteRenderer spriteRenderer;
    private Texture2D texture;
    private Sprite sprite;
    private Color32[] pixels;
    private int lastFilled = -1;
    private bool wasReloading;

    private static readonly Color32 BackgroundColor = new Color32(18, 14, 12, 225);
    private static readonly Color32 BorderColor = new Color32(90, 72, 50, 255);
    private static readonly Color32 FillColor = new Color32(246, 196, 78, 255);

    /// <summary>Pasang indikator ke senjata/player tertentu (dipakai WeaponController).</summary>
    public void Configure(WeaponController weaponOwner, Transform followTarget)
    {
        owner = weaponOwner;
        target = followTarget;
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        spriteRenderer.sortingOrder = sortingOrder;
        spriteRenderer.enabled = false;
        transform.localScale = new Vector3(width, height, 1f);
    }

    private void LateUpdate()
    {
        if (owner == null) owner = GetComponentInParent<WeaponController>();
        if (target == null && owner != null) target = owner.transform;

        bool reloading = owner != null && owner.IsReloading;
        if (!reloading)
        {
            if (spriteRenderer != null) spriteRenderer.enabled = false;
            wasReloading = false;
            lastFilled = -1;
            return;
        }

        if (target == null) return;

        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) return;

        spriteRenderer.sortingOrder = sortingOrder;
        spriteRenderer.enabled = true;
        transform.rotation = Quaternion.identity;
        transform.position = target.position + new Vector3(0f, headOffsetY, 0f);

        // Skala dihitung dari ukuran sprite asli: bar akhir selebar width
        // dan setinggi height unit, tidak menyusut dua kali.
        EnsureTexture();
        Bounds bounds = sprite.bounds;
        float scaleX = bounds.size.x > 0.001f ? width / bounds.size.x : 1f;
        float scaleY = bounds.size.y > 0.001f ? height / bounds.size.y : 1f;
        transform.localScale = new Vector3(scaleX, scaleY, 1f);

        float progress = Mathf.Clamp01(owner.ReloadProgress);
        int innerWidth = Mathf.Max(1, BarPixelsWide - 2);
        int filled = wasReloading || lastFilled >= 0
            ? Mathf.RoundToInt(progress * innerWidth)
            : -1;

        if (!wasReloading || filled != lastFilled)
        {
            Draw(progress);
            lastFilled = filled;
        }

        wasReloading = true;
    }

    private void Draw(float progress)
    {
        EnsureTexture();

        for (int i = 0; i < pixels.Length; i++) pixels[i] = BackgroundColor;

        // Border 1 piksel di sekeliling bar.
        for (int x = 0; x < BarPixelsWide; x++)
        {
            pixels[x] = BorderColor;
            pixels[(BarPixelsHigh - 1) * BarPixelsWide + x] = BorderColor;
        }
        for (int y = 0; y < BarPixelsHigh; y++)
        {
            pixels[y * BarPixelsWide] = BorderColor;
            pixels[y * BarPixelsWide + BarPixelsWide - 1] = BorderColor;
        }

        // Isi emas pada baris dalam (bukan hanya baris tengah).
        int innerWidth = Mathf.Max(1, BarPixelsWide - 2);
        int fill = Mathf.RoundToInt(Mathf.Clamp01(progress) * innerWidth);
        for (int y = 1; y < BarPixelsHigh - 1; y++)
        {
            for (int x = 0; x < fill; x++)
                pixels[y * BarPixelsWide + 1 + x] = FillColor;
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);

        spriteRenderer.sprite = sprite;
    }

    private void EnsureTexture()
    {
        if (texture != null) return;

        texture = new Texture2D(BarPixelsWide, BarPixelsHigh, TextureFormat.RGBA32, false)
        {
            name = "ReloadIndicatorTexture",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        pixels = new Color32[BarPixelsWide * BarPixelsHigh];
        // Sprite dibuat dengan pivot tengah; skala transform di LateUpdate
        // dihitung dari bounds sprite ini supaya ukuran akhir bar benar-benar
        // sebesar width x height unit (bukan menyusut sekali lagi).
        sprite = PixelSurface.ToSprite(texture, pixelsPerUnit, "ReloadIndicatorSprite");
        spriteRenderer.sprite = sprite;
    }

    private void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);
    }
}
